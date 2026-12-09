# Task Manager

Monorepo with a .NET 11 backend (Clean Architecture) and an Angular 22 frontend, backed by SQL Server (Azure SQL Database compatible). It runs locally with Docker and deploys itself to
Azure's free offers from GitHub Actions (see [Deployment](#deployment-azure)).

## Prerequisites

| Tool    | Required version                    | Verified with |
|---------|-------------------------------------|---------------|
| [Git](https://git-scm.com/downloads) | Any recent version | |
| [.NET SDK](https://dotnet.microsoft.com/download/dotnet/11.0) | 11.0.x (pinned in `backend/global.json`) | 11.0.100 |
| [Node.js](https://nodejs.org/en/download) | `^22.22.3 \|\| ^24.15.0 \|\| >=26` | 26.13.1 |
| npm     | Bundled with Node.js                | 11.20.0       |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/), or Docker Engine | Includes Compose v2 or later | Engine 29.9.3, Compose 5.7.1 |

**Docker must be running** (start Docker Desktop first). It hosts the development database and the containers used
by the integration tests.

The SQL Server container needs about **2 GB of memory** available to Docker. Its image is x86-64 only, so on Apple
silicon it runs under emulation. Starting it **accepts the
[SQL Server license](https://go.microsoft.com/fwlink/?linkid=857698)**; the Developer edition used here is free for
development and testing, **not for production**.

To check your setup, run these commands. Each one should succeed:

```sh
git --version
dotnet --list-sdks      # the list includes 11.0.x
node --version
docker info             # fails if Docker is not running
docker compose version
```

Ports **1433** (database), **7080** and **5080** (API, HTTPS and HTTP) and **4200** (frontend) must be free.

## Quick start

The commands work in PowerShell, bash and zsh. Run them one at a time. The first run takes a few minutes because it
downloads the SQL Server image and the packages.

**1. Get the code**

```sh
git clone https://github.com/MisterSnake/ToDoList.git
cd ToDoList
```

**2. Start the database and create its schema**

```sh
docker compose up -d --wait
cd backend
dotnet tool restore
dotnet restore TaskManager.slnx
dotnet ef database update --project src/TaskManager.Infrastructure --startup-project src/TaskManager.Api
```

The last command ends with `Done.`

**3. Start the API**, still in `backend/`. The first command creates and trusts the local HTTPS certificate; it is
needed once per machine, and Windows and macOS ask you to confirm (see [HTTPS](#https) for Linux):

```sh
dotnet dev-certs https --trust
dotnet run --project src/TaskManager.Api
```

Wait for `Now listening on: https://localhost:7080`, and leave this terminal open.

**4. Start the frontend** in a second terminal, from the repository root:

```sh
cd frontend
npm ci
npm start
```

**5. Open <http://localhost:4200>**, choose **Sign up** and create an account, then log in with it. The task list
opens. To check the setup, open <http://localhost:4200/status> in the same tab: it shows **Backend: Available** and
**Database: Available**.

### Stopping

Press `Ctrl+C` in both terminals, then stop the database from the repository root (its data is kept):

```sh
docker compose down
```

### Running it again

With Docker running, start the database and the API, beginning at the repository root:

```sh
docker compose up -d --wait
cd backend
dotnet run --project src/TaskManager.Api
```

In a second terminal, from the repository root:

```sh
cd frontend
npm start
```

After pulling new changes, repeat steps 2 to 4 so that new packages and migrations are applied.

### Coming from the PostgreSQL version

Earlier versions used PostgreSQL. Its data is **not** carried over, so create a new account after switching. To
remove the old container and then **delete** its data, run from the repository root:

```sh
docker compose up -d --wait --remove-orphans
docker volume rm taskmanager_postgres-data
```

Then repeat step 2 of the Quick start. If you had set `ConnectionStrings__Default` or a user secret for it, remove or
replace it: the format has changed.

## Troubleshooting

| Problem | Solution |
|---------|----------|
| `failed to connect to the docker API` | Docker is not running. Start Docker Desktop, wait until it is ready and retry. |
| The status view (`/status`) shows **Backend: Unreachable** | The API is not running. Complete step 3, then reload the page. |
| The API fails to start with `Unable to configure HTTPS endpoint` | There is no development certificate. Run `dotnet dev-certs https --trust`. |
| The browser or `curl` rejects the certificate of `https://localhost:7080` | Run `dotnet dev-certs https --trust`, then restart the browser. |
| The API fails to start and names `Jwt:SigningKey` or `PasswordHashing:Pepper` | A required [secret](#configuration-and-secrets) is missing, too short, or is a committed development value outside Development. |
| An existing account can no longer log in | If you changed the [pepper](#configuration-and-secrets), restore the previous one. Otherwise, you can start over: `docker compose down -v` **deletes all local data**. Then repeat steps 2 and 3 and sign up again. |
| An auth request returns **429** | The [rate limit](#authentication-api) was reached. Wait for the time in the `Retry-After` header. |
| The status view (`/status`) shows **Database: Unavailable** | Run `docker compose up -d --wait`, then reload the page. The API log shows the cause. |
| `dotnet` reports that a compatible SDK was not found | Install the .NET 11 SDK; `backend/global.json` requires it. |
| `dotnet ef` or `reportgenerator` is not found, or `dotnet test` fails mentioning VSTest | Run the command from `backend/`, which holds the SDK, test and tool settings. For missing tools, also run `dotnet tool restore`. |
| `dotnet ef` reports a missing `project.assets.json` or a failed build | Run `dotnet restore TaskManager.slnx`, then retry. |
| On Windows, a .NET DLL cannot be loaded and the error shows `0x800711C7` (blocked by an Application Control policy) | Windows blocked a locally built, unsigned DLL, for example through Smart App Control. This is not a test or code failure, and it can affect coverage runs, which rewrite DLLs, even when `dotnet test` passes. The `Microsoft-Windows-CodeIntegrity/Operational` event log names the blocked file. On a managed computer, ask your administrator. |
| Port 7080, 5080 or 4200 is already in use | Stop the other program, often an earlier run of this app. |
| `npm ci` fails with `EBUSY` | Stop the running frontend (`npm start`), then retry. |
| Port 1433 is already in use, or the database rejects the password | Another SQL Server is probably using the port. Stop it, or use another port as described below. |
| The database container exits or never becomes healthy | Give Docker at least 2 GB of memory. `docker compose logs sqlserver` shows the cause. |

**Using another database port**, for example 1434:

1. In `docker-compose.yml`, change `127.0.0.1:1433:1433` to `127.0.0.1:1434:1433`.
2. Set the connection string in **each** terminal that runs `dotnet ef` or the API.

   PowerShell:

   ```powershell
   $env:ConnectionStrings__Default = "Server=127.0.0.1,1434;Database=taskmanager;User Id=sa;Password=TaskManager_local1;TrustServerCertificate=True"
   ```

   bash or zsh:

   ```sh
   export ConnectionStrings__Default="Server=127.0.0.1,1434;Database=taskmanager;User Id=sa;Password=TaskManager_local1;TrustServerCertificate=True"
   ```

3. Continue from step 2 of the Quick start. If you are already in `backend/`, run `docker compose up -d --wait` there;
   Docker Compose finds the file in the parent folder.

## Repository layout

```
backend/                           Everything for the .NET backend
  src/
    TaskManager.Domain/            Domain model (no dependencies)
    TaskManager.Application/       Use cases and abstractions
    TaskManager.Infrastructure/    EF Core, Dapper, SQL Server
    TaskManager.Api/               HTTP host and composition root
  tests/
    TaskManager.UnitTests/
    TaskManager.IntegrationTests/
  TaskManager.slnx                 Solution: the list of backend projects
  Directory.Build.props            Build settings shared by all projects
  Directory.Packages.props         NuGet package versions shared by all projects
  global.json                      .NET SDK version and test runner
  .config/dotnet-tools.json        Local tools: dotnet-ef and ReportGenerator
  coverage.ps1, coverage.sh        Tests with one combined coverage report
  Dockerfile                       Container image of the API
frontend/                          Angular application
infra/                             Azure resources (Bicep) and the database access script
.github/workflows/ci-cd.yml        Tests every change and deploys main
openspec/                          Specifications and change proposals
docker-compose.yml                 Development SQL Server
```

References only point inward: `Api -> Infrastructure -> Application -> Domain`.

Run **backend** commands from `backend/`, **frontend** commands from `frontend/` and **Docker Compose** commands
from the repository root. `dotnet` looks for `global.json` and the local tools in the current folder and its
parents, so backend commands do not work correctly from the repository root.

## Database

```sh
docker compose up -d --wait   # start SQL Server and wait until it is healthy
docker compose ps             # check its status
docker compose down           # stop it (data is kept; add -v to delete it)
```

SQL Server 2025 (Developer edition) listens on `127.0.0.1:1433` (IPv4 only), and the application uses the `taskmanager` database,
which the migrations create. The `sa` password in `docker-compose.yml` and `appsettings.Development.json` is for
local development only. It is applied when the data volume is first created. Override the API connection string with
the `ConnectionStrings__Default` environment variable.

Local connection strings use `127.0.0.1`, not `localhost`: on Windows `localhost` resolves to IPv6 first, where the
container does not listen, and the connection fails.

`TrustServerCertificate=True` is needed locally because the container has a self-signed certificate. Never use it for
a deployed database (see [Configuration and secrets](#configuration-and-secrets)).

Transient errors are retried: EF Core retries writes (up to 3 attempts, waits of at most 10 seconds), and opening a
connection for a read or the health check is retried the same way (3 attempts, waits of 2 to 10 seconds). A connection
timeout (SqlException number `-2`) counts as transient. In Azure the connection string sets `Connect Timeout=60`, so
one attempt can wait for a paused serverless database to resume; the worst case (attempts × 60 s plus the waits) stays
below the 240 seconds the platform ingress allows, and unit tests enforce that.

## Backend

Run the commands in this section and in the next three from `backend/`.

```sh
dotnet tool restore               # restores dotnet-ef and ReportGenerator
dotnet build TaskManager.slnx     # restores packages and builds; warnings are errors
```

## Database migrations

The schema is created and changed only through EF Core migrations. The API does **not** migrate the database on
startup, so apply migrations explicitly after starting SQL Server. First run both [Backend](#backend) commands:
`dotnet ef` builds the projects but does not restore their NuGet packages.

```sh
dotnet ef database update --project src/TaskManager.Infrastructure --startup-project src/TaskManager.Api
```

To add a migration after changing the model (replace `MigrationName`):

```sh
dotnet ef migrations add MigrationName --project src/TaskManager.Infrastructure --startup-project src/TaskManager.Api --output-dir Persistence/Migrations
```

| Migration       | Change |
|-----------------|--------|
| `InitialCreate` | The `users` table, with a unique index on the normalized email (binary collation), and the `tasks` table, owned by `users` with cascade delete. |

To undo it, which **drops both tables with every account and task**:

```sh
dotnet ef database update 0 --project src/TaskManager.Infrastructure --startup-project src/TaskManager.Api
```

## Running the API

Start the database and apply the migrations first, then:

```sh
dotnet run --project src/TaskManager.Api
```

The default `https` launch profile listens on <https://localhost:7080> in the Development environment, and on
<http://localhost:5080>, which redirects to HTTPS. To check it, open <https://localhost:7080/health> in a browser,
or run (in Windows PowerShell, type `curl.exe` instead of `curl`):

```sh
curl https://localhost:7080/health
```

```json
{"status":"Healthy","entries":{"database":{"status":"Healthy"}}}
```

If the database cannot be reached, `/health` returns **503** with `Unhealthy` statuses and no other details; the
cause is in the API log. Every other 4xx and 5xx response is an RFC 9457 ProblemDetails document
(`application/problem+json`) with a `traceId` that also identifies the request in the logs.

For tools that cannot use HTTPS, `dotnet run --project src/TaskManager.Api --launch-profile http` serves only
<http://localhost:5080>. The frontend dev server expects the `https` profile.

## Authentication API

Every endpoint needs a valid access token, sent as `Authorization: Bearer <token>`, unless it is listed as
anonymous. The anonymous endpoints are `GET /health`, `register` and `login`. Requests and responses are JSON.

| Endpoint | Request | Success | Errors |
|----------|---------|---------|--------|
| `POST /api/auth/register` (anonymous) | `email`, `displayName`, `password` | **202**, empty body | 400, 413, 429 |
| `POST /api/auth/login` (anonymous) | `email`, `password` | **200** `{ accessToken, expiresAt, user: { id, displayName } }` | 400, 401, 413, 429 |
| `GET /api/auth/me` | Access token | **200** `{ id, displayName }` | 401, 429 |

| Status | Meaning |
|--------|---------|
| 400 | The body is not valid JSON, or a field is invalid; `errors` lists the messages by field. |
| 401 | Login: wrong email or password, with the same response for both. Otherwise: the token is missing, invalid or expired, or its account no longer exists. |
| 413 | The request body is over 4 KB. |
| 429 | Too many requests from this IP address. `Retry-After` gives the seconds to wait. |

- **Registration does not reveal which emails have accounts.** It answers 202 with the same empty body, after the
  same password hashing, whether or not the email is already registered. An existing account is not changed.
- **Rules:** email at most 254 characters and in the format that HTML email inputs accept; display name 1 to 100
  characters; password 8 to 128 characters with no composition rules. Email and display name are trimmed, the
  password is not, and emails are matched ignoring case.
- **Tokens** are JWTs signed with HS256 that expire after 60 minutes, with 30 seconds of tolerated clock skew. There
  are no refresh tokens or server-side logout, so a token stays valid until it expires.
- **Passwords** are stored as Argon2id hashes (19 MiB, 2 iterations, parallelism 1) with a random salt per password
  and a server-side pepper. The cost can be raised with `PasswordHashing:MemorySizeKib`, `Iterations` and
  `Parallelism` without invalidating existing hashes.
- **Rate limit:** the `/api/auth` endpoints share one limit of 10 requests per 60 seconds per client IP, set with
  `RateLimiting:Auth:PermitLimit` and `RateLimiting:Auth:WindowSeconds`. Counts are kept in memory, so each API
  instance counts on its own.

## Tasks API

Every task endpoint needs an access token (see [Authentication API](#authentication-api)). A task belongs to the
user whose token created it; the owner cannot be set or changed by a request. **Another user's task answers 404**,
exactly like a task that does not exist, so task ids are not revealed.

| Endpoint | Request | Success | Errors |
|----------|---------|---------|--------|
| `POST /api/tasks` | `title`, `description?`, `status?`, `dueDate` | **201**, the task, and its URL in `Location` | 400, 401, 413 |
| `GET /api/tasks` | Query: `page?`, `pageSize?`, `status?` | **200** `{ items, page, pageSize, totalCount }` | 400, 401 |
| `GET /api/tasks/{id}` | | **200**, the task | 401, 404 |
| `PUT /api/tasks/{id}` | `title`, `description?`, `status`, `dueDate` | **200**, the task | 400, 401, 404, 413 |
| `DELETE /api/tasks/{id}` | | **204**, empty body | 401, 404 |

| Status | Meaning |
|--------|---------|
| 400 | The body is not valid JSON, has an unknown status or an invalid date, or a field or query value is invalid; for the latter, `errors` lists the messages by field. |
| 401 | The token is missing, invalid or expired, or, when creating, its account no longer exists. |
| 404 | The caller has no task with this id. |
| 413 | The request body is over 16 KB. |

A task:

```json
{
  "id": "019a0c5e-8f6a-7c3e-9b1d-2f4a6c8e0b12",
  "title": "Buy milk",
  "description": null,
  "status": "Todo",
  "dueDate": "2027-01-15",
  "createdAt": "2026-11-28T09:00:00+00:00",
  "updatedAt": "2026-11-28T09:00:00+00:00"
}
```

- **Fields:** `title` is required, 1 to 200 characters after trimming. `description` is optional, at most 2000
  characters; a blank one is stored as `null`. `status` is `Todo`, `InProgress` or `Done`; it defaults to `Todo` when
  creating and is required when updating. `dueDate` is a required date, `YYYY-MM-DD`. `PUT` replaces all four, so an
  omitted `description` clears it.
- **Due date rule:** a due date may not be in the past. "Today" is the current **UTC** date, with **one day of
  leeway**, so that users west of UTC can choose their local today. When updating, the rule applies **only if the due
  date changes**, so an overdue task can still be edited or marked done.
- **List:** `page` starts at 1 (default 1) and `pageSize` is 1 to 100 (default 20). `status` optionally filters by one
  status, written exactly as above, and `totalCount` then counts only the matches. Tasks are ordered by due date, then
  creation time. The database applies the pagination.
- **Concurrent updates** to one task are not detected: the last write wins.

### Example

With the API running. The commands register an example account and log in with it. You can run them again:
registering an existing email changes nothing. Replace the due date with today or a later date.

bash or zsh (needs [jq](https://jqlang.org/)):

```sh
curl -i https://localhost:7080/api/auth/register -H "Content-Type: application/json"   -d '{"email":"ana@example.com","displayName":"Ana","password":"example-password"}'

TOKEN=$(curl -s https://localhost:7080/api/auth/login -H "Content-Type: application/json"   -d '{"email":"ana@example.com","password":"example-password"}' | jq -r .accessToken)

curl -i https://localhost:7080/api/tasks -H "Authorization: Bearer $TOKEN"   -H "Content-Type: application/json" -d '{"title":"Buy milk","dueDate":"2027-01-15"}'

curl "https://localhost:7080/api/tasks?page=1&pageSize=20&status=Todo" -H "Authorization: Bearer $TOKEN"
```

PowerShell:

```powershell
Invoke-RestMethod https://localhost:7080/api/auth/register -Method Post -ContentType application/json `
  -Body '{"email":"ana@example.com","displayName":"Ana","password":"example-password"}'

$login = Invoke-RestMethod https://localhost:7080/api/auth/login -Method Post -ContentType application/json `
  -Body '{"email":"ana@example.com","password":"example-password"}'
$headers = @{ Authorization = "Bearer $($login.accessToken)" }

Invoke-RestMethod https://localhost:7080/api/tasks -Method Post -Headers $headers -ContentType application/json `
  -Body '{"title":"Buy milk","dueDate":"2027-01-15"}'

Invoke-RestMethod "https://localhost:7080/api/tasks?page=1&pageSize=20&status=Todo" -Headers $headers
```

## Configuration and secrets

| Setting (environment variable) | Required | Value |
|--------------------------------|----------|-------|
| `ConnectionStrings__Default`   | Yes | SQL Server or Azure SQL Database connection string. |
| `Jwt__SigningKey`              | Yes | At least 32 random bytes, base64 encoded. Signs access tokens. |
| `PasswordHashing__Pepper`      | Yes | At least 32 random bytes, base64 encoded. Mixed into every password hash. |
| `Jwt__Issuer`, `Jwt__Audience` | Set in `appsettings.json` | Names written into tokens and checked when they are read. |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | No | Turns telemetry on. Without it nothing is sent, as in local development and the tests. |
| `AzureMonitor__ManagedIdentityClientId` | No | Client id of the user-assigned managed identity that signs telemetry. Without it the connection string alone is used, which works only against a resource that still allows local authentication. |
| `Cors__AllowedOrigins__0`      | Only if the frontend has its own origin | An origin that may call the API from a browser, such as `https://app.example.net`: scheme, host and port, without a path or trailing slash. Add `__1` and so on for more. `*` is refused. None are allowed by default. |

**The signing key, pepper and database credentials committed in `appsettings.Development.json` and
`docker-compose.yml` are for local development only.** They are public. They let a fresh clone run without any
setup, and outside the Development environment the API refuses to start with the committed signing key or pepper.
It also refuses to start if either one is missing or too short.

A production connection string must encrypt the connection and verify the server certificate. For Azure SQL
Database, replace the placeholders and keep the password in a secret store:

```
Server=tcp:<server>.database.windows.net,1433;Database=<database>;User Id=<user>;Password=<password>;Encrypt=True;TrustServerCertificate=False;Connect Timeout=30
```

Keep `Debug` logging off for `Microsoft.EntityFrameworkCore` in deployed environments: SQL Server puts the duplicate
value, here an email address, into the error that is logged at that level when an existing email registers again.

In any other environment, supply your own values through environment variables or a secret store. This command
generates one value; run it separately for each secret:

```sh
node -e "console.log(require('crypto').randomBytes(32).toString('base64'))"
```

> **Keep the pepper safe and do not change it.** It is not stored in the database, so losing or changing it stops
> every existing account from signing in. Rotation is not supported yet. Changing the signing key only signs
> everyone out.

To use your own secrets locally without editing committed files, store them with .NET user secrets, which override
`appsettings.Development.json`. From `backend/`, replace each `<value>` with a generated one:

```sh
dotnet user-secrets set "Jwt:SigningKey" "<value>" --project src/TaskManager.Api
dotnet user-secrets set "PasswordHashing:Pepper" "<value>" --project src/TaskManager.Api
dotnet user-secrets list --project src/TaskManager.Api
```

Accounts created with the previous pepper cannot log in with the new one. To return to the committed values:

```sh
dotnet user-secrets clear --project src/TaskManager.Api
```

## HTTPS

Passwords and tokens must travel only over HTTPS. The API redirects HTTP requests to HTTPS, and outside the
Development environment it also sends `Strict-Transport-Security` (HSTS). HSTS is off in Development so that your
browser does not start requiring HTTPS for every application on `localhost`.

### Local development

```sh
dotnet dev-certs https --trust   # once per machine
dotnet dev-certs https --check --trust
```

The `https` launch profile, which is the default for `dotnet run`, then serves <https://localhost:7080>. On Linux,
`--trust` only covers some tools; see the [.NET instructions](https://aka.ms/dev-certs-trust). The frontend works
even if the certificate is not trusted, because the dev server proxy does not verify it (`"secure": false` in
`proxy.conf.json`). The browser talks to the dev server at `http://localhost:4200`, which listens only on your
machine. Neither of these is suitable outside local development.

### Production

TLS normally ends at a reverse proxy or ingress, and the API runs on plain HTTP inside a private network. Configure
the API so that redirection, HSTS and the per-IP rate limit see the original scheme and client IP:

| Environment variable | Value |
|----------------------|-------|
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`, to read `X-Forwarded-Proto` and `X-Forwarded-For`. |
| `ForwardedHeaders__KnownProxies__0` | The IP address of your proxy. Add `__1`, `__2` and so on for more. |
| `ForwardedHeaders__KnownNetworks__0` | Or the network of your proxies, such as `10.0.0.0/8`. |
| `ForwardedHeaders__TrustAllProxies` | `true` only on a platform whose proxy has no known address, **and** is the only way to reach the API, as in Azure Container Apps. Off by default. |
| `ASPNETCORE_HTTPS_PORT` | The public HTTPS port, usually `443`. Without it, HTTP requests are not redirected. |

- **List your proxy.** Forwarded headers are accepted only from the proxies and networks you list, or only from
  loopback if you list none. This differs from the ASP.NET Core default for that switch, which trusts every caller
  and would let any client fake its IP address and escape the rate limit. If the proxy is not listed, all clients
  share the proxy's IP address and therefore one rate limit.
- With `ForwardedHeaders__TrustAllProxies=true` the lists above are ignored and any caller is believed, so a second
  way into the API would let clients fake their address.
- Only the last forwarded hop is read, so the API assumes a single proxy in front of it.
- If the API serves HTTPS directly instead, give Kestrel a real certificate and leave forwarded headers disabled.
- Set `AllowedHosts` to your host names instead of `*`.
- **Add a Content-Security-Policy** where the frontend is served. The access token is kept in `sessionStorage`,
  which any script running on the page can read, so restrict where scripts may come from (for example
  `default-src 'self'`, adjusted and tested for the styles Angular adds at run time).

## Backend tests and coverage

Tests run on Microsoft.Testing.Platform (configured in `global.json`). Integration tests start their own
SQL Server container with Testcontainers, so Docker must be running; the compose database is not needed.

```sh
dotnet test --solution TaskManager.slnx                       # all tests
dotnet test --project tests/TaskManager.UnitTests     # unit tests only
dotnet test --project tests/TaskManager.IntegrationTests
```

To run all tests and merge unit and integration coverage into **one** report:

```powershell
./coverage.ps1     # PowerShell
```

```sh
./coverage.sh      # bash
```

The HTML report is written to `backend/artifacts/coverage/index.html` and the text summary to
`backend/artifacts/coverage/Summary.txt` (and `SummaryGithub.md`, which the pipeline shows on the run's page). A
failing test still produces the report, and the script then fails. Test projects, EF Core migrations and the `Program.cs` bootstrap are
excluded. If PowerShell blocks the script, run
`powershell -ExecutionPolicy Bypass -File ./coverage.ps1`.

## Frontend

The Angular app lives in `frontend/` (standalone components, zoneless change detection, signals, Vitest). The
Node.js and npm versions in [Prerequisites](#prerequisites) are required; the Angular CLI is installed locally, so
no global install is needed. Run these commands from `frontend/`:

```sh
npm ci                                   # install dependencies
npm start                                # dev server on http://localhost:4200
npm test -- --watch=false                # run the tests once (omit --watch=false to watch)
npm test -- --watch=false --coverage     # run the tests with a coverage report in frontend/coverage/
npm run build                            # production build in frontend/dist/
```

The dev server proxies `/api` and `/health` to the API at <https://localhost:7080> (`proxy.conf.json`), so the
browser stays same-origin and no CORS setup is needed. Start the API first, with its default `https` profile.
Frontend coverage is reported separately from the backend report.

### Runtime configuration

Before it starts, the app reads `/config.json` (committed as `public/config.json`):

```json
{ "apiBaseUrl": "" }
```

`apiBaseUrl` is empty for the same origin, as in local development, or the absolute `http`/`https` URL of the API,
which must then allow the frontend's origin (`Cors__AllowedOrigins__0`). One build therefore works anywhere; the
pipeline overwrites this file when it deploys. If the file is missing or invalid, the app shows that it could not
start, with a **Retry** button.

When a backend call has waited 5 seconds, a notice says that the server is starting. Calls are not cancelled for
being slow.

The UI is built with [Angular Material](https://material.angular.dev/) (Material 3). The theme is in
`src/styles.scss`. It uses system fonts and inline SVG icons, so nothing is downloaded from a font service.

### Signing in

- Every page except login and sign-up needs a session. Opening one without it shows the login page, which returns
  you to the page you asked for.
- **Log in** with your account, or **sign up** first. After signing up you return to the login page with your email
  filled in. The message is deliberately neutral ("if the account could be created"), because the API does not say
  whether the email already had an account.
- The toolbar shows your name and **Log out**. On screens up to 600px wide, they are in the account menu.

### Session behavior

- The access token, its expiry and your `id` and `displayName` are kept in `sessionStorage`. The session survives a
  page reload and ends when the tab is closed. Another tab does not share it.
- A session lasts as long as its token, 60 minutes. When the token expires, or the API rejects it, you are returned
  to the login page with "Your session has expired". There is no automatic renewal.
- **Log out is client-side only:** it removes the session from the browser, but the token itself stays valid until
  it expires.
- The token is added to calls to the application's own paths, except login and sign-up, which then go to the
  configured API. It is never added to calls to any other URL.

### Tasks

The task list is the start page: after signing in, and from `/` or an unknown URL, you are taken to `/tasks`. You can
also open it from the application name or **Tasks** in the toolbar (**Tasks** is in the account menu on screens up to
600px wide).

| URL | Page |
|-----|------|
| `/tasks` | The task list: a table, or cards on screens up to 600px wide. |
| `/tasks/new` | Create a task. |
| `/tasks/{id}` | Edit or delete a task. |
| `/status` | Backend and database health. Nothing in the app links to it. |

The list keeps its state in these query parameters, so reloading or sharing the URL shows the same page. A missing or
invalid value falls back to the default.

| Parameter | Values | Default |
|-----------|--------|---------|
| `page` | 1 or more | 1 |
| `pageSize` | 10, 20 or 50 | 20 |
| `status` | `Todo`, `InProgress` or `Done` | All statuses |

- The task pages use the Angular Material table, card, paginator, button toggle, chips, form field, input, select,
  datepicker, dialog, snack bar and progress bar modules.
- The datepicker uses Angular Material's **native date adapter**, so dates are shown in the `en-US` format
  (month/day/year).
- A due date is a calendar day, not a point in time. It is converted to and from `YYYY-MM-DD` with the **local** year,
  month and day (`features/tasks/task-date.ts`), never through UTC, which would shift the day in many time zones. A
  task is shown as overdue when it is not done and its due date is before your local today. The datepicker does not
  offer past days, except the stored date of a task that is already overdue.

## Deployment (Azure)

### Architecture

```
Browser --> Static Web App (frontend + config.json)
   |
   +------> Container App (API, 0 to 1 replica) --managed identity--> Azure SQL Database (serverless)
                  |  ^
                  |  +-- image from ghcr.io; GitHub Actions signs in to Azure with OpenID Connect
                  +----> Application Insights (requests, SQL calls, exceptions, logs) --> Log Analytics workspace
```

All resources are in `infra/main.bicep`, in one resource group in `centralus`. There is no database password: the SQL
server accepts only Microsoft Entra identities. The API's identity can read and write data; only the deployment
identity can change the schema. The API sends telemetry to Application Insights with that same identity, which can
only send, and the component refuses data that carries just the connection string.

### What the pipeline does

`.github/workflows/ci-cd.yml` runs on every push and on pull requests to `main`: backend unit and integration tests
with combined coverage (downloadable, and summarized on the run's page), frontend tests and production build.

A push to `main` that passes then, in this order, and stopping at the first failure:

1. Publishes the API image to `ghcr.io/<owner>/taskmanager-api:<commit SHA>` and builds the migration bundle.
2. Deploys the Bicep template, keeping the API image that is running.
3. Opens the database firewall to the runner, applies the migrations, grants the API access, and closes the
   firewall again, also when a step failed.
4. Switches the API to the new image and waits for it to be ready.
5. Writes the API's address into `config.json` and deploys the frontend.
6. Fails the run unless `/health` reports `Healthy` within 3 minutes.

Only one deployment runs at a time. Other branches and pull requests never sign in to Azure.

### One-time setup

You need an Azure subscription where you can create app registrations and assign roles, and admin access to the
GitHub repository. Run the commands in [Azure Cloud Shell](https://shell.azure.com) (bash), in one session.

The `subject` in step 2 names this repository, with the numeric ids of its owner and of itself:
`repo:<owner>@<owner id>/<repository>@<repository id>:environment:production`. In a fork, replace it with yours;
`https://api.github.com/repos/<owner>/<repository>` shows both ids (`owner.id` and `id`).

**1. Resource group and resource providers.** The deployment identity has rights only inside the group, so it cannot
register providers itself.

Azure restricts where some subscriptions may create SQL servers (`RegionDoesNotAllowProvisioning`), which is why the
resources are in `centralus` and not `eastus2`. To use another region, change `location` in `infra/main.bicep` to one
that offers Static Web Apps and is `Available` here:

```sh
az rest --method get --query "[status, reason]" --output tsv --url   "https://management.azure.com/subscriptions/$(az account show --query id --output tsv)/providers/Microsoft.Sql/locations/centralus/capabilities?api-version=2023-08-01"
```

Resources cannot be moved: delete those already created in the old region before deploying again. The location of
the resource group itself does not matter.

```sh
az group create --name rg-taskmanager --location centralus
for namespace in Microsoft.App Microsoft.Sql Microsoft.Web Microsoft.ManagedIdentity \
    Microsoft.OperationalInsights Microsoft.Insights; do
  az provider register --namespace "$namespace" --wait
done
```

**2. Deployment identity**, which GitHub can use only from the `production` environment. No secret is created.

```sh
APP_ID=$(az ad app create --display-name taskmanager-deploy --query appId --output tsv)
OBJECT_ID=$(az ad sp create --id "$APP_ID" --query id --output tsv)
SUBSCRIPTION_ID=$(az account show --query id --output tsv)

az role assignment create --assignee-object-id "$OBJECT_ID" --assignee-principal-type ServicePrincipal \
  --role Contributor --scope "/subscriptions/$SUBSCRIPTION_ID/resourceGroups/rg-taskmanager"

# Lets the pipeline give the API's identity the right to send telemetry, and nothing else: the condition allows only
# the role Monitoring Metrics Publisher, only for service principals. Without this assignment the deployment fails
# with AuthorizationFailed at the role assignment.
CONDITION="$(cat <<'EOF'
((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {3913510d-42f4-4e42-8a64-420c390055eb} AND @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {3913510d-42f4-4e42-8a64-420c390055eb}))
EOF
)"
az role assignment create --assignee-object-id "$OBJECT_ID" --assignee-principal-type ServicePrincipal \
  --role "Role Based Access Control Administrator" \
  --scope "/subscriptions/$SUBSCRIPTION_ID/resourceGroups/rg-taskmanager" \
  --condition "$CONDITION" --condition-version 2.0

az ad app federated-credential create --id "$APP_ID" --parameters '{
  "name": "github-production",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:MisterSnake@36684081/ToDoList@1487816568:environment:production",
  "audiences": ["api://AzureADTokenExchange"]
}'

echo "AZURE_CLIENT_ID=$APP_ID"
echo "AZURE_TENANT_ID=$(az account show --query tenantId --output tsv)"
echo "AZURE_SUBSCRIPTION_ID=$SUBSCRIPTION_ID"
echo "AZURE_RESOURCE_GROUP=rg-taskmanager"
echo "AZURE_PRINCIPAL_OBJECT_ID=$OBJECT_ID"
echo "AZURE_PRINCIPAL_NAME=taskmanager-deploy"
```

If the sign-in step later fails with `AADSTS700213: No matching federated identity record found`, the error shows
the subject that GitHub sent. Set exactly that value, then re-run the failed jobs:

```sh
APP_ID=$(az ad app list --display-name taskmanager-deploy --query '[0].appId' --output tsv)
az ad app federated-credential update --id "$APP_ID" --federated-credential-id github-production --parameters '{
  "name": "github-production",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "<subject from the error>",
  "audiences": ["api://AzureADTokenExchange"]
}'
```

**3. GitHub environment.** In the repository: **Settings > Environments > New environment**, named `production`.
Under **Deployment branches and tags**, allow only `main`. Then add:

- **Environment variables**, on the **variables** tab and not as secrets, with these exact names:

  | Variable | Value |
  |----------|-------|
  | `AZURE_CLIENT_ID` | Application (client) id of `taskmanager-deploy` |
  | `AZURE_TENANT_ID` | Your tenant id |
  | `AZURE_SUBSCRIPTION_ID` | Your subscription id |
  | `AZURE_RESOURCE_GROUP` | `rg-taskmanager` |
  | `AZURE_PRINCIPAL_OBJECT_ID` | Object id of the service principal (not of the app registration) |
  | `AZURE_PRINCIPAL_NAME` | `taskmanager-deploy` |

  Step 2 prints them. To get the ids again later, in Cloud Shell:

  ```sh
  APP_ID=$(az ad app list --display-name taskmanager-deploy --query '[0].appId' --output tsv)
  echo "AZURE_CLIENT_ID=$APP_ID"
  echo "AZURE_PRINCIPAL_OBJECT_ID=$(az ad sp show --id "$APP_ID" --query id --output tsv)"
  echo "AZURE_TENANT_ID=$(az account show --query tenantId --output tsv)"
  echo "AZURE_SUBSCRIPTION_ID=$(az account show --query id --output tsv)"
  ```

  An empty `AZURE_CLIENT_ID` means the identity does not exist yet: do steps 1 and 2 first.

- **Environment secrets:** `JWT_SIGNING_KEY` and `PASSWORD_PEPPER`, each a different random value.

  Generate them in a terminal **on your own computer** (any folder), or in Azure Cloud Shell. Run the command once
  per secret and paste each output straight into its GitHub secret. Do not save the values in the repository.

  ```sh
  openssl rand -base64 48
  ```

  The output is one line of 64 characters. Git Bash on Windows, macOS and Linux include `openssl`. If your terminal
  does not find it, this does the same with Node.js:

  ```sh
  node -e "console.log(require('crypto').randomBytes(48).toString('base64'))"
  ```

> **Keep a copy of the pepper outside GitHub**, in a password manager. GitHub does not show a secret again, and a
> lost or changed pepper makes every stored password unusable. There is no rotation. Changing the signing key only
> signs everyone out.

**4. First deployment.** Push or merge to `main`. The first image creates a **private** package, which the Container
App cannot pull, so the first *Deploy to Azure* job fails. Open the repository's **Packages > taskmanager-api >
Package settings**, change the visibility to **Public**, and choose **Re-run failed jobs**. This is needed once. The
image holds no secrets. The run's summary ends with the address of the application.

If the sign-in step fails with `Not all values are present. Ensure 'client-id' and 'tenant-id' are supplied`, the
workflow got empty variables: check that they are **variables** (not secrets) of the `production` environment, with
the names above. Then choose **Re-run failed jobs**; no new commit is needed.

To preview what the template would change, from a clone of the repository with `az` signed in. The values only have
to be present for a preview:

```sh
API_IMAGE=ghcr.io/mistersnake/taskmanager-api:preview \
DEPLOYMENT_PRINCIPAL_OBJECT_ID="$OBJECT_ID" DEPLOYMENT_PRINCIPAL_NAME=taskmanager-deploy \
JWT_SIGNING_KEY=preview PASSWORD_PEPPER=preview \
az deployment group what-if --resource-group rg-taskmanager --parameters infra/main.bicepparam
```

### Cost safeguards

| Resource | Setting that keeps it free |
|----------|----------------------------|
| Azure SQL Database | Free offer; when the monthly amount is used up it **pauses until next month** instead of billing. Pauses after 1 idle hour. |
| Container App | Consumption plan, at most 1 replica, 0 when idle, within the monthly free grant. |
| Static Web App | Free plan. |
| Telemetry | One Log Analytics workspace, capped at **0.15 GB a day** (31 days stay under the free 5 GB a month) with 30-day retention. At the cap it stops collecting for the rest of the day instead of billing. Do not raise the cap in `infra/main.bicep`. |
| Images | No Azure Container Registry; the public GitHub registry holds the image. The Container Apps environment sends its console logs nowhere, so nothing is stored twice. |

The free database offer is limited per subscription, so the deployment can fail if the subscription has used it
up. Do not add resources or raise a SKU without checking the price, and check **Cost Management** for the resource
group after the first days.

### Operating it

- **Cold starts:** after an idle period the API starts from zero and the database resumes. The first request can take
  up to about a minute and a half; it waits rather than failing, and the frontend shows that the server is starting.
- **Health probes** only check that the port is open. Do not point a monitor at `/health`: it queries the database
  and would keep it from pausing, using up the free amount.
- **Requests, failures and logs** are in Application Insights for 30 days. In the Azure portal open the resource group
  `rg-taskmanager`, then `appi-taskmanager`: **Investigate > Failures** lists failed requests and exceptions,
  **Transaction search** finds individual requests, SQL calls and log messages, and **Monitoring > Logs** runs queries,
  for example the failed requests of the last day:

  ```kusto
  requests
  | where timestamp > ago(1d) and success == false
  | project timestamp, name, resultCode, duration, operation_Id
  | order by timestamp desc
  ```

  Requests to `/health` and SQL statement text are not recorded. After the very first deployment the role assignment
  takes a few minutes to apply, so the first telemetry can be missing. To follow console output live instead:

  ```sh
  az containerapp logs show --name ca-taskmanager-api --resource-group rg-taskmanager --follow
  ```

- **Rollback:** re-run the workflow run of an earlier commit on `main` (GitHub allows this for 30 days), or revert
  the commit. Migrations are **not** rolled back.
- **Teardown** deletes the application **and all its data**, then the deployment identity:

  ```sh
  az group delete --name rg-taskmanager
  az ad app delete --id "$(az ad app list --display-name taskmanager-deploy --query '[0].appId' --output tsv)"
  ```

  Also delete the `production` environment and the `taskmanager-api` package in GitHub.

## Dependency notes

- Passwords are hashed with `Konscious.Security.Cryptography.Argon2` (MIT).
- All NuGet versions are managed in `backend/Directory.Packages.props`.
- MediatR is pinned to **12.5.0**, the last Apache-2.0 release. Later versions use a dual commercial license,
  so do not upgrade it without reviewing the license.
- Coverage uses `coverlet.MTP` rather than `coverlet.collector`: xUnit v3 runs on Microsoft.Testing.Platform,
  which the .NET 11 SDK cannot drive through VSTest data collectors.
