# Design

## Context

See `proposal.md` - Why. Relevant current state:

- The frontend calls relative URLs (`/api/...`, `/health`); `ng serve` proxies them. There is no runtime
  configuration and no `environments` setup.
- The API has no CORS. `AddTrustedProxies` trusts loopback unless `ForwardedHeaders:KnownProxies` or
  `KnownNetworks` are set. The auth rate limiter is in memory, per process.
- No Dockerfile, no workflow, no migration step outside `dotnet ef`. No `IDesignTimeDbContextFactory`; `dotnet ef`
  uses the API as startup project.
- Secrets: `Jwt:SigningKey` and `PasswordHashing:Pepper` must be supplied outside Development; startup refuses the
  committed values.
- `backend/coverage.sh` already runs unit and integration tests and merges coverage with ReportGenerator.
- `SqlConnectionFactory` already retries opening connections for about one minute; EF Core uses
  `EnableRetryOnFailure`.

## Goals / Non-Goals

**Goals:**

- One run of the pipeline takes an empty resource group to a working application.
- Domain, Application and the database schema are untouched; no new EF Core migration.
- Local development and the existing tests behave as today when the new settings are absent.

**Non-Goals:**

- Zero-downtime deployments. A short gap while a new revision starts is acceptable.
- Automating the one-time Entra and GitHub setup.

## Decisions

### Architecture

```
  GitHub Actions                                Azure (resource group, centralus)
  +-------------------+  OIDC   +--------------------------------------------------+
  | deploy job        |-------->|  Static Web App (Free)   https://<swa>.azurestatic|
  | environment:      |         |    dist/browser + config.json {apiBaseUrl}        |
  |   production      |         |                 | browser fetch + CORS            |
  +-------------------+         |                 v                                 |
  | ghcr.io image     |  pull   |  Container App (Consumption, 0..1 replica)        |
  | (public)          |-------->|    user-assigned identity  id-taskmanager-api     |
  +-------------------+         |                 | Entra token (managed identity)  |
                                |                 v                                 |
                                |  SQL server (Entra-only) / db taskmanager         |
                                |    GP_S_Gen5_2, useFreeLimit, AutoPause           |
                                +--------------------------------------------------+
```

No backend layer changes beyond `TaskManager.Api` (CORS, forwarded headers) and configuration. There is no new
command, query or data access path; EF Core (writes) and Dapper (reads) keep their current paths and only the
connection string differs in Azure.

### Bicep template (`infra/main.bicep`)

One template, deployed with `az deployment group create` to a resource group created during setup. Parameters: name
prefix, location (`centralus`), API image, deployment principal (object id, name), tenant id, JWT signing key and pepper
(`@secure()`). Outputs: API FQDN, Static Web App name and host name, SQL server FQDN, database name, API identity name
and client id.

| Resource | Key settings | Why |
|---|---|---|
| `Microsoft.Sql/servers` | `administrators`: Entra admin = deployment principal, `azureADOnlyAuthentication: true`; TLS 1.2; firewall rule `AllowAllWindowsAzureIps` (0.0.0.0) | No passwords; the Consumption environment has no fixed outbound IP |
| `servers/databases` | `GP_S_Gen5`, capacity 2, `useFreeLimit: true`, `freeLimitExhaustionBehavior: AutoPause`, `autoPauseDelay: 60`, `minCapacity: 0.5`, 32 GB, local backup redundancy | Free offer; pauses instead of billing |
| `Microsoft.ManagedIdentity/userAssignedIdentities` | `id-<prefix>-api` | Exists before the app, so the database user can be created and its client id put in the connection string |
| `Microsoft.App/managedEnvironments` | Consumption only, no `appLogsConfiguration` destination | No Log Analytics charges; console log streaming still works |
| `Microsoft.App/containerApps` | external ingress, target port 8080, `allowInsecure: false`; 0.25 vCPU / 0.5 GiB; scale 0..1, HTTP rule; TCP probes on 8080; secrets for signing key and pepper; env vars below | Free grant; one replica keeps the in-memory rate limiter correct |
| `Microsoft.Web/staticSites` | `Free`, not linked to a repository | Deployed with its deployment token from the pipeline |

