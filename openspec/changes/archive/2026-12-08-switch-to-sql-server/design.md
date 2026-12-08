# Design

## Context

See `proposal.md` - Why. All database code is in `TaskManager.Infrastructure`. The provider-specific parts are:
one `NpgsqlDataSource` shared by EF Core and Dapper, two error checks on `PostgresException`, PostgreSQL syntax in
the task list query, and the migrations. Many integration tests open `NpgsqlConnection` or read PostgreSQL catalog
views. No data has to be preserved and nothing is deployed.

## Goals / Non-Goals

**Goals:**

- The same observable behavior on SQL Server, checked by the existing tests.
- Work unchanged against a local SQL Server container and, later, Azure SQL Database serverless.

**Non-Goals:**

- A provider abstraction that supports both databases.
- Query or index tuning beyond keeping the current indexes.

## Decisions

### Data access paths

No command or query is added or changed. Domain and Application are untouched.

| Path | Kind | Technology | Change |
|------|------|------------|--------|
| Register user | command | EF Core | duplicate-email detection |
| Create, update, delete task | commands | EF Core | missing-owner detection |
| Log in, current user | queries | Dapper | none expected |
| Get task, list tasks | queries | Dapper | paging syntax, status filter, date and time mapping |
| Health check | - | Dapper | none |

### Provider and connections

Use `Microsoft.EntityFrameworkCore.SqlServer` with `UseSqlServer`. `Microsoft.Data.SqlClient` has no data source
type to share, so EF Core and the connection factory each build connections from `ConnectionStrings:Default`. It is
still read lazily, and a missing value still fails with a message that names the setting.

Alternative: `UseAzureSql`. Rejected because local development and tests run a SQL Server container.

### Retry on transient errors

- Writes: `EnableRetryOnFailure` on the EF Core context.
- Reads and health check: the connection factory sets `SqlConnection.RetryLogicProvider` (exponential, bounded to
  about one minute) so that opening a connection is retried.

EF Core's setting alone would leave Dapper queries failing while Azure SQL resumes. A retry library such as Polly
is not needed for this. The code opens no explicit transactions, so the retrying execution strategy needs no other
change.

### Schema

`IEntityTypeConfiguration` classes stay the single mapping. Table, column, index and constraint names are kept.

| Data | PostgreSQL | SQL Server |
|------|------------|------------|
| ids | `uuid` | `uniqueidentifier` |
| text | `character varying(n)` | `nvarchar(n)` |
| due date | `date` | `date` |
| timestamps | `timestamp with time zone` | `datetimeoffset` |

`users.normalized_email` gets a binary collation (`Latin1_General_100_BIN2`). The default collation treats some
different characters as equal, which would move the definition of "same account" from `EmailNormalizer` into the
database. Alternative: keep the default collation. Rejected for that reason.

### Migration

Remove the three migrations and the snapshot, then generate one `InitialCreate` with `users` and `tasks`.
Alternative: recreate all three. Rejected because that history describes databases that will not exist.

### Errors

SQL Server reports a constraint name only inside the message. Match on error number and name:

- Duplicate email: `SqlException.Number` 2601 or 2627, message contains `ix_users_normalized_email`.
- Missing owner: number 547, message contains `fk_tasks_users_owner_id`.

The existing log-level override stays, so an expected duplicate is not logged as an error.

### Reads

- Paging: `OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY`, still with a 64-bit offset.
- Status filter: `(@status IS NULL OR status = @status)`, without the PostgreSQL cast.
- `TaskRow` reads timestamps as `DateTimeOffset`.
- SQL Server sorts `uniqueidentifier` in a different byte order. The id is only a tie-breaker, so the order stays
  deterministic and matches the spec. The ordering test compares ids with `SqlGuid`.

### Local and test database

`mcr.microsoft.com/mssql/server:2025-latest`, Developer edition, same tag in Compose and Testcontainers. Local
connection strings use `TrustServerCertificate=True` because the container has a self-signed certificate. A deployed
connection string must not. Tests use their own `taskmanager` database, created by the migrations, not `master`.

## Risks / Trade-offs

- [SQL Server puts the duplicate key value, here an email, into exception messages] -> The expected duplicate is
  logged only at Debug level. Keep that level off in deployed environments.
- [A write is retried after the server had already committed it] -> Rare. The unique and primary keys prevent a
  second row; the request may report an error.
- [Version 7 GUIDs are not sequential in SQL Server's sort order, which fragments the clustered primary key] ->
  Acceptable at this size.
- [The SQL Server image is larger and starts more slowly] -> One shared container per test run, as today.
- [The container behaves differently from Azure SQL Database, especially pause and resume] -> Retry is checked by
  configuration only here. Verify resume after the first deployment.

## Migration Plan

Nothing is deployed. Developers remove the old container and volume (`docker compose down -v`, which deletes the
local data) **before** pulling the new `docker-compose.yml`, or afterwards with
`docker compose down -v --remove-orphans` and by deleting the `taskmanager_postgres-data` volume. Rollback is a
revert of the change.
