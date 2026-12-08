# Spec Delta

## ADDED Requirements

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
