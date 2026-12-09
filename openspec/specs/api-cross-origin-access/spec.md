# api-cross-origin-access Specification

## Purpose

Lets the frontend, served from its own origin, call the API from the browser, while browsers block every other
origin from reading API responses.

## Requirements

### Requirement: Only configured origins may call the API from a browser
The API SHALL allow cross-origin browser requests only from the origins listed in its configuration, compared
exactly by scheme, host and port. No wildcard origin SHALL be allowed. With no origin configured, no cross-origin
request SHALL be allowed.

#### Scenario: Allowed origin
- **WHEN** the configured origins include `https://app.example.net` and a request carries `Origin: https://app.example.net`
- **THEN** the response includes `Access-Control-Allow-Origin: https://app.example.net`

#### Scenario: Other origin
- **WHEN** a request carries `Origin: https://evil.example.org`, which is not configured
- **THEN** the response includes no `Access-Control-Allow-Origin` header

#### Scenario: Similar but different origin
- **WHEN** the configured origin is `https://app.example.net` and a request carries `Origin: http://app.example.net` or `https://app.example.net:8443`
- **THEN** the response includes no `Access-Control-Allow-Origin` header

#### Scenario: No origins configured
- **WHEN** no origin is configured and a request carries any `Origin` header
- **THEN** the response includes no `Access-Control-Allow-Origin` header

### Requirement: Preflight requests are answered for the API's methods and headers
For an allowed origin, the API SHALL answer preflight (`OPTIONS`) requests to any route with the methods the API uses
(`GET`, `POST`, `PUT`, `DELETE`) and the request headers `Authorization` and `Content-Type`, without requiring an access
token and without counting against the auth rate limit. It SHALL NOT allow credentials (cookies).

#### Scenario: Preflight for a protected endpoint
- **WHEN** the allowed origin sends `OPTIONS /api/tasks` with `Access-Control-Request-Method: POST` and `Access-Control-Request-Headers: authorization, content-type` and no token
- **THEN** the response status is 2xx
- **AND** it allows the `POST` method and the `Authorization` and `Content-Type` headers

#### Scenario: Preflight from an unknown origin
- **WHEN** an origin that is not configured sends a preflight request
- **THEN** the response does not allow the origin

#### Scenario: Credentials not allowed
- **WHEN** the allowed origin sends a preflight request
- **THEN** the response does not include `Access-Control-Allow-Credentials: true`

#### Scenario: Preflight does not use up the auth rate limit
- **WHEN** the allowed origin sends more preflight requests to `/api/auth/login` within the window than the auth rate limit allows
- **THEN** none of them is rejected with 429

### Requirement: Error responses carry CORS headers
Responses to an allowed origin SHALL include the CORS headers on errors too, including ProblemDetails responses with
status 400, 401, 404, 429 and 500, so the frontend can read the error body.

#### Scenario: Unauthorized response readable by the frontend
- **WHEN** the allowed origin calls `GET /api/tasks` without a token
- **THEN** the response status is 401 with a ProblemDetails body
- **AND** the response includes `Access-Control-Allow-Origin` for that origin

#### Scenario: Rate-limited response readable by the frontend
- **WHEN** the allowed origin exceeds the auth rate limit
- **THEN** the 429 response includes `Access-Control-Allow-Origin` for that origin
- **AND** it exposes the `Retry-After` header to the browser
