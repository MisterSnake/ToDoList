# Tasks

Start only after `add-azure-ci-cd` is complete and archived: this change edits its Bicep template and modifies its
`cloud-infrastructure` spec. Application changes come first (groups 1-3), so the infrastructure in group 4 deploys
code that already sends telemetry correctly. Every code task follows TDD: the test task precedes its implementation
task.

## 1. Backend: telemetry registration gated by configuration

- [x] 1.1 Add `Azure.Monitor.OpenTelemetry.AspNetCore` and `Azure.Identity` to `Directory.Packages.props` and
  `TaskManager.Api.csproj`, and `OpenTelemetry.Exporter.InMemory` to the test projects; verify `dotnet build` of the
  solution succeeds
- [x] 1.2 Unit tests (`TaskManager.UnitTests/Api`) for `AddTelemetry`: without `APPLICATIONINSIGHTS_CONNECTION_STRING`
  (missing or blank) no `TracerProvider`, `MeterProvider` or OpenTelemetry logger provider is registered; with one
  they are registered; with `AzureMonitor:ManagedIdentityClientId` the configured credential is a
  `ManagedIdentityCredential` for that client id; without it no credential is set; sampling ratio is 1.0; verify the
  tests fail
- [x] 1.3 Implement `Telemetry/TelemetryExtensions.cs` (`AddTelemetry`) and call it from `Program.cs`; verify 1.2
  passes
- [x] 1.4 Integration test: the default `WebApplicationFactory` (no connection string) has no `TracerProvider` and the
  existing integration suite passes unchanged; verify it passes, guarding "tests send nothing"

## 2. Backend: what is recorded and what is filtered

- [x] 2.1 Integration tests with a factory variant that sets a connection string to an unreachable ingestion endpoint
  (`http://127.0.0.1:9/`) and adds the in-memory exporter: `GET /api/tasks` yields a server activity with route and
  status 200 and a child SqlClient activity; a 404 and an unhandled-exception 500 yield server activities with those
  statuses (the exception recorded on the 500) and unchanged ProblemDetails bodies; an `ILogger` message at
  Information is exported as a log record; verify the parts not yet configured fail
- [x] 2.2 Integration tests on the same variant: `GET /health` yields no server activity; SqlClient activities carry
  neither `db.statement` nor `db.query.text`; every request still gets its expected status while the endpoint is
  unreachable; verify they fail
- [x] 2.3 Configure the ASP.NET Core instrumentation filter for the `/health` segment and the SqlClient
  instrumentation without statement text; verify 2.1 and 2.2 pass, together with `PasswordLoggingTests` and
  `DatabaseErrorLoggingTests`

## 3. Backend: coverage

- [x] 3.1 Run `backend/coverage.sh` (or `coverage.ps1`) and verify the combined unit and integration report includes
  `TaskManager.Api/Telemetry` with every branch of `AddTelemetry` covered

## 4. Infrastructure

- [x] 4.1 Add to `infra/main.bicep` the Log Analytics workspace `log-<prefix>` (`PerGB2018`, `retentionInDays: 30`,
  `workspaceCapping.dailyQuotaGb: 0.15`) and the Application Insights component `appi-<prefix>` (workspace-based,
  `DisableLocalAuth: true`), plus output `appInsightsName`; verify `az bicep build --file infra/main.bicep` succeeds
  with no warnings
- [x] 4.2 Add the Monitoring Metrics Publisher role assignment to `id-<prefix>-api` on the component, with name
  `guid(appInsights.id, apiIdentity.id, roleId)` and `principalType: 'ServicePrincipal'`; verify `az bicep build`
  succeeds
- [x] 4.3 Add the Container App environment variables `APPLICATIONINSIGHTS_CONNECTION_STRING` and
  `AzureMonitor__ManagedIdentityClientId`, keep the managed environment without `appLogsConfiguration`, and update the
  file's cost comments; verify `az bicep build` succeeds and `az deployment group what-if` against the existing
  resource group shows only the new resources and the changed Container App
- [x] 4.4 Update `README.md`: register `Microsoft.OperationalInsights` and `Microsoft.Insights` in setup step 1; in
  step 2, add the conditional Role Based Access Control Administrator assignment (condition from `design.md`) with a
  note that skipping it fails deployment with `AuthorizationFailed`; replace "Logs are not stored" under "Operating it"
  with how to view requests, failures and logs in Application Insights (portal path and a sample query); add the
  daily cap and retention to the cost safeguards; verify every command in the new text runs as written against the
  real subscription
- [x] 4.5 Run the new setup commands once (provider registration, conditional role); verify with
  `az role assignment list --assignee <deploy app id> --all --output table` that the principal has Contributor and
  Role Based Access Control Administrator with a condition

## 5. Deployment verification

- [x] 5.1 Merge to `main` and let the pipeline deploy; verify the deploy job succeeds and the resource group contains
  exactly one Log Analytics workspace with a 0.15 GB daily cap and 30-day retention
- [x] 5.2 After a few minutes, call the deployed API (a successful call, a 404 and a failed login); verify the
  requests, their status codes, SQL dependencies and log messages appear in Application Insights, and that no
  `/health` request and no SQL text appear
- [x] 5.3 Send a telemetry item to the ingestion endpoint with only the connection string (no token); verify it is
  rejected. Verify the API's identity has only Monitoring Metrics Publisher on the component and no read role
- [x] 5.4 Let the API scale to zero and wake it with a request; verify the database still pauses when idle, and record
  the cold-start time compared with before the change
  (no baseline was recorded before the change; measured after: 26 s for a cold API start, 50 s with the database
  resuming, 1.8 s warm; the database paused 39 minutes after its last use with telemetry on)

## Workflow follow-up

- Archive this change after `add-azure-ci-cd` has been archived, so the `cloud-infrastructure` delta applies to an
  existing spec.
