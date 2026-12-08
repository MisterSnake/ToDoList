# Tasks

## 1. Baseline

- [x] 1.1 On a clean tree, record the green baseline: `dotnet build BallastLane.slnx` (zero warnings), `dotnet test --solution BallastLane.slnx` (unit and integration) and `npm test` in `frontend/` all pass. Save the pass counts to compare after the rename.
- [x] 1.2 Record the full list of tracked files whose contents or path match `ballast`, ignoring case (`git grep -il ballast` plus `git ls-files | grep -i ballast`). Use it as the worklist and to compare against in 6.1.

## 2. Frontend display text and session key (TDD)

- [x] 2.1 Change the expectations in `app.component.spec.ts` and `toolbar.component.spec.ts` to `'Task Manager'`, and make them reject `'BallastLane'` (for example, also assert that the heading text does not contain it). Run `npm test` and verify both specs fail.
- [x] 2.2 Change the `<title>` in `frontend/src/index.html` and the `<h1>` in `toolbar.component.html` to "Task Manager" (D2, pair 1). Run `npm test` and verify that the specs from 2.1 pass.
- [x] 2.3 Change `SESSION_STORAGE_KEY` in `session.ts` to `'taskmanager.session'`. Run `npm test` and verify that the session specs pass and that no spec still uses `'ballastlane.session'`.
- [x] 2.4 Change the README title (line 1) to `# Task Manager` and any other "BallastLane Task Manager" display text in the README to "Task Manager". Verify by searching the README for `BallastLane Task Manager`: no results.

## 3. Backend code identity (refactor guarded by the suite)

- [x] 3.1 Replace `BallastLane` with `TaskManager` (exact case) in every file under `backend/` (D2: skip `bin/` and `obj/`). This covers the namespaces and `using` directives, the `ProjectReference` paths, the `.slnx` entries, the assembly-name constants and `StartsWith("BallastLane.")` prefix in `DependencyRuleTests.cs`, the fully qualified name in `JwtAccessTokenIssuerTests.cs`, the path in `StartupValidation.cs`, the type names in the EF designer and snapshot files (D3), the JWT issuer and audience in `appsettings.json`, and the filters in `coverage.ps1` and `coverage.sh`. Verify by searching `backend/` file contents for `BallastLane` with exact case: no results.
- [ ] 3.2 Use `git mv` to rename the six project folders, their `.csproj` files and `BallastLane.slnx` to `TaskManager.*`. Verify that `git status` shows them as renames (`R`), not as deletes plus adds.
  - Note: moved with `git mv`, but Git reports `TaskManager.slnx` as a delete plus an add because most of its lines changed. Accepted: the file only lists the projects.
- [x] 3.3 Delete every `backend/**/bin` and `backend/**/obj` folder (D5), then run `dotnet build TaskManager.slnx`. Verify zero warnings and zero errors.
- [x] 3.4 Run the unit tests (`dotnet test --project tests/TaskManager.UnitTests`). Verify that the pass count matches the baseline from 1.1, and that `DependencyRuleTests` checks the `TaskManager.*` assemblies (it must not pass only because it found nothing to check, for example confirm that `ReferencesOf(Api)` is not empty).
- [x] 3.5 Run `dotnet ef migrations has-pending-model-changes --project src/TaskManager.Infrastructure --startup-project src/TaskManager.Api`. Verify that it reports no pending changes and that no new migration file was created.
- [x] 3.6 Update the README's backend paths and commands: `TaskManager.slnx`, `src/TaskManager.*`, `tests/TaskManager.*`, the "Repository layout" tree, and the `dotnet ef`, `dotnet run`, `dotnet test` and `user-secrets` commands. Verify by searching the README for `BallastLane` with exact case: the only results are in sections that 5.1 deletes.

## 4. Local runtime configuration

- [x] 4.1 Replace `ballastlane` with `taskmanager` (exact case) in `docker-compose.yml` (project name, `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, healthcheck), in `appsettings.Development.json` (connection string) and in the `UserSecretsId` in `TaskManager.Api.csproj` (`taskmanager-api`). Verify that the database name, user and password in compose match the connection string in appsettings.
- [x] 4.2 Run `docker compose up -d --wait` to start a fresh `taskmanager` database, then `dotnet ef database update` against the renamed projects. Verify that all three migrations are applied to an empty database.
- [x] 4.3 Run the integration tests (`dotnet test --project tests/TaskManager.IntegrationTests`). Verify that the pass count matches the baseline from 1.1, including the JWT and startup-validation tests.
- [x] 4.4 Run the API. Verify that `/health` reports Healthy, that registering a new user and logging in returns an access token, and that the token's `iss` and `aud` claims are `TaskManager.Api` and `TaskManager.Client`.
- [x] 4.5 Update the README's connection strings (the Troubleshooting examples for PowerShell and bash) to `Database=taskmanager;Username=taskmanager;Password=taskmanager_local`. Verify that they match `docker-compose.yml` (except for the port, where the example deliberately uses 5433).

## 5. README cleanup

- [x] 5.1 Delete the whole "Upgrading from BallastLine" section (from its `###` heading to the next heading) and the blockquote about the old `demo@ballastlane.example` account in the "Database" section (D6). Do not add an upgrade note. Verify that the headings around them still read in order and that no Markdown link points to the deleted section (search for `#upgrading`).
- [x] 5.2 Change the clone URL and `cd` line in the Quick start to `git clone https://github.com/MisterSnake/ToDoList.git` and `cd ToDoList`. Verify that the URL matches `git remote get-url origin`.

## 6. Final verification

- [x] 6.1 Search tracked file contents and paths for `ballast`, ignoring case. Verify that the only matches are under `openspec/changes/archive/` and in this change's own artifacts (`openspec/changes/rename-to-task-manager/`). Also search for `TaskManager Task Manager`: no results.
- [x] 6.2 Generate the combined coverage report (`backend/coverage.ps1` or `coverage.sh`). Verify that it includes every `TaskManager.*` assembly with non-zero coverage, roughly matching the baseline.
- [ ] 6.3 Follow the README Quick start from a fresh database, word for word. Verify that every command runs as written.
  - Note: not run. Windows Smart App Control blocks the locally built .NET DLLs. Tests, coverage, migrations and the API were verified in a Linux .NET SDK container instead. Archived unverified by the owner's decision.
- [x] 6.4 Run the frontend against the API. Verify that the browser tab and toolbar show "Task Manager" at desktop and mobile widths, and that sign-up, sign-in and the task list work.

## Workflow follow-up

- On the owner's machine, run the steps in the design's Migration Plan once: remove the old database with `docker compose -p ballastlane down -v`, set custom user secrets again, and sign in again.
- Archive the change after review.
