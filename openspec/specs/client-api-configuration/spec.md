# client-api-configuration Specification

## Purpose

Lets one frontend build talk to the backend wherever it is deployed, by reading the API base URL from configuration
at startup instead of compiling it in.

## Requirements

### Requirement: API base URL is read at startup
Before the application shows any view or sends any backend call, the frontend SHALL load a configuration file
served next to the application and read the API base URL from it. An empty base URL SHALL mean "same origin", which
local development uses with its proxy.

#### Scenario: Deployed configuration
- **WHEN** the configuration file sets the API base URL to `https://api.example.net`
- **THEN** the application starts and uses that base URL

#### Scenario: Local development
- **WHEN** the configuration file leaves the API base URL empty
- **THEN** backend calls go to the same origin as the application, for example `/api/tasks`

#### Scenario: No call before configuration
- **WHEN** the application starts
- **THEN** no backend call is sent before the configuration file has been loaded

### Requirement: Every backend call uses the API base URL
Every backend call, including the health check and the authentication endpoints, SHALL be sent to the configured
base URL followed by the call's path, with exactly one `/` between them. Calls to other URLs SHALL NOT be changed.

#### Scenario: Task call
- **WHEN** the base URL is `https://api.example.net` and the task list is loaded
- **THEN** the request goes to `https://api.example.net/api/tasks` with the existing query parameters

#### Scenario: Health and auth calls
- **WHEN** the base URL is `https://api.example.net` and the status view loads or the user logs in
- **THEN** the requests go to `https://api.example.net/health` and `https://api.example.net/api/auth/login`

#### Scenario: Trailing slash in configuration
- **WHEN** the base URL is `https://api.example.net/`
- **THEN** the task list request goes to `https://api.example.net/api/tasks`

#### Scenario: Token still attached
- **WHEN** a signed-in user's call is sent to the configured base URL
- **THEN** it carries the access token, following the existing rule that auth endpoints carry none

#### Scenario: Configuration file not changed
- **WHEN** the application loads its configuration file
- **THEN** that request is sent to the application's own origin, not to the API base URL

### Requirement: Configuration failure is reported
If the configuration file cannot be loaded or is invalid, the frontend SHALL NOT fall back to a guessed URL. It SHALL
show a message that the application could not start, with an option to retry, on both mobile and desktop widths.

#### Scenario: Configuration file missing
- **WHEN** the configuration file request fails
- **THEN** a message says the application could not be started
- **AND** no backend call is sent

#### Scenario: Invalid base URL
- **WHEN** the configuration file sets the API base URL to a value that is not an absolute `http` or `https` URL and is not empty
- **THEN** the same message is shown

#### Scenario: Retry
- **WHEN** the user chooses retry after a configuration failure and the file now loads
- **THEN** the application starts normally
