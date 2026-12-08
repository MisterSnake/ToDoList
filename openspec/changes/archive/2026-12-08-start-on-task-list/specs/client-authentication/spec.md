# Spec Delta

## MODIFIED Requirements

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
