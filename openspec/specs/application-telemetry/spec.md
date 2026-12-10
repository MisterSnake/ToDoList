# application-telemetry Specification

## Purpose

Defines what the deployed API reports about its own behavior to stored telemetry, what it leaves out, when reporting
is enabled, and how the telemetry service authenticates the API, so that past failures can be investigated.

## Requirements

### Requirement: Deployed API records requests, dependencies, exceptions and logs
When telemetry is enabled, the API SHALL send to Application Insights every handled HTTP request (route, status code,
duration), every database call it makes (target and duration), every unhandled exception with its stack trace, and
every log message at level Information or above.

#### Scenario: Request recorded
- **WHEN** telemetry is enabled and a client calls `GET /api/tasks`
- **THEN** a request record with the route, status code and duration appears in Application Insights

#### Scenario: Failed request recorded
- **WHEN** telemetry is enabled and a request ends with status 401, 404, 429 or 500
- **THEN** the request record carries that status code
- **AND** the ProblemDetails response the client receives is unchanged

#### Scenario: Database call recorded
- **WHEN** telemetry is enabled and a request reads or writes tasks
- **THEN** a dependency record for the database call, with its duration, is linked to that request

#### Scenario: Unhandled exception recorded
- **WHEN** telemetry is enabled and a request throws an exception that the global exception handler turns into a 500
- **THEN** an exception record with the exception type and stack trace is linked to that request

#### Scenario: Log message recorded
- **WHEN** telemetry is enabled and the API writes a log message at level Information or above
- **THEN** the message appears in Application Insights

### Requirement: Telemetry excludes health checks and SQL statement text
The API SHALL NOT send records for requests to `/health`. Database dependency records SHALL NOT contain SQL statement
text or parameter values.

#### Scenario: Health request not recorded
- **WHEN** telemetry is enabled and a client calls `GET /health`
- **THEN** no request record for `/health` is sent

#### Scenario: SQL text not recorded
- **WHEN** telemetry is enabled and the API queries the database
- **THEN** the dependency record contains no SQL statement text and no parameter values

### Requirement: Telemetry is enabled only by configuration
Telemetry SHALL be enabled only when an Application Insights connection string is configured. Without one, the API
SHALL start and behave exactly as it does without telemetry and SHALL NOT try to contact any telemetry endpoint.

#### Scenario: No connection string
- **WHEN** the API starts without an Application Insights connection string, as in local development and the tests
- **THEN** it starts normally, serves requests and sends no telemetry

#### Scenario: Connection string configured
- **WHEN** the API starts with an Application Insights connection string
- **THEN** telemetry is enabled

#### Scenario: Telemetry service unreachable
- **WHEN** telemetry is enabled and the telemetry service cannot be reached or rejects the data
- **THEN** client requests are still answered normally

### Requirement: Telemetry ingestion requires the API's Entra identity
Application Insights SHALL reject telemetry that is authenticated only with the instrumentation key or connection
string. The deployed API SHALL authenticate with its managed identity, which SHALL be allowed only to send telemetry.
No telemetry secret SHALL be stored in the repository, the pipeline or the Container App settings.

#### Scenario: API sends with its identity
- **WHEN** the deployed API sends telemetry using its managed identity
- **THEN** Application Insights accepts it

#### Scenario: Key alone rejected
- **WHEN** a client sends telemetry with the connection string but no Entra token
- **THEN** Application Insights rejects it

#### Scenario: API identity cannot read telemetry
- **WHEN** the API's identity tries to query the stored telemetry
- **THEN** the request is refused

### Requirement: Stored telemetry stays within the free allowance
The telemetry store SHALL stop accepting data for the rest of the day once a daily ingestion cap, sized so that a
whole month stays within the free monthly allowance, is reached. Data SHALL be kept for 30 days.

#### Scenario: Daily cap reached
- **WHEN** the telemetry ingested in one day reaches the daily cap
- **THEN** further telemetry that day is dropped instead of being billed
- **AND** the API keeps answering requests normally

#### Scenario: Old data removed
- **WHEN** telemetry is older than 30 days
- **THEN** it is no longer stored