Container App environment variables: `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`,
`ForwardedHeaders__TrustAllProxies=true`, `Cors__AllowedOrigins__0=https://<swa default host name>` (read from the
Static Web App resource in the same template), `ConnectionStrings__Default=Server=tcp:<sql fqdn>,1433;Database=taskmanager;Authentication=Active Directory Managed Identity;User Id=<identity client id>;Encrypt=True;`,
`Jwt__SigningKey` and `PasswordHashing__Pepper` as `secretRef`.

Probes use TCP, not `/health`: `/health` queries the database, and a probe every few seconds would keep the database
from pausing while a replica runs. Alternative: a database-free liveness endpoint. Rejected as unnecessary API
surface; TCP shows the process is listening.

### Registry: public GitHub Container Registry

Image `ghcr.io/<owner>/taskmanager-api:<commit sha>`, pushed with `GITHUB_TOKEN`. The package is public, so the
Container App needs no registry credentials. Alternative: Azure Container Registry. Rejected: the Basic tier is billed.

### Dockerfile (`backend/Dockerfile`)

Multi-stage: SDK image restores and publishes `TaskManager.Api` (Release); runtime image
`mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra` (non-root, no shell, includes ICU), listening on 8080.
Build context is `backend/`, with a `.dockerignore` excluding `bin`, `obj`, `tests`, `artifacts`.

### CORS (API layer)

`Cors:AllowedOrigins` (string array) feeds one named policy: those exact origins, methods `GET POST PUT DELETE`,
headers `Authorization` and `Content-Type`, exposed header `Retry-After`, no credentials. With no origins configured
the policy allows nothing, so Development (same origin through the proxy) and the tests are unchanged.

Middleware order: `UseCors` right after `UseTransportSecurity` and before `UseErrorHandling`, `UseRateLimiter` and
authentication. Preflight requests are answered by the CORS middleware and never reach the rate limiter or
authentication; error responses written later still get the headers. Integration tests check 401, 404, 429 and 500
responses for the headers, because exception handling clears headers when it rewrites a response.

### Trusting the platform proxy (API layer)

New setting `ForwardedHeaders:TrustAllProxies` (default `false`). When `true`, `AddTrustedProxies` clears
`KnownProxies` and `KnownIPNetworks` (which makes the middleware accept any peer) and sets `ForwardLimit = 1`, so only
the right-most `X-Forwarded-For` entry, appended by the Container Apps proxy, is used. Headers handled:
`X-Forwarded-For` and `X-Forwarded-Proto`. When `false`, today's behavior is kept exactly.

This is safe only because the Container App is reachable solely through the platform proxy. Alternative: configure
the proxy's network. Rejected: Azure does not publish it for Consumption environments; a wrong value would silently
put every client in one rate-limit bucket.

### Database access with managed identity

- The deployment principal is the server's Entra admin. It runs migrations (it owns the schema) and, after them, an
  idempotent T-SQL script: `CREATE USER [id-<prefix>-api] WITH SID = <identity client id>, TYPE = E` if missing, then
  `ALTER ROLE db_datareader / db_datawriter ADD MEMBER`. `FROM EXTERNAL PROVIDER` (with or without `OBJECT_ID`) was
  rejected: run by a service principal it requires the server's identity to hold the Entra Directory Readers role,
  which only a privileged role administrator can assign. Trade-off: the database does not validate the id, so it comes
  straight from the template's output.
- The API uses `Authentication=Active Directory Managed Identity` with the user-assigned identity's client id. The
  existing connection retry also covers token acquisition when opening a connection.
