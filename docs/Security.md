# Security

What the application does to protect people's data, and what it leaves to whoever deploys it. Authentication details are in [Authentication.md](Authentication.md); AI-specific controls are in [AI-Integration.md](AI-Integration.md).

## Access control
- **Every endpoint needs a sign-in** except register, login, refresh, logout, forgot / reset password and the health check. A test fails if any other route is public.
- **Trip data is member-only.** A non-member gets 404 (not 403) for any trip route, so a trip's existence is not revealed. Managers-only actions return 403 to ordinary members. Child objects (expenses, documents, members) are always looked up through their own trip, so an id from one trip cannot be used on another.
- **Roles are per trip**, not global. The server computes `canManage` / `canEdit`; the UI only renders what it is told.
- Nothing the client sends can set ids, status, ownership or roles.

## Sessions and tokens
- Access tokens (15 minutes) live in memory in the browser, never in local or session storage. The refresh token is an `HttpOnly`, `SameSite=Lax`, path-scoped cookie, stored hashed in the database, rotated on every use; reuse of an old one revokes the whole chain.
- Tokens are accepted only from the `Authorization` header (never a URL, so they cannot end up in logs). Signature, issuer, audience and expiry are all checked; `alg=none` is refused.
- Passwords are hashed; accounts lock after repeated failures; login errors do not reveal whether an email exists. Auth endpoints are rate limited per IP, AI and invitation endpoints per user.

## Input and output
- All input is validated (FluentValidation, domain rules). Queries are parameterised by EF Core: text such as `'; DROP TABLE` is stored as plain text.
- The API only returns JSON or attachments; the React app escapes everything it renders (a browser test checks that markup in a trip name does not run).
- Uploaded files: allow-listed extensions, contents checked against the extension, 10 MB cap enforced while reading (not from the declared length), random storage names, served only as attachments with `nosniff` and a sandboxing CSP.
- Error responses use a fixed envelope with no stack traces, SQL or connection details.

## Headers (API)
Every response carries `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, a `default-src 'none'` CSP, a restrictive `Permissions-Policy` and `Cross-Origin-Resource-Policy: same-site`. `/api` responses are `Cache-Control: no-store`. HSTS is sent in Production (on HTTPS responses). CORS allows only the origins in `Cors:AllowedOrigins`, with credentials.

## Secrets
API keys and the JWT signing key come from user-secrets or environment variables, are never logged, and are sent to Google in headers, never URLs. There is no third-party key in the browser.

## For the deployer (not done by the code)
- Serve everything over HTTPS (the refresh cookie is `Secure` only on HTTPS requests).
- Send a CSP and the other headers from the host that serves the **frontend** (for example `default-src 'self'; script-src 'self'; connect-src 'self' <api origin>; img-src 'self' data:; frame-ancestors 'none'`). The API's headers do not cover the static site.
- Set `Cors:AllowedOrigins`, `Frontend:BaseUrl` and a strong `Jwt:SigningKey` (32+ characters) for the real domain.
- Put uploads (`Storage:RootPath`) on a private, backed-up volume, or implement `IFileStorage` for object storage. Uploaded files are not virus-scanned.
- Behind a reverse proxy, configure forwarded headers so rate limits and lockouts see the real client IP.
- Keep dependencies patched (`dotnet list package --vulnerable`, `npm audit`).

## Known gaps
- No malware scanning of uploads; no per-user storage quota beyond 50 files per trip.
- No two-factor authentication; no email verification at sign-up.
- Concurrent edits are last-write-wins (no optimistic concurrency tokens).
- Audit logging is limited to the trip activity feed and request logs.
