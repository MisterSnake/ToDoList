# Design

## Context

See proposal.md (Why). The old name appears in five forms, and each one is caught by something different (or by nothing):

```
 Form                       Examples                                    Checked by
 -------------------------  ------------------------------------------  -------------------
 PascalCase identifier      namespaces, project/folder names, .slnx     compiler + tests
 PascalCase string literal  arch-test assembly names and prefix, EF     nothing (silent)
                            designer type names, coverage filters,
                            JWT issuer/audience, appsettings path in
                            StartupValidation.cs
 lowercase identifier       compose project, DB name/user/password,     runtime only
                            UserSecretsId, session key
 Display text               <title>, toolbar <h1>                       frontend specs
 Docs                       README (paths, commands, connection         nobody
                            strings, old-name sections, clone URL)
```

The same rename was done once before, from BallastLine to BallastLane (`openspec/changes/archive/2026-11-28-rename-to-ballastlane/`). This design follows that change and differs in three places:
- A plain replacement would turn the display text "BallastLane Task Manager" into "TaskManager Task Manager".
- The README's old-name sections are deleted instead of rewritten.
- The stale clone URL is fixed.

Clean Architecture layers: all four backend layers (Domain, Application, Infrastructure, Api) and both test projects are renamed, but nothing moves between layers. No command, query, repository, EF Core write path or Dapper read path changes behavior. Frontend: no component, signal or layout changes. Only one template string and one constant change.

In Development, startup uses the secrets committed in `appsettings.Development.json`. User secrets only override them. If secrets stored under the old `UserSecretsId` stop being read, the API still starts, but with the committed values.

## Goals / Non-Goals

**Goals:**
- A case-insensitive search for `ballast` in tracked file contents and paths matches only `openspec/changes/archive/**` and this change's own artifacts (see D2).
- Git history follows every moved file (it is detected as a rename, not a delete plus an add).
- The build has zero warnings, and every unit, integration and frontend test passes after the rename, with the same counts as before.

**Non-Goals:**
- No change to the database schema, the migration IDs or the API surface.
- No compatibility shims (for example, accepting tokens from the old issuer or reading the old session key).
- No README upgrade note for developers with an old setup (see D6).

## Decisions

### D1. Treat the rename as a refactor guarded by the existing suite, plus TDD for visible text
The display text has specs (`app.component.spec.ts`, `toolbar.component.spec.ts`). First their expectations change to `'Task Manager'` and they are run to see them fail, then the templates change. The backend rename changes no behavior, so the existing unit and integration suites are the safety net, and they must be green before and after.
Alternative considered: a new test that scans the repo for the old name. Rejected because it would need to know about the excluded paths, and it adds upkeep. A verification search in the final task covers this instead.

### D2. Replace text in a fixed order, then move files with `git mv`
The replacement uses exact-case pairs, applied in this order:

```
 1. "BallastLane Task Manager"  ->  "Task Manager"     (display text; must run first)
 2. "BallastLane"               ->  "TaskManager"      (identifiers, strings, paths in docs)
 3. "ballastlane"               ->  "taskmanager"      (compose, DB, secrets ID, session key;
                                                        ballastlane_local -> taskmanager_local
                                                        and ballastlane-api -> taskmanager-api
                                                        follow from it)
```

Pair 1 comes first because pair 2 would otherwise produce "TaskManager Task Manager". A search found no other casing in tracked files (for example `BALLASTLANE` or `Ballast Lane`), and the case-insensitive final search proves none is left behind. README sections that are deleted (D6) are removed before the replacement, so the replacement never rewrites them. File contents are replaced first, then folders and files are renamed with `git mv` (projects, `.csproj`, `.slnx`). Folder moves are kept separate from content edits so Git can match each moved file to its old path.
Excluded: `openspec/changes/archive/**`, `bin/`, `obj/`, `node_modules/`, `.git/`, and this change's own artifacts in `openspec/changes/rename-to-task-manager/`, which describe the rename and move under the archive when the change is archived.
Alternative considered: IDE "rename project" refactorings. Rejected because they miss the string literals, the compose and appsettings values, and the docs.

