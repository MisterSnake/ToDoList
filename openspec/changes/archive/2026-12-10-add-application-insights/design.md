# Design

## Context

See `proposal.md` - Why. Relevant current state, after `add-azure-ci-cd`:

- `infra/main.bicep` deploys the SQL server and database, a user-assigned identity `id-<prefix>-api`, a Static Web
  App, a Container Apps environment **without** a log destination, and the API Container App. The API already
  authenticates to SQL with that identity (`Authentication=Active Directory Managed Identity`).
- The deployment principal has **Contributor** on the resource group only. The CI/CD design states "Bicep creates no
  role assignments, so Contributor is sufficient". Contributor cannot create role assignments.
- The README's setup registers the resource providers `Microsoft.App`, `Microsoft.Sql`, `Microsoft.Web` and
  `Microsoft.ManagedIdentity` only.
- `Program.cs` composes the API from extensions (`AddErrorHandling`, `AddCrossOriginAccess`, ...), each in its own
  folder of `TaskManager.Api`. EF Core (writes) and Dapper (reads) both go through `Microsoft.Data.SqlClient`.
- Logs are visible only live (`az containerapp logs show`) and are lost when the API scales to zero.

## Goals / Non-Goals

**Goals:**

- Requests, SQL dependencies, exceptions and logs of the deployed API, kept for 30 days and searchable.
- No telemetry secret anywhere, and a leaked connection string cannot be used to send data.
- Cost safeguards that work like the database's `AutoPause`: stop collecting rather than bill.
- Local development, the tests and the pipeline run unchanged when no connection string is configured.

**Non-Goals:**

- Distributed tracing into the frontend (no browser SDK, so no end-to-end correlation from the browser).
- Tuning log levels or adding log statements. Telemetry carries whatever the API logs today.

## Decisions

### Architecture

```
  GitHub Actions (OIDC)        roles on rg-taskmanager:
     |                           Contributor
     |                           RBAC Administrator, condition: only Monitoring Metrics Publisher
     v                                                          to service principals
  Bicep
  +---------------------------------------------------------------------------------------+
  |  Container App ca-<prefix>-api        identity id-<prefix>-api                         |
  |    env APPLICATIONINSIGHTS_CONNECTION_STRING, AzureMonitor__ManagedIdentityClientId     |
  |    Azure Monitor OpenTelemetry distro                                                  |
  |      ASP.NET Core requests (except /health), SqlClient (no statement text),            |
  |      exceptions, ILogger >= Information                                                |
  |        |                                                                               |
  |        | HTTPS + Entra token for id-<prefix>-api                                       |
  |        v                                                                               |
  |  Application Insights appi-<prefix>   DisableLocalAuth = true                          |
  |    role assignment: id-<prefix>-api -> Monitoring Metrics Publisher                    |
  |        | stores into                                                                   |
  |        v                                                                               |
  |  Log Analytics workspace log-<prefix>   PerGB2018, dailyQuotaGb 0.15, retention 30 d   |
  |                                                                                        |
  |  Container Apps environment: still no appLogsConfiguration destination                 |
  +---------------------------------------------------------------------------------------+
```

### Clean Architecture mapping

Only `TaskManager.Api` changes: a new `Telemetry/TelemetryExtensions.cs` with `AddTelemetry(builder)`, called from
`Program.cs` next to the other registrations. Telemetry is a hosting concern, like CORS and transport security, so it
stays out of Domain, Application and Infrastructure.

- No new command or query, no MediatR behavior.
- No data access path changes. EF Core (writes) and Dapper (reads) are both observed through the SqlClient
  instrumentation, without touching repositories or readers.
- No database change and no migration.

### Azure Monitor OpenTelemetry distro

Package `Azure.Monitor.OpenTelemetry.AspNetCore` (central version in `Directory.Packages.props`), plus `Azure.Identity`
referenced explicitly for `ManagedIdentityCredential`. `UseAzureMonitor()` turns on ASP.NET Core, HttpClient and
SqlClient instrumentation, the `ILogger` bridge and exception recording, all sent to Application Insights.

Alternatives:
- The classic `Microsoft.ApplicationInsights.AspNetCore` SDK. Rejected: Microsoft recommends the OpenTelemetry distro
  for new apps and the classic SDK is in maintenance.
- The Container Apps managed OpenTelemetry agent (`appInsightsConfiguration` on the environment). Rejected: the app
  still needs the OpenTelemetry SDK, and the agent adds an environment-level setting without removing any code.

### Enabled only by configuration

