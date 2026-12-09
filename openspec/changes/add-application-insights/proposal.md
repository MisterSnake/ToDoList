# Proposal

## Why

The deployed API keeps no logs: they can only be followed live while a replica runs, and they are lost when it scales
to zero. A failure that nobody was watching cannot be investigated afterwards. Application Insights stores requests,
dependencies, exceptions and logs, and its free monthly data allowance covers this application's volume. The
`add-azure-ci-cd` change left stored telemetry out of scope. This change builds on it.

## What Changes

Affected applications: **backend** only, plus the Bicep template and the README's one-time setup.

- **Backend telemetry**: `TaskManager.Api` sends requests, SQL dependency timings, unhandled exceptions and `ILogger`
  output to Application Insights through the Azure Monitor OpenTelemetry distro. It sends only what the distro
  collects automatically. Requests to `/health` and SQL statement text are not recorded. Telemetry is enabled only
  when a connection string is configured, so local development and the tests behave as today.
- **Ingestion with Entra only**: Application Insights rejects telemetry that carries only the instrumentation key.
  The API authenticates with its existing managed identity, which is granted the Monitoring Metrics Publisher role.
  No new secret exists anywhere.
- **Infrastructure**: the Bicep template adds a Log Analytics workspace, with a daily ingestion cap that keeps it
  within the free allowance and 30-day retention, and a workspace-based Application Insights component. It also
  creates the role assignment and passes the connection string and the identity's client id to the Container App.
  The Container Apps environment still has no log destination, so console output is not stored twice.
  **BREAKING** for the `add-azure-ci-cd` requirement that the resource group contain no Log Analytics workspace.
- **Deployment permissions**: the one-time setup also gives the deployment principal the Role Based Access Control
  Administrator role on the resource group. A condition limits it to assigning Monitoring Metrics Publisher to
  service principals.
- **README**: the new setup step, how to view telemetry, and the cost safeguard for telemetry.

Out of scope:

- Browser telemetry (the Application Insights JavaScript SDK in the frontend).
- Custom metrics, custom events or custom spans (for example, failed-login counters).
- Sampling.
- Alerts, dashboards, workbooks and availability tests.
- Storing the Container Apps console and system logs in the workspace.
- Telemetry from local development, the tests or the pipeline.
- Any paid tier, commitment tier or retention beyond the free period.

## Capabilities

### New Capabilities

- `application-telemetry`: what the deployed API reports to Application Insights, what it leaves out, when telemetry
  is enabled, and how ingestion is authenticated.

### Modified Capabilities

- `cloud-infrastructure` (introduced by `add-azure-ci-cd`, which must be archived first): the "Resources use only free
  offers" requirement now allows a Log Analytics workspace, but only one capped to stay within the free allowance.

## Impact

- `infra/main.bicep`: the workspace, the Application Insights component, the role assignment and new Container App
  environment variables.
- `TaskManager.Api`: telemetry registration in `Program.cs` (or an extension next to the other API concerns), and
  a filter for `/health`.
- `backend/Directory.Packages.props` and `TaskManager.Api.csproj`: `Azure.Monitor.OpenTelemetry.AspNetCore` and
  `Azure.Identity` (if it is not already referenced transitively).
- Unit and integration tests: telemetry is off without a connection string and on with one, `/health` is filtered,
  and SQL statement text is not recorded.
- `README.md`: the one-time role assignment, viewing telemetry, cost notes; replaces "Logs are not stored".
- External: one additional role assignment for the deployment principal, made once by hand.
- Domain, Application and Infrastructure layers, the database schema and the frontend do not change.
