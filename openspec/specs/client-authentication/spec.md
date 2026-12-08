# client-authentication Specification

## Purpose

Makes the frontend require authentication on arrival, lets users log in, sign up and log out, keeps the signed-in user's identity available to the whole application, and provides the toolbar that hosts navigation.

## Requirements

### Requirement: Unauthenticated users are sent to login
Every route except the login and sign-up pages SHALL require an active session. A user without one SHALL be redirected to the login page, and after logging in SHALL return to the page they originally requested.

#### Scenario: First visit
- **WHEN** a user without a session opens the application
- **THEN** the login page is shown

#### Scenario: Deep link without a session
- **WHEN** a user without a session opens a protected URL
- **THEN** they are redirected to the login page
- **AND** after a successful login they are taken to the URL they originally requested

#### Scenario: Authenticated user opens login or sign-up
- **WHEN** a user with an active session opens the login or sign-up page
- **THEN** they are redirected to the task list

### Requirement: Login view
The login page SHALL ask for email and password, validate that both are present before submitting, and show a failed login as one message inside the form, without saying which field was wrong.

#### Scenario: Successful login
- **WHEN** the user submits a valid email and password
- **THEN** a session is started
- **AND** the user is taken to the originally requested page, or to the task list when there is none

#### Scenario: Invalid credentials
- **WHEN** the backend answers the login with 401
- **THEN** the form shows a single "Invalid email or password" message
- **AND** the message is not shown in the global error display

#### Scenario: Empty fields
- **WHEN** the user submits the form with an empty email or password
- **THEN** no request is sent and the form marks the missing fields as required

#### Scenario: Too many attempts
- **WHEN** the backend answers the login with 429
- **THEN** the form tells the user to wait before trying again

#### Scenario: Submitting state
- **WHEN** a login request is in progress
- **THEN** the submit button is disabled and a progress indicator is shown

### Requirement: Sign-up view
The sign-up page SHALL ask for email, display name, password and password confirmation, and SHALL check on the client the same length and format rules as the backend, plus that both passwords match. Field errors returned by the backend SHALL be shown next to the matching fields.

#### Scenario: Client-side validation
- **WHEN** the user enters an invalid email, an empty display name, a password shorter than 8 characters, or a confirmation that does not match
- **THEN** the form shows a message next to each invalid field and does not submit

#### Scenario: Backend field errors
- **WHEN** the backend answers the sign-up with 400 and field errors
- **THEN** each message is shown next to its matching field

#### Scenario: Sign-up accepted
- **WHEN** the backend answers the sign-up with 202
- **THEN** the user is taken to the login page with the email pre-filled
- **AND** a neutral message says that, if the account could be created, they can now log in
- **AND** no session is started

### Requirement: Session holds the signed-in user's identity
After a successful login, the application SHALL keep the access token, its expiry and the user's `id` and `displayName` as application-wide state. The session SHALL persist in session storage so it survives a page reload in the same browser tab and ends when the tab is closed.

#### Scenario: Identity available after login
- **WHEN** a user logs in successfully
- **THEN** the user's `id` and `displayName` are available to any part of the application

#### Scenario: Page reload
- **WHEN** a signed-in user reloads the page before the token expires
- **THEN** they stay signed in without logging in again

#### Scenario: Expired stored session
- **WHEN** the application starts with a stored session whose expiry has passed
- **THEN** the stored session is discarded and the user is sent to the login page

### Requirement: Access token is attached to backend calls
Every backend call SHALL carry the access token as a bearer token, except calls to the login and sign-up endpoints, which SHALL never carry it.

#### Scenario: Protected call
- **WHEN** a signed-in user's application calls a protected backend endpoint
- **THEN** the request includes an `Authorization: Bearer <token>` header

#### Scenario: Auth endpoints
- **WHEN** the application calls the login or sign-up endpoint
- **THEN** the request has no `Authorization` header

### Requirement: Session ends when the backend rejects the token
When a call that carried the access token receives 401, the application SHALL end the session, send the user to the login page, and tell them their session has expired.

#### Scenario: Token rejected
- **WHEN** a protected call returns 401
- **THEN** the session is cleared
- **AND** the user is redirected to the login page with a "session expired" message
- **AND** the error is not shown in the global error display

#### Scenario: Token expires while the app is open
- **WHEN** the token's expiry passes while the user is on a protected page
- **THEN** the session is cleared and the user is redirected to the login page

### Requirement: Logout
A signed-in user SHALL be able to log out from the toolbar. Logging out SHALL clear the session from memory and session storage and show the login page.

#### Scenario: User logs out
- **WHEN** the user selects "Log out"
- **THEN** the session is cleared from memory and session storage
- **AND** the login page is shown

#### Scenario: Back navigation after logout
- **WHEN** the user presses the browser back button after logging out
- **THEN** protected pages are not shown and the user stays on the login page

### Requirement: Application toolbar
The application SHALL show a toolbar on every page. Without a session it SHALL offer "Log in" and "Sign up". With a session it SHALL show the user's display name and a "Log out" action, and it SHALL be the place where future feature navigation is added.

#### Scenario: Anonymous toolbar
- **WHEN** no user is signed in
- **THEN** the toolbar shows the application name, "Log in" and "Sign up"

#### Scenario: Authenticated toolbar
- **WHEN** a user is signed in
- **THEN** the toolbar shows the user's display name and a "Log out" action
- **AND** it does not show "Log in" or "Sign up"

#### Scenario: Narrow screens
- **WHEN** the application is shown on a screen 600px wide or narrower
- **THEN** all toolbar actions remain reachable without horizontal scrolling, using a compact menu when needed

### Requirement: Auth views are responsive
The login and sign-up pages SHALL be usable on both mobile and desktop widths.

#### Scenario: Mobile width
- **WHEN** the login or sign-up page is shown at 375px width
- **THEN** the form fills the available width with no horizontal scrolling

#### Scenario: Desktop width
- **WHEN** the login or sign-up page is shown at 1280px width
- **THEN** the form is centered with a constrained width
