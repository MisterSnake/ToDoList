# user-authentication Specification

## Purpose

Lets registered users prove who they are and receive a short-lived access token, protects API endpoints with that token, and keeps credentials safe in transit and against guessing.

## Requirements

### Requirement: Login endpoint issues an access token
The API SHALL expose `POST /api/auth/login`, which needs no authentication and accepts `email` and `password`. On valid credentials it SHALL respond 200 with `accessToken`, `expiresAt` and `user` containing `id` and `displayName`. The email is trimmed and lowercased before lookup.

#### Scenario: Successful login
- **WHEN** a client logs in with the email and password of an existing account
- **THEN** the response status is 200
- **AND** the body contains a non-empty `accessToken`, an `expiresAt` timestamp and `user` with the account's `id` and `displayName`

#### Scenario: Email matched case-insensitively
- **WHEN** an account exists for `ana@example.com` and a client logs in with ` ANA@example.com ` and the right password
- **THEN** the response status is 200

### Requirement: Access tokens are signed and short-lived
The access token SHALL be a signed bearer token that identifies the user and expires 60 minutes after it is issued. `expiresAt` SHALL match the token's expiry. The signing key SHALL come from configuration. Only a Development-only key may be committed; keys for any other environment SHALL be supplied outside the repository.

#### Scenario: Token expiry
- **WHEN** a token is issued
- **THEN** it expires 60 minutes after issue and `expiresAt` equals that expiry

#### Scenario: Signing key required
- **WHEN** the API starts outside the Development environment without a signing key configured, or with one too short for the signing algorithm
- **THEN** startup fails with a clear configuration error

### Requirement: Login failures do not reveal account existence
An unknown email and a wrong password SHALL produce the same 401 ProblemDetails response with the same generic title. The server SHALL perform equivalent password-verification work in both cases, so response time does not reveal which one happened.

#### Scenario: Wrong password
- **WHEN** a client logs in with an existing email and a wrong password
- **THEN** the response status is 401
- **AND** the body is a ProblemDetails document with a generic title such as "Invalid email or password"

#### Scenario: Unknown email
- **WHEN** a client logs in with an email that is not registered
- **THEN** the response status is 401
- **AND** the body is identical to the wrong-password response apart from `traceId`

### Requirement: Login input is validated
The email and password SHALL be required. Requests whose email is longer than 254 characters or whose password is longer than 128 characters SHALL be rejected without verifying any password. Validation errors SHALL NOT indicate whether an account exists.

#### Scenario: Missing fields
- **WHEN** a client logs in with an empty email and an empty password
- **THEN** the response status is 400
- **AND** the ProblemDetails `errors` member contains entries for `email` and `password`

#### Scenario: Oversized password
- **WHEN** a client logs in with a password longer than 128 characters
- **THEN** the response status is 400
- **AND** no password verification is performed

### Requirement: Current user endpoint
The API SHALL expose `GET /api/auth/me`, which requires a valid access token and returns the authenticated user's `id` and `displayName`.

#### Scenario: Authenticated request
- **WHEN** a client sends `GET /api/auth/me` with a valid access token
- **THEN** the response status is 200
- **AND** the body contains the `id` and `displayName` of the token's user

#### Scenario: Missing or invalid token
- **WHEN** a client sends `GET /api/auth/me` without a token, with an expired token or with a token whose signature is invalid
- **THEN** the response status is 401
- **AND** the body is a ProblemDetails document

### Requirement: Endpoints require authentication by default
Every API endpoint SHALL require a valid access token unless it is explicitly anonymous. The anonymous endpoints are `GET /health`, `POST /api/auth/register` and `POST /api/auth/login`.

#### Scenario: Protected endpoint without token
- **WHEN** a client calls a non-anonymous endpoint without a valid access token
- **THEN** the response status is 401
- **AND** the body is a ProblemDetails document

#### Scenario: Health stays anonymous
- **WHEN** a client sends `GET /health` without a token
- **THEN** the request is not rejected with 401 or 403

### Requirement: Auth endpoints are rate limited
Requests to the `/api/auth` endpoints SHALL be rate limited per client IP address. Requests over the limit SHALL be rejected with 429 and a ProblemDetails body before any password is hashed or verified.

#### Scenario: Limit exceeded
- **WHEN** one client sends more auth requests within the window than the configured limit allows
- **THEN** the extra requests get status 429
- **AND** the body is a ProblemDetails document
- **AND** the response includes a `Retry-After` header

#### Scenario: Other clients unaffected
- **WHEN** one client has exceeded the limit
- **THEN** a request from a different IP address is processed normally

### Requirement: Credentials travel only over HTTPS
The API SHALL redirect HTTP requests to HTTPS and SHALL send HSTS headers outside the Development environment. When it runs behind a TLS-terminating reverse proxy, it SHALL honor the forwarded scheme and client IP from trusted proxies.

#### Scenario: HTTP request redirected
- **WHEN** a client sends a request over HTTP
- **THEN** the API responds with a redirect to the HTTPS URL

#### Scenario: HSTS outside Development
- **WHEN** the API runs outside the Development environment and answers an HTTPS request
- **THEN** the response includes a `Strict-Transport-Security` header

### Requirement: Client IP behind the hosting platform's proxy
Trusted proxies SHALL be the configured addresses and networks, or loopback when none are configured. When configured
to trust the hosting platform's proxy, the API SHALL accept forwarded headers from any peer but SHALL use only the
last client IP in `X-Forwarded-For`, which the platform's proxy appended, so rate limiting stays per client. This
setting SHALL be off by default.

#### Scenario: Forwarded headers from an untrusted peer
- **WHEN** platform proxy trust is off, no proxy is configured, and a request from a non-loopback peer carries `X-Forwarded-For: 198.51.100.7`
- **THEN** the API uses the peer's own address as the client IP

#### Scenario: Behind the hosting platform's proxy
- **WHEN** platform proxy trust is on and a request arrives with `X-Forwarded-For: 203.0.113.5` and `X-Forwarded-Proto: https`
- **THEN** the API uses `203.0.113.5` as the client IP and treats the request as HTTPS

#### Scenario: Client-supplied forwarded entries ignored
- **WHEN** platform proxy trust is on and a request arrives with `X-Forwarded-For: 198.51.100.7, 203.0.113.5`, where the first entry was sent by the client
- **THEN** the API uses `203.0.113.5` as the client IP

#### Scenario: Rate limit per real client behind the proxy
- **WHEN** platform proxy trust is on and requests from the same proxy address carry different last `X-Forwarded-For` entries, and one of those clients exceeds the auth rate limit
- **THEN** requests whose last entry is a different client IP are processed normally