- Microsoft.Data.SqlClient may need its separate Azure authentication package for Entra authentication in the
  version in use; the implementation checks and adds it in Infrastructure if so.

Alternative: SQL login with a password stored as a Container App secret. Rejected: a password to rotate and leak, and
the API would hold schema rights unless a second login is managed.

### Waking a paused database

Found after the first deployment: after an idle hour, the first login failed with a 500, and the logs showed
`SqlException` number `-2` ("Connection Timeout Expired ... during the post-login phase", `[Post-Login] complete=14000`).
Pre-login, Entra authentication and the login itself took milliseconds. The server then held the login while the
paused database resumed, and SqlClient gave up at its default `Connect Timeout` of 15 seconds. The free-offer
database regularly takes longer than that to resume. The retries ran out before the resume finished, and a login a
minute or two later worked. Each attempt was too short, so adding more attempts does not help.

```
  0s       15s      30s      45s      60s      75s      90s
  DB:  [================== resuming ==================]--> online
  now:  [--15s--]x  wait [--15s--]x  wait [--15s--]x ...        --> 500 if the budget ends first
  fix:  [------------------ one attempt, up to 60 s ------------]--> answered
```

Decisions:

- **`Connect Timeout=60` in the Azure connection string** (`ConnectionStrings__Default` in `infra/main.bicep`). One
  attempt then waits for the whole resume. It is set only in the Azure connection string, so local development and
  the tests keep the 15-second default and fail fast against a stopped container. The Bicep line has a comment that
  points to the budget test below, which assumes 60 seconds.
- **Every request fits in a 240-second budget.** Container Apps ingress ends a request after 240 seconds (504).
  Worst case = attempts × 60 s + the sum of the maximum waits between them, and it must stay below 240 s with
  margin:
  - Read side (`SqlConnectionFactory`): 3 attempts (`NumberOfTries = 3`), `DeltaTime` 2 s, `MaxTimeInterval` 10 s.
    3 × 60 + 10 + 10 = 200 s at most. In practice the first attempt succeeds once the timeout covers the resume.
  - Write side (EF Core `EnableRetryOnFailure`): `maxRetryCount: 2` (3 attempts), `maxRetryDelay` 10 s, and error
    number `-2` added through `errorNumbersToAdd` if EF Core's transient detector does not already treat it as
    transient. Same 200-second worst case.
  - Unit tests compute the worst case from the configured values and assert it is below 240 s. They also assert that
    `-2` is retried on both sides. A later change to the retry settings cannot silently cross the ingress limit.
- The frontend already waits: `HttpClient` has no timeout, the spec forbids cancelling before 90 s, and the
  starting notice appears after 5 s. A cold login now takes up to about a minute and a half instead of failing.

Alternatives:
- More retries with the 15-second timeout. Rejected: each attempt restarts the wait, and the total would need many
  attempts to cover a slow resume.
- Keep the database awake (minimum capacity without auto-pause, or a scheduled ping). Rejected: it uses up the free
  monthly amount and then the database pauses until next month.
- Set the timeout in code for every connection string. Rejected: local runs and the tests would wait 60 s per
  attempt whenever the database is down.

### Migrations

The test-and-build stage produces an EF Core migration bundle (`dotnet ef migrations bundle`, self-contained,
`linux-x64`, `--project` Infrastructure, `--startup-project` Api) as an artifact. The deploy job runs it with
`--connection "Server=tcp:<fqdn>;Database=taskmanager;Authentication=Active Directory Default;Encrypt=True;"`, which
uses the Azure CLI sign-in of the job. The same value is also set as `ConnectionStrings__Default`: the bundle
builds the API host to find the `DbContext`, which fails without a configured connection string. Before it, the job adds a firewall rule for the runner's public IP; a step
with `if: always()` removes it.

Alternatives: migrate at API startup (the API would need schema rights and every cold start would check
migrations); a Container Apps job (more resources, and its logs are harder to see from the pipeline). Rejected.