### D3. Update the strings in EF Core migration designer and snapshot files, and add no new migration
The `.Designer.cs` files and `AppDbContextModelSnapshot.cs` refer to entities by CLR name (`"BallastLane.Domain.Users.User"`). They are updated by the same replacement. The migration IDs and the `Up`/`Down` bodies do not change, so `__EFMigrationsHistory` stays valid. Running `dotnet ef migrations has-pending-model-changes` afterwards proves that the snapshot matches the model.

### D4. Change all local runtime identifiers together, with no compatibility code
The DB name, user and password change together in `docker-compose.yml`, `appsettings.Development.json` and the README's connection-string examples, so they stay consistent. The new compose project name gives a new volume (`taskmanager_<volume>`), and that alone provides the fresh database. The JWT issuer and audience and the session key change without fallbacks: this is a dev-stage project, and the only effect is that users are signed out.

### D5. Delete `bin/` and `obj/` before the first build
Old `obj/` folders hold generated `AssemblyInfo` and `project.assets.json` files with the old names. Once the projects move, these can cause duplicate-attribute or stale-reference build errors. Delete them before the first build after the move.

### D6. Delete the README's old-name sections instead of writing an upgrade note
Two README passages exist only because of the old name: the "Upgrading from BallastLine" section, and the warning about the old `demo@ballastlane.example` account. Both are deleted, and no "Upgrading from BallastLane" note replaces them. The steps for an old local setup live only in this design's Migration Plan, which is kept under the archive.
Alternative considered: an "Upgrading from BallastLane" note, as the previous rename had. Rejected because the only old setups are the owner's own, and a permanent note would keep the company name in the README, which this change exists to remove.
The clone URL and `cd` line are corrected to `https://github.com/MisterSnake/ToDoList.git` and `cd ToDoList`, which match the current `origin` remote.

## Risks / Trade-offs

- [A string literal is missed and nothing fails: coverage filters match nothing, or the architecture tests check nothing] -> The final search must return only the exclusions in D2. The combined coverage report must show non-zero coverage for every `TaskManager.*` assembly. `DependencyRuleTests` must check real assemblies; it must not pass only because it found none.
- [The replacement order is wrong and the UI shows "TaskManager Task Manager"] -> D1's specs expect exactly "Task Manager" and would fail. The final search also looks for `TaskManager Task Manager`.
- [An old `ballastlane` volume stays on a developer's machine and uses disk space] -> No README note (D6). The owner runs `docker compose -p ballastlane down -v` once (see the Migration Plan). Nothing breaks if it is left behind, because the new compose project uses a new volume and the old container no longer runs.
- [An old database still holds the public-password demo account, and the README no longer warns about it] -> That account exists only in databases created under the old name, which the Migration Plan deletes. Accepted.
- [Developers who stored custom secrets lose them without warning, and the API starts with the committed dev values] -> Accepted for a project with one active developer. Listed in the Migration Plan.
- [Case-only collisions on Windows] -> Not a risk: "BallastLane" -> "TaskManager" changes letters, not only case.
- [Merge conflicts with other branches in flight] -> Land the change on its own branch and merge it quickly. Other branches rebase onto it.

## Migration Plan

For a machine set up under the old name:

1. Before pulling, stop the API and the frontend, then remove the old database. This **permanently deletes its data**, which is not migrated: `docker compose -p ballastlane down -v`.
2. Pull, delete `backend/**/bin` and `backend/**/obj`, then run `docker compose up -d --wait`, `dotnet restore TaskManager.slnx` and `dotnet ef database update --project src/TaskManager.Infrastructure --startup-project src/TaskManager.Api`.
3. If you used custom secrets, set them again under `taskmanager-api` (`dotnet user-secrets set ... --project src/TaskManager.Api`).
4. Sign in again in the browser.

Rollback: revert the commit and run the same steps with the names swapped.
