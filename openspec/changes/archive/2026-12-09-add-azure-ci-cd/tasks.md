# Tasks

Application changes come first (groups 1-4), so the pipeline built in groups 5-7 deploys code that already works
behind the Container Apps proxy and from another origin. Every code task follows TDD: the test task precedes its
implementation task.

## 1. Backend: CORS

- [x] 1.1 Unit test: CORS registration reads `Cors:AllowedOrigins`, builds a policy with exact origins, methods
  `GET POST PUT DELETE`, headers `Authorization` and `Content-Type`, exposed `Retry-After`, no credentials, and allows
  nothing when the setting is absent; verify the tests fail
- [x] 1.2 Integration tests (WebApplicationFactory with an allowed origin configured): allowed, other, similar-but-different
  and unconfigured origins; preflight to `/api/tasks` without token; no `Allow-Credentials`; preflights to
  `/api/auth/login` beyond the limit are never 429; 401, 404, 429 (with exposed `Retry-After`) and 500 responses carry
  `Access-Control-Allow-Origin`; verify they fail
- [x] 1.3 Implement the CORS registration and place `UseCors` after `UseTransportSecurity`, before error handling, the
  rate limiter and authentication; verify 1.1 and 1.2 pass and the existing integration tests still pass

## 2. Backend: trusting the platform proxy

- [x] 2.1 Unit tests for `AddTrustedProxies`: with `ForwardedHeaders:TrustAllProxies=true` the known proxies and
  networks are empty, `ForwardLimit` is 1 and `X-Forwarded-For` and `X-Forwarded-Proto` are handled; with it absent or
  `false` the current loopback and configured-proxy behavior is unchanged; verify the new tests fail
- [x] 2.2 Integration tests (forwarded headers enabled, trust-all on, non-loopback peer): last `X-Forwarded-For` entry
  is the client IP, client-supplied earlier entries are ignored, `X-Forwarded-Proto: https` is honored, and two
  clients behind the same peer get separate rate-limit buckets; with trust-all off a non-loopback peer's header is
  ignored; verify they fail
- [x] 2.3 Implement the setting in `TransportSecurity`; verify 2.1, 2.2, `TransportSecurityTests` and
  `RateLimitingTests` pass

## 3. Backend: Azure database authentication and container image

- [x] 3.1 Unit test: a connection string with `Authentication=Active Directory Managed Identity` is accepted by the
  connection factory and EF Core registration without opening a connection (no missing-provider error); verify it
  fails if the Azure authentication package is required, and add that package to Infrastructure if so; verify the
  test passes
- [x] 3.2 Add `backend/Dockerfile` (SDK build, `aspnet:11.0-resolute-chiseled-extra` runtime, non-root, port 8080) and
  `backend/.dockerignore`; verify `docker build backend` succeeds and `docker run` with the local SQL Server
  connection string, Production environment and generated secrets answers `GET /health` with `Healthy`
- [x] 3.3 Verify `dotnet ef migrations bundle` (self-contained, `linux-x64`, Infrastructure project, Api startup,
  `ASPNETCORE_ENVIRONMENT=Development`) produces a bundle that migrates an empty local SQL Server database with
  `--connection`
- [x] 3.4 Add the `MarkdownSummaryGithub` report type to `coverage.sh` and `coverage.ps1`; verify the script still
  produces the HTML and text summaries plus `SummaryGithub.md`

Tasks 3.5-3.10 were added after the first deployment: the first login after an idle hour failed while the database
resumed (see design.md, "Waking a paused database").

- [x] 3.5 Unit test for `SqlConnectionFactory`: with a 60-second connect timeout, the worst case of its retry
  settings (attempts × 60 s + maximum waits) is below 240 s, and SqlException number `-2` counts as transient; verify
  the budget assertion fails with the current settings (6 attempts)
- [x] 3.6 Change the read-side retry to 3 attempts, `DeltaTime` 2 s, `MaxTimeInterval` 10 s; verify 3.5 passes and
  `DataAccessTests`, `ServiceHealthTests` and the rest of the integration suite still pass
- [x] 3.7 Unit test for the EF Core registration: the execution strategy retries a SqlException with number `-2`, and
  its worst case (attempts × 60 s + maximum delays) is below 240 s; verify it fails with today's
  `EnableRetryOnFailure()` defaults
- [x] 3.8 Configure `EnableRetryOnFailure(maxRetryCount: 2, maxRetryDelay: 10 s)`, adding `-2` through
  `errorNumbersToAdd` only if 3.7 shows it is not already transient; verify 3.7 passes and the integration suite
  passes
- [x] 3.9 Add `Connect Timeout=60` to `ConnectionStrings__Default` in `infra/main.bicep`, with a comment pointing to
  the budget tests; verify `az bicep build --file infra/main.bicep` reports no errors or warnings and, after
  deployment, `az containerapp show` shows the new connection string
- [x] 3.10 Update the README's cold-start note: after an idle period the first request can take up to about a minute
  and a half while the database resumes, and it waits rather than failing; verify the text matches the design