### Frontend runtime configuration

- `public/config.json` is committed with `{ "apiBaseUrl": "" }` (same origin, dev proxy).
- `main.ts` loads `/config.json` with `fetch` (`cache: 'no-store'`) **before** `bootstrapApplication`, validates it
  (empty, or an absolute `http`/`https` URL), and provides it through an injection token (`APP_CONFIG`). On failure it
  does not bootstrap Angular; it renders a static message with a retry button (reloads the page) into the document.
  Using plain DOM there keeps the failure path free of Angular and works at every screen width with simple CSS.
  Alternative: `provideAppInitializer`. Rejected because a failed initializer leaves a blank page and the error has
  no component to render into.
- A functional `apiBaseUrlInterceptor`, registered last, prefixes requests whose URL starts with `/api/` or is
  `/health` (or starts with `/health?`), joining with exactly one `/`. Other URLs are not touched. The existing URL
  constants and services stay; tests that assert relative URLs keep working with an empty base URL.
  Alternative: build URLs in each service. Rejected: every service and test would change, and a missed one fails only
  in production.
- Registered last because `auth.interceptor` attaches the token only to relative URLs, so that it never leaves the
  application's backend. It therefore has to see the URL before the prefix is added; tests confirm.

### Server-starting notice (frontend)

- `PendingCallsStore` (root service, signals): records the start time of each backend call in flight;
  `slowCall = computed(...)` is true when any call has been waiting at least 5 seconds. A one-second timer runs only
  while calls are in flight.
- `pendingCallsInterceptor` registers each call and removes it on completion, error or cancellation (`finalize`).
  It applies no timeout; Angular's `HttpClient` has none by default, which satisfies the 90-second rule.
- `ServerStartingNoticeComponent` (standalone, `OnPush`) is placed in the app shell above `<app-error-banner />`. It
  shows a Material progress bar and the text "The server is starting. This can take up to a minute." Fixed to the top
  of the main area on desktop and full width on mobile, without covering the toolbar or form actions; `role="status"`
  so screen readers announce it.

### Static Web App configuration

`frontend/public/staticwebapp.config.json`: `navigationFallback` to `/index.html` (excluding files such as
`/config.json` and assets), and `Cache-Control: no-cache` for `/config.json` and `/index.html` so a deployment is seen
immediately.

### GitHub Actions workflow (`.github/workflows/ci-cd.yml`)

Triggers: `pull_request` to `main` and `push` to every branch. Default `permissions: contents: read`.

```
  backend-test ----+
  (ubuntu, coverage.sh,     |
   coverage artifact +      +--> publish (main push only) ---> deploy (main push only,
   step summary)            |    image -> ghcr :sha            environment: production,
                            |    efbundle artifact             concurrency: production)
  frontend-test ---+                                           1 azure/login (OIDC)
  (npm ci, ng test,                                            2 bicep deploy -> outputs
   ng build, dist artifact)                                    3 firewall + runner IP
                                                               4 efbundle (migrations)
                                                               5 db user script (Invoke-Sqlcmd)
                                                               6 firewall - runner IP (always)
                                                               7 containerapp update --image :sha
                                                               8 config.json + SWA deploy
                                                               9 curl /health until Healthy (3 min)
```