`AddTelemetry` reads `APPLICATIONINSIGHTS_CONNECTION_STRING` (the name the distro uses) from configuration. When it is
missing or blank, it registers nothing: no OpenTelemetry provider, no exporter, no background thread. Development,
`appsettings*.json`, the integration tests and the pipeline do not set it. This follows the same "missing setting
means today's behavior" rule as `Cors:AllowedOrigins` and `ForwardedHeaders:TrustAllProxies`.

Alternative: always call `UseAzureMonitor()` and rely on it doing nothing without a connection string. Rejected: the
distro expects a connection string and fails without one. An explicit check also keeps the tests free of telemetry.

### Entra-only ingestion

- Bicep sets `DisableLocalAuth: true` on the Application Insights component, so ingestion requires an Entra token.
- Bicep assigns **Monitoring Metrics Publisher** (`3913510d-42f4-4e42-8a64-420c390055eb`) to `id-<prefix>-api` with
  scope the component, `principalType: 'ServicePrincipal'`, and a deterministic name
  `guid(appInsights.id, apiIdentity.id, roleId)` so that repeated deployments are idempotent. This role allows
  sending telemetry and metrics only. It cannot read data.
- The API sets `AzureMonitorOptions.Credential = new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(id))`
  when `AzureMonitor:ManagedIdentityClientId` is configured. Bicep passes it as
  `AzureMonitor__ManagedIdentityClientId = apiIdentity.properties.clientId`. When the setting is absent, the
  connection string alone is used. That only works against a resource with local auth enabled, which is useful for
  trying telemetry from a developer machine against a personal resource.

A dedicated setting name rather than `AZURE_CLIENT_ID`: `AZURE_CLIENT_ID` is also read implicitly by
`DefaultAzureCredential` and the environment credential, and the pipeline already uses that name for a different
identity (the deployment principal). An explicit name avoids both kinds of confusion.

The connection string is a plain Container App environment variable, not a secret. With local auth disabled, it is
only an address.

Alternative: keep local auth and rely on the daily cap. Rejected: anyone with the string could fill the cap with junk
and blind the real telemetry for the day, and it would break the "no secrets, Entra only" approach the database
already follows.

### Letting the pipeline create the role assignment

Contributor lacks `Microsoft.Authorization/roleAssignments/write`. The one-time setup also assigns the deployment
principal **Role Based Access Control Administrator** (`f58310d9-a9f6-439a-9e8d-f62e7b41a168`) on the resource group,
with an ABAC condition (version 2.0):

```
(
 (!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'}))
 OR
 (
  @Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {3913510d-42f4-4e42-8a64-420c390055eb}
  AND
  @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}
 )
)
AND
(
 (!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'}))
 OR
 (
  @Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {3913510d-42f4-4e42-8a64-420c390055eb}
 )
)
```

The principal can create and delete only Monitoring Metrics Publisher assignments, only for service principals
(managed identities count), only in this resource group. It cannot grant itself or anyone else Owner, Contributor or
any other role.

Alternatives:
- Assign the role by hand during setup. Rejected: the identity exists only after the first deployment, so setup would
  need two passes, and a fresh environment would silently lack telemetry.
- Owner or unconditioned User Access Administrator for the pipeline. Rejected: it would let a compromised pipeline
  take over the resource group.

The CI/CD design's statement "Bicep creates no role assignments" is superseded by this change.

### What is recorded and what is filtered

- `/health`: the ASP.NET Core instrumentation's `Filter` excludes requests whose path starts with the `/health`
  segment. Nothing calls it on a schedule (the probes use TCP), but a manual check should not add noise.
- SQL statement text: the SqlClient instrumentation is configured not to record statement text. The option and the
  attribute name (`db.statement` or `db.query.text`) depend on the instrumentation version, so a test asserts that
  neither attribute is present instead of relying on the default. Queries are parameterized, so values would not
  appear anyway. This is the privacy-safe default.
- Logs: the distro exports `ILogger` output at the levels already configured (`Default: Information`,
  `Microsoft.AspNetCore: Warning`). The existing tests that check passwords and database errors are not logged
  (`PasswordLoggingTests`, `DatabaseErrorLoggingTests`) keep covering what reaches telemetry.
- No sampling: the distro's default sampling ratio is set to 1.0 (keep everything). The volume is tiny, and the cap
  is the safeguard.

### Bicep resources

