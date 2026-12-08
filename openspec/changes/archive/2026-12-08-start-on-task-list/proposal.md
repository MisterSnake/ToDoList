# Proposal

## Why

After logging in, users land on a "System status" view that only reports backend and database health. The task list is what they signed in for, so the application should start there.

## What Changes

Affected application: **frontend** only.

- The application root `/` redirects to the task list at `/tasks`. As a result, the task list is shown after a login with no requested page, when a signed-in user opens the login or sign-up page, for unknown URLs and from the toolbar title.
- The system status view moves from `/` to `/status`. It still requires a session, has no toolbar link, and its content and behavior are unchanged.
- A login that follows a redirect from a protected page still returns the user to the requested page, including `/status`.
- The README is updated for the new start page and the new location of the status view.

Out of scope:

- Any backend change, including `GET /health`.
- Any change to the task list, such as its content, filtering or pagination.
- A toolbar or menu link to the status view, and removing the "Tasks" toolbar entry.
- Making the status view available without a session.
- Changes to the status view's design or content.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `client-authentication`: the default destination after login, and for signed-in users who open the login or sign-up page, becomes the task list instead of the home page.
- `client-task-management`: adds the task list as the application's start page, covering the root URL and unknown URLs.
- `client-error-handling`: the backend health view is no longer the home view. It becomes the status view at `/status`.

## Impact

- Frontend routing (`app.routes.ts`) and the status view, currently under `features/home/`.
- Route guard and status view tests.
- README: first-run steps, troubleshooting rows and the list of pages.
- No API, database or dependency changes.
