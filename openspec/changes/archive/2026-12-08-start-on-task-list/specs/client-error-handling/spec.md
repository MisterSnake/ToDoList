# Spec Delta

## RENAMED Requirements

- FROM: `### Requirement: Home view shows backend health`
- TO: `### Requirement: Status view shows backend health`

## MODIFIED Requirements

### Requirement: Status view shows backend health
The status view at `/status` SHALL call the backend health endpoint on load and show whether the backend and database are healthy. It SHALL show a loading state while waiting and work on both mobile and desktop screen widths.

#### Scenario: Backend healthy
- **WHEN** the status view loads and the health endpoint reports `Healthy`
- **THEN** the view shows that the backend and database are available

#### Scenario: Backend unhealthy
- **WHEN** the status view loads and the health endpoint responds with 503
- **THEN** the view shows that the database is unavailable

#### Scenario: Backend unreachable
- **WHEN** the status view loads and the backend cannot be reached
- **THEN** the view shows that the backend is unreachable

#### Scenario: Loading state
- **WHEN** the status view is waiting for the health response
- **THEN** a loading indicator is shown

#### Scenario: Opening the status view
- **WHEN** a signed-in user opens `/status`
- **THEN** the status view is shown

#### Scenario: Opening the status view without a session
- **WHEN** a user without a session opens `/status`
- **THEN** they are redirected to the login page
- **AND** after a successful login they are taken to `/status`