| Resource | Key settings | Why |
|---|---|---|
| `Microsoft.OperationalInsights/workspaces` `log-<prefix>` | `sku: PerGB2018`, `retentionInDays: 30`, `workspaceCapping.dailyQuotaGb: json('0.15')` | Pay-as-you-go with the free 5 GB/month. 0.15 GB × 31 days stays under 5 GB. Retention within the free period |
| `Microsoft.Insights/components` `appi-<prefix>` | `kind: 'web'`, `Application_Type: 'web'`, `WorkspaceResourceId`, `IngestionMode: 'LogAnalytics'`, `DisableLocalAuth: true` | Workspace-based (classic is retired). Entra-only ingestion |
| `Microsoft.Authorization/roleAssignments` (scope: component) | Monitoring Metrics Publisher → `apiIdentity.properties.principalId`, `principalType: 'ServicePrincipal'` | Lets only the API send |
| Container App env vars | `APPLICATIONINSIGHTS_CONNECTION_STRING = appInsights.properties.ConnectionString`, `AzureMonitor__ManagedIdentityClientId = apiIdentity.properties.clientId` | Read by `AddTelemetry` |
| Managed environment | unchanged: no `appLogsConfiguration` | Console output is not stored twice |

New output: `appInsightsName`. The top-of-file comment and the environment's comment ("No log destination, so there
is no Log Analytics workspace") are updated to say the workspace exists and is capped.

The README's provider registration loop gains `Microsoft.OperationalInsights` and `Microsoft.Insights`.

### Tests

- **Unit** (`TaskManager.UnitTests/Api`): `AddTelemetry` without a connection string registers no `TracerProvider`
  or `MeterProvider`. With a connection string it registers them, and with a client id the configured credential is
  a `ManagedIdentityCredential`.
- **Integration** (`TaskManager.IntegrationTests`, WebApplicationFactory and Testcontainers): a factory variant sets
  a connection string that points to an unreachable ingestion endpoint (for example, `http://127.0.0.1:9/`) and adds
  an OpenTelemetry in-memory exporter (`OpenTelemetry.Exporter.InMemory`) to capture activities. Tests:
  - `GET /api/tasks` produces a server activity with route and status, and a child SqlClient activity.
  - `GET /health` produces no server activity.
  - SqlClient activities have neither `db.statement` nor `db.query.text`.
  - Requests succeed with the expected status even though the ingestion endpoint is unreachable.
  - The default factory (no connection string) registers no `TracerProvider`. This guards the "tests send nothing"
    requirement.
- The "key alone rejected" and "cannot read" scenarios depend on Azure's behavior. They are verified once by hand
  after the first deployment (README checklist), not in automated tests.

## Risks / Trade-offs

- [The role assignment takes a few minutes to propagate after the first deployment, so early telemetry gets 403] →
  The exporter retries and then drops. A few minutes of missing telemetry after the very first deployment is
  acceptable. Later deployments reuse the assignment.
- [The setup step for the conditional RBAC Administrator role is skipped] → The deployment fails at the role
  assignment with `AuthorizationFailed`. The README names this error next to the setup step.
- [The daily cap is reached and the rest of the day has no telemetry] → Accepted, like the database pausing. A cap
  hit by real traffic would mean the app has outgrown the free tier anyway.
- [Data above the free 5 GB/month is billed per GB if someone raises or removes the cap] → The cap is in Bicep, so
  it cannot change silently. The README's cost section says not to raise it.
- [Telemetry buffered in memory is lost when a replica is stopped abruptly while scaling to zero] → The exporter
  flushes on graceful shutdown. Losing the last seconds before an abrupt stop is acceptable.
- [The exporter adds a little CPU, memory and cold-start time to a 0.25 vCPU / 0.5 GiB replica] → Batching keeps the
  overhead small. Check the cold-start time after the first deployment.
- [The `ILogger` bridge could ship sensitive data that a future log statement adds] → The existing password and
  database-error logging tests stay in place. New log statements follow the same rule.

## Migration Plan

1. Before merging: run the README's new one-time step, which assigns the conditional RBAC Administrator role to the
   deployment principal and registers `Microsoft.OperationalInsights` and `Microsoft.Insights`.
2. Merge to `main`. The pipeline deploys the workspace, the component, the role assignment and the new revision with
   the two environment variables.
3. After a few minutes, call the API and check the requests in the portal. Check by hand that ingestion with the key
   alone is rejected.

Rollback: revert the commit. The pipeline redeploys without the environment variables, so the API stops sending.
The Bicep deployment is incremental, so the workspace, the component and the role assignment stay until they are
deleted by hand (`az monitor app-insights component delete`, `az monitor log-analytics workspace delete`). The free
allowance means nothing is billed while they sit there.
