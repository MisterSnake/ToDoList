# Proposal

## Why

The application will be deployed to Azure at no cost. Azure SQL Database has a free offer that lasts for the life of
the subscription, while Azure Database for PostgreSQL is free only for 12 months on a new account. Switching now,
before any pipeline or Azure resource exists and while there is no data to keep, is the cheapest moment to do it.

## What Changes

Affected applications: **backend only**.

- **BREAKING**: SQL Server replaces PostgreSQL as the only supported database. The connection string format changes.
- **BREAKING**: the three PostgreSQL migrations are removed and replaced by one SQL Server migration. Existing
  databases cannot be upgraded and their data is not carried over.
- EF Core (writes) and Dapper (reads) use SQL Server.
- Database connections are retried on transient errors, so that a paused serverless database can resume without
  failing the request.
- Local development (`docker-compose.yml`, `appsettings.Development.json`) and integration tests
  (Testcontainers) run SQL Server.
- The README describes the SQL Server setup.

Out of scope:

- CI/CD pipeline, Dockerfile and any Azure resource.
- CORS, a configurable API URL in the frontend and other deployment configuration.
- Application Insights.
- Moving data from PostgreSQL.
- Supporting both databases.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. API behavior stays as the current specs describe it, so this change sets `skip_specs: true`.

## Impact

- `TaskManager.Infrastructure`: registration, connection factory, repositories, Dapper readers, entity
  configurations and migrations.
- `Directory.Packages.props`: `Microsoft.EntityFrameworkCore.SqlServer` and `Testcontainers.MsSql` replace the
  PostgreSQL packages.
- Unit and integration tests that use PostgreSQL types or catalog views.
- `docker-compose.yml`, `appsettings.Development.json`, `README.md`.
- Developer machines need about 2 GB of memory for the SQL Server container, must accept its license
  (Developer edition, free for development and testing) and must recreate the local database.
- Domain, Application and the frontend do not change.