## 4. Frontend: runtime configuration and starting notice

- [x] 4.1 Unit tests for the configuration loader: valid absolute URL, empty value, trailing slash, invalid value,
  failed fetch, `cache: 'no-store'`, and the failure view with a working retry; verify they fail
- [x] 4.2 Implement the loader in `main.ts` with the `APP_CONFIG` token, the static failure view (responsive CSS) and
  `public/config.json` with an empty `apiBaseUrl`; verify 4.1 passes and `ng serve` still works through the proxy
- [x] 4.3 Unit tests for `apiBaseUrlInterceptor`: `/api/...` and `/health` are prefixed with exactly one `/`, other
  URLs and `/config.json` are untouched, empty base URL changes nothing, the auth token is still attached to
  non-auth calls and not to auth calls after prefixing; verify they fail
- [x] 4.4 Implement and register the interceptor last in `app.config.ts`; verify 4.3 and the existing frontend tests
  pass
- [x] 4.5 Unit tests for `PendingCallsStore`, `pendingCallsInterceptor` and `ServerStartingNoticeComponent` with fake
  timers: shown after 5 s, hidden on success, error and cancellation, never shown for fast calls, a 60 s call is not
  cancelled, `role="status"`; verify they fail
- [x] 4.6 Implement the store, interceptor and notice (Material progress bar) in the app shell, responsive on mobile
  and desktop; verify 4.5 passes and check the notice manually at mobile and desktop widths with a delayed backend
- [x] 4.7 Add `public/staticwebapp.config.json` (navigation fallback, no-cache for `index.html` and `config.json`);
  verify `ng build` copies it to `dist/frontend/browser`

## 5. Infrastructure as code

- [x] 5.1 Write `infra/main.bicep` and `infra/main.bicepparam` as designed (SQL server Entra-only with free-offer
  database, user-assigned identity, Consumption environment without logs, Container App 0..1 with TCP probes, secrets
  and environment variables, Static Web App Free, outputs); verify `az bicep build --file infra/main.bicep` reports no
  errors or warnings
- [x] 5.2 Write `infra/sql/grant-api-user.sql` (idempotent `CREATE USER ... WITH SID = <client id>, TYPE = E`,
  `db_datareader`, `db_datawriter`); verify it runs twice without error against a database where it is valid, or
  review it against the T-SQL documentation if no Entra-enabled database is available yet
- [x] 5.3 Verify with `az deployment group what-if` against the setup resource group that the template creates
  only the designed resources (SQL server, firewall rule, database,
  identity, environment, Container App, Static Web App) and nothing billed (no Log Analytics, no registry)

## 6. GitHub Actions workflow

- [x] 6.1 Write the `backend-test` and `frontend-test` jobs in `.github/workflows/ci-cd.yml` (triggers, read-only
  permissions, coverage artifact and step summary, `dist` artifact); verify a push to the feature branch runs both
  jobs green and shows the coverage summary
- [x] 6.2 Verify the test jobs fail on purpose: push a temporary commit with a failing backend test and one with a
  broken frontend build, confirm both runs fail, then remove the commits
- [x] 6.3 Add the `publish` job (main only, `packages: write`, image tagged with the commit SHA, migration bundle
  artifact); verify with `act` or a temporary branch condition that the image appears in GHCR, then restore the
  `main`-only condition
- [x] 6.4 Add the `deploy` job (environment `production`, concurrency, OIDC login, Bicep with the running image,
  firewall rule with `always()` cleanup, migrations, grant script, image update, `config.json` and Static Web App
  deploy, health check with 3-minute wait); verify with `actionlint` and confirm a pull request run shows no deploy
  job and no Azure login

## 7. Documentation and end-to-end verification

- [x] 7.1 Update `README.md`: architecture, one-time Azure and GitHub setup (resource group, Entra app, federated
  credential for `environment:production`, Contributor on the group, environment variables and secrets with
  `openssl rand -base64 48`, making the GHCR package public), what the pipeline does, cost safeguards, cold starts,
  keeping the pepper safe, rollback and teardown; verify every command in it runs as written
- [x] 7.2 Perform the one-time setup and merge to `main`; verify the first deployment succeeds (after making the GHCR
  package public if required), the post-deploy health check is green and the frontend can register, log in and
  manage tasks
- [x] 7.3 Verify the deployed system against the specs: CORS from another origin refused, HTTP redirects to HTTPS,
  password SQL login refused, firewall has no runner rule after the run, secrets not visible in the portal settings
  or logs, a repeated deployment replaces nothing and keeps data and sessions
- [x] 7.4 Verify idle behavior and cost, after 3.5-3.10 are deployed: after an hour without traffic the Container App
  has zero replicas and the database is paused; the first login afterwards succeeds on the first try (no 500) and
  shows the starting notice; Cost Management shows no charges for the resource group after a few days
- [x] 7.5 Run `backend/coverage.sh` locally and in the pipeline; verify the combined unit and integration coverage
  report includes the new CORS and proxy code and report the totals

## Workflow follow-up

- Archive the change after review and the end-to-end verification above.
