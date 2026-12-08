# Tasks

The provider swap cannot compile half done: group 2 writes the failing tests and group 3 makes them pass.

## 1. Local database

- [x] 1.1 Replace PostgreSQL with SQL Server 2025 (Developer edition, port 1433, health check, named volume) in
  `docker-compose.yml`; verify `docker compose up -d --wait` reports healthy
- [x] 1.2 Replace the PostgreSQL packages with `Microsoft.EntityFrameworkCore.SqlServer` and `Testcontainers.MsSql`
  in `Directory.Packages.props` and the project files; verify `dotnet restore TaskManager.slnx` succeeds

## 2. Tests first (red)

- [x] 2.1 Unit tests: update `DependencyInjectionTests` (connection string used by context and factory, missing
  setting message, retrying execution strategy), `AppDbContextTests` and `DependencyRuleTests` (forbid
  `Microsoft.Data.SqlClient` in Domain); verify they express the new behavior and do not pass yet
- [x] 2.2 Integration infrastructure: replace the PostgreSQL fixture with a SQL Server one that migrates a
  `taskmanager` database, and move helpers and tests to `SqlConnection` and T-SQL; verify no test file references
  Npgsql
- [x] 2.3 Rewrite the users and tasks schema tests against SQL Server catalog views, including column types, the
  binary collation of `normalized_email`, constraints and indexes
- [x] 2.4 Update repository, reader, error-logging and health tests (error numbers, `SqlGuid` ordering, unreachable
  connection string, no `SqlClient` text in health output)
- [x] 2.5 Add an integration test that connections from the factory retry transient errors

## 3. Implementation (green)

- [x] 3.1 Register SQL Server for EF Core with retry, and replace `NpgsqlConnectionFactory` with a SQL Server
  factory with open retry; verify the unit tests of 2.1 and the test of 2.5 pass
- [x] 3.2 Set the binary collation on `normalized_email`, delete the old migrations and generate `InitialCreate`;
  verify the schema tests pass and `dotnet ef migrations has-pending-model-changes` reports none
- [x] 3.3 Detect duplicate email and missing owner from `SqlException`; verify the repository and error-logging
  tests pass
- [x] 3.4 Port the task list query, `TaskRow` timestamps and `DateOnlyTypeHandler`; verify the reader and endpoint
  tests pass
- [x] 3.5 Update the connection string in `appsettings.Development.json`; verify
  `dotnet ef database update` creates the local database and `/health` reports Healthy

## 4. Documentation

- [x] 4.1 Update the README (introduction, prerequisites including memory and license, quick start, port 1433,
  troubleshooting, database, migrations, configuration with the production connection string, layout, tests) and
  add how to remove the old PostgreSQL container and volume; verify the quick start runs as written

## 5. Verification

- [x] 5.1 Run all unit and integration tests; verify they pass with no PostgreSQL or Npgsql reference left outside
  `openspec/`
- [x] 5.2 Run `backend/coverage.ps1`; verify the combined (unit + integration) report is produced and coverage has
  not dropped
- [x] 5.3 Run the application end to end (register, log in, create, list, filter, update, delete) against the local
  SQL Server