- `backend-test`: `actions/setup-dotnet` with `global-json-file: backend/global.json`; runs `backend/coverage.sh`
  (Testcontainers uses the runner's Docker); uploads `backend/artifacts/coverage` and `test-results`; appends a
  Markdown summary (ReportGenerator `MarkdownSummaryGithub` report type, added to the script) to
  `$GITHUB_STEP_SUMMARY`.
- `frontend-test`: Node 24 with npm cache; `npm ci`, `ng test --watch=false`, `ng build`; uploads `dist/`. The build is
  environment-independent thanks to runtime configuration, so the deploy job ships this exact artifact.
- `publish`: `permissions: packages: write`; Docker Buildx build and push of `ghcr.io/<owner>/taskmanager-api:<sha>`;
  builds the migration bundle.
- `deploy`: `permissions: id-token: write`; GitHub environment `production`, restricted to the `main` branch, holding
  secrets `JWT_SIGNING_KEY` and `PASSWORD_PEPPER` and variables `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`,
  `AZURE_SUBSCRIPTION_ID`, `AZURE_RESOURCE_GROUP`, `AZURE_PRINCIPAL_OBJECT_ID`, `AZURE_PRINCIPAL_NAME` (the
  template's SQL administrator). `concurrency: { group: production, cancel-in-progress: false }`.
- Image ordering: the Bicep step passes the **currently running** image (read with `az containerapp show`; the new
  image on the first deployment, when no app exists). Step 7 switches to the new image only after migrations, so the
  order infrastructure -> migrations -> API -> frontend holds.
- Static Web App token: read with `az staticwebapp secrets list` after the Azure sign-in, masked with `::add-mask::`,
  passed to `Azure/static-web-apps-deploy` with `skip_app_build: true`. No token stored in GitHub.
- Action versions are pinned to major versions; Dependabot for actions is out of scope.

### Federated sign-in

Entra application registration with a service principal, federated credential subject
`repo:<owner>@<owner id>/<repo>@<repo id>:environment:production` (GitHub includes the numeric ids), role **Contributor on the resource group only**. Because the
`production` environment only runs on `main`, other branches cannot obtain a token. Bicep creates no role
assignments, so Contributor is sufficient.

## Risks / Trade-offs

- [The first image push creates a private GHCR package, so the first deployment cannot pull it] -> README setup:
  after the first `publish` job, set the package to public and re-run the deploy job. One time only.
- [Cold start: scale from zero plus database resume can exceed a minute] -> A 60-second connect timeout in Azure and
  retries kept within the 240-second ingress limit (see "Waking a paused database"), no frontend timeout, the starting
  notice; post-deploy health check waits up to 3 minutes.
- [A database resume longer than about 3 minutes still ends in a 500 or 504] -> Not seen so far. The next request
  succeeds because the resume continues on the server.
- [`AllowAllWindowsAzureIps` admits connections from any Azure customer's resources] -> Entra-only authentication;
  only two identities have database users.
- [Trusting all proxies is wrong if the app ever gets another way in (VNet, second ingress)] -> The setting is named
  and documented as valid only behind the Container Apps ingress; off by default.
- [Losing or changing the pepper makes every stored password unusable] -> README: generate once, keep a copy outside
  GitHub; changing it requires a password reset plan (out of scope).
- [The free database offer has a per-subscription limit; a second free database in the subscription may make the
  deployment fail] -> Documented in setup.
- [Free monthly limits used up mid-month (database paused until next month)] -> Accepted; that is the no-cost
  guarantee. The health endpoint and the frontend report the database as unavailable.
- [At most one replica limits throughput] -> Acceptable for this application; also keeps the in-memory rate limiter
  correct.
- [Deployment gap: a revision restart drops requests for a few seconds] -> Accepted (non-goal).
- [`dotnet ef migrations bundle` builds the API host at design time and could trip startup validation] -> Bundle
  creation runs with `ASPNETCORE_ENVIRONMENT=Development`; the bundle itself takes the connection string explicitly.

## Migration Plan

One-time setup (README): create the resource group in `centralus`; create the Entra app, service principal, Contributor
role on the group and the federated credential; create the GitHub `production` environment limited to `main` with
the variables and the two generated secrets (`openssl rand -base64 48`); push to `main`; make the GHCR package public
after the first `publish` job if the first deploy fails to pull; re-run.

Rollback: re-run the workflow for an earlier commit on `main` (rebuilds and redeploys that image). Migrations are not
rolled back automatically; this change adds none. Removing everything: delete the resource group.
