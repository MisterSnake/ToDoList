# Proposal

## Why

The application runs only on developer machines and nothing checks a change before it is merged. It should be
deployed to Azure for no cost and every change should be tested automatically. The earlier switch to SQL Server was
made for this (Azure SQL Database has a free offer that does not expire) and deferred the pipeline, the Azure
resources, CORS and a configurable API URL to this change.

## What Changes

Affected applications: **both** (backend and frontend), plus new repository-level infrastructure and pipeline files.

- **Infrastructure as code**: one Bicep template creates, in `centralus`, an Azure SQL logical server with one
  serverless database on the free offer, a Container Apps environment (Consumption) with the API as a Container
  App that scales to zero, and a Static Web App on the Free plan for the frontend. Every resource is configured so
  that it cannot incur charges: the database pauses when the free monthly amount is used up, the Container App
  uses the free monthly grant, no paid log storage or container registry is used.
- **GitHub Actions workflow**: every pull request and push runs the backend unit and integration tests
  (Testcontainers on the GitHub runner), the frontend tests and build, and publishes one combined backend coverage
  report. A push to `main` that passes the tests then deploys: Bicep, container image to GitHub Container Registry,
  database migrations, a new Container App revision and the frontend.
- **Azure sign-in from GitHub** uses OpenID Connect (federated credentials). No Azure secret is stored in GitHub.
- **Dockerfile** for the API.
- **Backend**:
  - CORS that allows only the configured frontend origin.
  - A setting to trust the hosting platform's reverse proxy, so the real client IP is used for rate limiting and
    the original scheme for HTTPS handling. Off by default; on only in the Container App.
  - The deployed API connects to the database with its Azure managed identity, so no database password exists.
- **Frontend**:
  - Every backend call, including `/health`, goes to an API base URL read from a configuration file at startup.
    The pipeline writes the deployed API URL into that file; local development keeps the dev proxy.
  - A notice that the server is starting when a call is slow, because the idle API and database take up to about a
    minute to wake up.
- **README**: one-time Azure and GitHub setup, how the pipeline deploys, the cost safeguards and cold starts.

Out of scope:

- More than one environment (staging, pull request preview environments).
- Custom domains, Azure Front Door, a web application firewall or any paid tier.
- Application Insights, Log Analytics or other stored telemetry.
- Azure Container Registry.
- Backups beyond what the free database offer includes, and disaster recovery.
- Automatic rollback; rolling back is re-running the pipeline for an earlier commit.
- Creating the Azure subscription, the Entra application registration and its federated credentials (documented
  one-time manual setup, not automated).
- Code coverage thresholds that fail the build, and frontend coverage merged into the backend report.

## Capabilities

### New Capabilities

- `api-cross-origin-access`: which browser origins may call the API and how preflight requests are answered.
- `client-api-configuration`: how the frontend learns the API base URL at runtime and uses it for every backend
  call.
- `continuous-delivery`: what the pipeline checks on every change and when, in what order and under which
  conditions it deploys.
- `cloud-infrastructure`: the Azure resources, their declaration as code, their no-cost configuration and how
  deployed secrets and database access are supplied.

### Modified Capabilities

- `user-authentication`: adds a requirement defining which proxies are trusted, including the hosting platform's
  proxy, and how the client IP is taken from forwarded headers so that rate limiting stays per client when deployed.
- `client-error-handling`: adds a notice shown while a backend call is slow because the server is starting.

## Impact

- New files: `infra/main.bicep` (and parameters), `.github/workflows/ci-cd.yml`, `backend/Dockerfile`,
  `.dockerignore`, `frontend/public/config.json`.
- `TaskManager.Api`: CORS registration, forwarded-headers configuration in `TransportSecurity`, Container App
  configuration keys.
- `TaskManager.Infrastructure`: connection string handling supports managed-identity authentication (no code
  change expected beyond configuration and tests).
- Frontend: a configuration loader run at startup, API URL handling in the services or an interceptor, the slow
  call notice in the app shell.
- Unit and integration tests for CORS, proxy trust and the frontend configuration and notice.
- `README.md`.
- External: an Azure subscription, an Entra application with federated credentials for the repository, the
  repository's GitHub Container Registry package set to public, GitHub variables for the Azure identifiers, and two
  GitHub secrets for application secrets (JWT signing key, password pepper). No Azure credential is stored.
- Domain and Application layers and the database schema do not change.
