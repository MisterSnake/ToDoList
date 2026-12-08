# Proposal

## Why

The project was built for a company, BallastLane, and its name is everywhere: the UI, code identifiers, local runtime configuration and the docs. The project will now be used for other purposes, so it needs a neutral name: "Task Manager" in the UI and `TaskManager` in code.

## What Changes

- **UI text (frontend):** the browser title and the toolbar heading change from "BallastLane Task Manager" to "Task Manager".
- **Code identity (backend):** rename the six projects and their folders (`BallastLane.Api`, `.Application`, `.Domain`, `.Infrastructure`, `.UnitTests`, `.IntegrationTests`) to `TaskManager.*`, and the solution file from `BallastLane.slnx` to `TaskManager.slnx`. Also rename every root namespace and `using`, and the name strings the compiler does not check: the assembly names in the architecture tests, the `appsettings` path in the startup-validation tests, the CLR type names in the EF Core migration designer and snapshot files, and the coverage filters in `coverage.ps1` and `coverage.sh`.
- **Local runtime configuration (both apps):**
  - **BREAKING (local dev):** the Docker Compose project name, the database name and the database user change from `ballastlane` to `taskmanager`, and the database password changes from `ballastlane_local` to `taskmanager_local`. Existing local databases are not migrated: developers start from a fresh volume.
  - **BREAKING (local dev):** `UserSecretsId` changes to `taskmanager-api`, so secrets stored under the old ID are no longer read.
  - The JWT issuer and audience become `TaskManager.Api` / `TaskManager.Client`, so tokens already issued stop working.
  - The frontend session storage key becomes `taskmanager.session`, so existing browser sessions are signed out.
- **Docs (README):**
  - Replace every reference to the old name.
  - Fix the stale clone URL (`MisterSnake/BallastLineTaskManager`) so it points to the current repository, `MisterSnake/ToDoList`.
  - Remove the "Upgrading from BallastLine" section and the note about the old `demo@ballastlane.example` account, and add no upgrade note in their place.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. No spec states the product name: `client-authentication` refers only to "the application name". This change sets `skip_specs: true`.

## Impact

- **Applications affected:** both backend and frontend.
- **Code:** about 173 files across `backend/`, `frontend/src/`, `docker-compose.yml`, `README.md` and the coverage scripts. Project folders move with `git mv`.
- **APIs:** endpoints, routes and response shapes do not change. Only the token issuer and audience values change.
- **Database:** the schema does not change and there are no new migrations. Migration IDs and `__EFMigrationsHistory` stay the same. Only the designer metadata strings are updated.
- **Developers:** after pulling, each developer must remove the old `ballastlane` volume, start a fresh database, set any custom user secrets again and sign in again. Because the README gets no upgrade note, these steps are recorded only in this change's design.

## Out of Scope

- Archived OpenSpec changes under `openspec/changes/archive/`. They are historical records and stay unchanged, including the folder named `2026-11-28-rename-to-ballastlane`.
- Rewriting git history. Past commits keep the old name.
- Renaming the local clone folder or the GitHub repository (it is already `ToDoList`).
- Migrating data from an existing `ballastlane` database into the renamed one.
- Any behavior change other than the name.
