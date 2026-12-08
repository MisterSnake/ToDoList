# Tasks

Run frontend commands from `frontend/`.

## 1. Status view at `/status`

- [x] 1.1 Move the health view tests to `features/status/`, expect `StatusComponent`, and replace "is the default route" with a test that a signed-in user opening `/status` sees the view. In the route guard tests, add that an anonymous visit to `/status` goes to login with `returnUrl=%2Fstatus`. Verify with `npm test -- --watch=false` that the status view tests fail because the component and route do not exist yet.
- [x] 1.2 Rename `features/home/` to `features/status/` and `HomeComponent` to `StatusComponent` (files, selector and stylesheet), and add the lazy `status` route to the guarded group. The root route renders `StatusComponent` until 2.2. Update references in the route guard tests and verify `npm test -- --watch=false` passes.

## 2. Task list as the start page

- [x] 2.1 Update the route guard tests so that, for a signed-in user, `/`, `/login`, `/register`, `/login?returnUrl=%2Fx` and an unknown URL all end at `/tasks` showing the task list. Keep the tests that session end protects pages again and that anonymous `/` goes to login. Verify the updated tests fail.
- [x] 2.2 Replace the root component route with a full-match redirect to `tasks` (see design.md) and verify `npm test -- --watch=false` passes, including the login component's tests for the default and requested destinations.

## 3. Documentation

- [x] 3.1 Update the README: the first-run step (login opens the task list, and `/status` shows backend and database health), the troubleshooting rows that mention the home view, and the list of pages. Verify that searching the README for "home view" finds nothing.

## 4. Integration checks

- [x] 4.1 Run `npm test -- --watch=false --coverage` and `npm run build`, and verify that both succeed and the coverage report includes the status view and routes.
- [x] 4.2 Generate the combined (unit + integration) backend coverage report as described in the README and verify that it is produced with all tests passing. This change touches no backend code.
- [x] 4.3 With the app running, verify in the browser: login opens `/tasks`; `/` and an unknown URL lead to `/tasks`; the toolbar title opens the task list; `/status` shows health; and opening `/status` or `/tasks/new` while signed out returns there after login.
