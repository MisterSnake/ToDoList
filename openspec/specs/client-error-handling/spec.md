# client-error-handling Specification

## Purpose

Makes the frontend turn every failed backend call into one consistent error model and show it the same way, whether or not the server answered with ProblemDetails.

## Requirements

### Requirement: ProblemDetails responses are parsed into a common error model
When a backend call fails with a ProblemDetails body, the frontend SHALL convert it into a common error model with the status, title, optional detail, optional trace identifier and optional field errors.

#### Scenario: Server error with ProblemDetails
- **WHEN** a backend call returns 500 with a ProblemDetails body
- **THEN** the resulting error model has status 500 and the body's `title`
- **AND** it includes the body's `traceId` when present

#### Scenario: Validation error with field errors
- **WHEN** a backend call returns 400 with a ProblemDetails body containing `errors`
- **THEN** the resulting error model contains the field errors, keyed by field name, with all their messages

### Requirement: Non-ProblemDetails failures are normalized
When a backend call fails without a ProblemDetails body (network failure, timeout, or a non-JSON or unrecognized body), the frontend SHALL still produce the common error model, with a generic, user-friendly title.

#### Scenario: Network failure
- **WHEN** a backend call fails because the server cannot be reached
- **THEN** the resulting error model has a status indicating no response, and a title saying the server is unreachable

#### Scenario: Unrecognized error body
- **WHEN** a backend call returns an error status with a body that is not ProblemDetails
- **THEN** the resulting error model has the HTTP status and a generic title

### Requirement: Errors are displayed consistently
The application SHALL show non-validation errors in one shared place in the app shell, with the title, the detail when present and the trace identifier when present. The user SHALL be able to dismiss it. Two cases SHALL NOT use the shared display: an error from a call whose view declared that it shows its own errors, and a 401 from a call that carried an access token, which ends the session instead.

#### Scenario: Error shown to the user
- **WHEN** a backend call fails with a non-validation error
- **THEN** the shared error display shows the error's title
- **AND** it shows the trace identifier when one is available

#### Scenario: User dismisses the error
- **WHEN** the user dismisses the displayed error
- **THEN** the error is no longer shown

#### Scenario: View handles its own errors
- **WHEN** a call made by a view that declared it shows its own errors fails, for example a login rejected with 401
- **THEN** the shared error display does not show the error
- **AND** the calling view receives the error model

#### Scenario: Expired session
- **WHEN** a call that carried an access token fails with 401
- **THEN** the shared error display does not show the error

### Requirement: Validation errors are available to the calling view
Field errors from a 400 validation response SHALL be passed back to the code that made the call, so a form can show messages next to the matching fields. They SHALL NOT be shown only as a generic global message.

#### Scenario: Validation errors reach the caller
- **WHEN** a backend call returns 400 with field errors
- **THEN** the caller receives the error model with the field errors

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

### Requirement: Slow backend calls show a starting notice
When any backend call has not answered after 5 seconds, the application SHALL show a non-blocking notice in the app
shell saying the server is starting and may take up to a minute. The notice SHALL disappear when no backend call has
been waiting 5 seconds or more. The frontend SHALL NOT cancel a call for being slow before 90 seconds.

#### Scenario: Cold start
- **WHEN** a backend call is still waiting after 5 seconds
- **THEN** the starting notice is shown
- **AND** the user can still see the current view

#### Scenario: Call answers
- **WHEN** the slow call answers, successfully or with an error, and no other call has been waiting 5 seconds or more
- **THEN** the starting notice is no longer shown
- **AND** an error answer is handled by the existing error rules

#### Scenario: Fast call
- **WHEN** a backend call answers within 5 seconds
- **THEN** the starting notice is never shown

#### Scenario: Waiting for up to a minute
- **WHEN** a backend call takes 60 seconds to answer
- **THEN** the frontend has not cancelled it and handles its answer normally

#### Scenario: Notice on small screens
- **WHEN** the starting notice is shown on a mobile screen width
- **THEN** it fits the screen and does not hide the view's main actions
