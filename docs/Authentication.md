# Authentication

## Flow
| Step | Endpoint | Notes |
|---|---|---|
| Register | `POST /api/auth/register` | Validates, hashes password, creates `User` + `UserProfile`, signs in. 422 if email exists (case-insensitive). |
| Login | `POST /api/auth/login` | Same 401 message for unknown user and wrong password. 5 failures lock the account for 15 min (422). |
| Refresh | `POST /api/auth/refresh` | Reads the refresh cookie, rotates it, returns a new access token. |
| Logout | `POST /api/auth/logout` | Revokes the presented refresh token, clears the cookie. |
| Forgot | `POST /api/auth/forgot-password` | Always 200 with the same body, so account existence is not revealed. |
| Reset | `POST /api/auth/reset-password` | Single-use, 60 min token. Revokes **all** refresh tokens of the user. |
| Me | `GET/PUT /api/auth/me` | Authenticated. Always scoped to the caller's own id from the token. |
| Profile photo | `PUT/GET/DELETE /api/profile/photo` | Authenticated, own photo only (others get 404). JPG, PNG or WebP up to 2 MB; the type is decided from the file's bytes, not its name. `PUT` takes a multipart `file`. `UserDto.photoUpdatedAtUtc` is null when there is no photo. |

## Tokens
- **Access token**: JWT (HS256), 15 min, validated for issuer, audience, lifetime and signature. Returned in the response body; the SPA keeps it in memory only.
- **Refresh token**: 48 random bytes, 14 days. Sent only as an `HttpOnly; SameSite=Lax; Path=/api/auth` cookie (`Secure` on HTTPS) and never in a response body. Only its SHA-256 hash is stored.
- **Rotation + reuse detection**: each refresh revokes the presented token and links it to its successor. Presenting an already-rotated token is treated as theft and revokes every live refresh token for that user.
- **Passwords**: ASP.NET Core Identity PBKDF2 hasher (salted, versioned). Policy: 8-128 characters with an uppercase letter, a lowercase letter, a number and a special character (anything that is not a letter or digit). The sign-up and reset forms show these as a live checklist with a strength meter; the server enforces the same rules. Existing accounts are unaffected until they change their password.
- Auth endpoints are rate limited per IP (`RateLimiting:AuthPermitPerMinute`, default 10/min, 429 envelope).

## Frontend
`AuthProvider` restores the session on load via the refresh cookie. `apiClient` attaches the bearer token; on a 401 it refreshes once (single-flight, so parallel requests and React StrictMode never reuse a rotated cookie) and retries, or signs the user out. `ProtectedRoute` / `PublicOnlyRoute` guard navigation, which is a UX concern only: every API endpoint enforces authorization itself.

## Configuration
`Jwt:SigningKey` (>= 32 chars) is required and the app refuses to start without it. Never commit it:
```bash
dotnet user-secrets set "Jwt:SigningKey" "<random 48+ char string>" --project backend/src/TripMateAI.API
```
Cross-site deployments (frontend and API on different registrable domains) will need `SameSite=None; Secure` on the cookie; local development on `localhost` ports is same-site.

## Authorization model (later phases)
Roles are trip-scoped (`TripMembers.Role`), checked server-side per resource. There is no global TripManager role.

## Known limits
- Email: with `Email:Smtp:Host` configured, `SmtpEmailSender` sends real mail (see [Local-Setup](Local-Setup.md#email)). Without it, Development writes the "email" to the debug log (including the reset and invitation links) and other environments drop it. A delivery failure is logged, never returned to the caller, so reset requests still do not reveal whether an address exists.
- Logging never records passwords or tokens; log lines carry only user ids.

Invitations: only the SHA-256 hash of an invitation token is stored. Accepting needs a signed-in account whose email matches the invited address, so a forwarded link is useless to anyone else. The rate limiter now runs after authentication so per-user policies (`ai`, `invite`) really partition by user instead of falling back to the client IP.
