# Design

## Context

See proposal.md - Why. In `app.routes.ts`, the guarded route group renders `HomeComponent` (the health view) at its empty path. The login page's default destination, the guest guard, the wildcard route and the toolbar title all point to `/`.

## Goals / Non-Goals

**Goals:**
- Change the start page in one place, the route configuration.
- Keep one URL for the task list.

**Non-Goals:**
- Changing the login component, the guards or the toolbar.
- Changing how the health view gets or shows its data.

## Decisions

### Redirect `/` to `/tasks`
The empty path inside the guarded group becomes a full-match redirect to `tasks`. Everything that already navigates to `/` then reaches the task list. The redirect stays inside the guarded group, so an anonymous visit to `/` still goes to login.

Alternatives considered:
- Render the task list at `/`: this gives the list two URLs and separates it from `/tasks/new` and `/tasks/:id`.
- Change the login component's and guest guard's destination to `/tasks`: this repeats the path and leaves the health view at `/` for unknown URLs and the toolbar title.

### Rename the home feature to status
`features/home/` becomes `features/status/` and `HomeComponent` becomes `StatusComponent` (selector `app-status`, with its stylesheet and tests renamed to match). `HealthService` keeps its name. The view is no longer the home page, so the old names would mislead. Keeping them would make a smaller diff but was rejected for that reason.

### Lazy-load the status view
`status` is added to the guarded group with `loadComponent`, like the task pages. Few visits need it, so it does not belong in the initial bundle.

### Components, state and responsiveness
No new components or state. The status view stays a standalone component with the same signal-based state, layout and Angular Material components. The task list is unchanged.

## Risks / Trade-offs

- [The wildcard redirects to `''`, which now redirects again, and the router might not follow both] → The unknown-URL route test covers this. If it fails, point the wildcard directly to `tasks`.
- [Nothing in the UI links to the status view] → Accepted, since it is a diagnostic page. The README documents its URL.
- [Bookmarks of `/` no longer show system status] → Accepted. They now open the task list.
