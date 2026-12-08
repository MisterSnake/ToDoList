# Spec Delta

## ADDED Requirements

### Requirement: Task list is the start page
For a signed-in user, the application root and any unknown URL SHALL lead to the task list at `/tasks`. The task list SHALL load and paginate the same way however it is reached.

#### Scenario: Opening the application with a session
- **WHEN** a signed-in user opens `/`
- **THEN** the task list is shown
- **AND** the URL is `/tasks`

#### Scenario: Unknown URL
- **WHEN** a signed-in user opens a URL that matches no page
- **THEN** they are redirected to `/tasks`

#### Scenario: Toolbar title
- **WHEN** a signed-in user selects the application name in the toolbar
- **THEN** the task list is shown

#### Scenario: Login after opening the application
- **WHEN** a user without a session opens `/` and then logs in successfully
- **THEN** the task list is shown at `/tasks`
