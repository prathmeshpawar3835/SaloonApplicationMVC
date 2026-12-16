# Security checklist

Status: **Done** = in the code and exercised by a test; **Code** = in the code, not separately tested; **Open** = not done.

| Area | Control | Status |
|---|---|---|
| Authentication | Identity password hashing, lock-out after repeated failures, rate limit on sign-in | Done (security test) |
| Authentication | Email verification, forgot/reset password, sign out of other devices, sign-in history | Done |
| Authentication | Two-factor authentication, password-expiry rules | **Open** |
| Authorisation | Roles and `perm:` policies on every area; staff blocked from owner pages | Done |
| Tenancy | Query filters on every tenant table; save guard blocks cross-tenant writes; ids from other salons return not found | Done |
| Input | Data annotations and FluentValidation on key inputs; server-side limits | Code |
| CSRF | Antiforgery on all POST (global filter); webhooks use HMAC instead | Done |
| XSS | Razor encoding; CSP `script-src 'self'` with no inline script | Done (markup test) |
| Uploads | Type by magic bytes, size limit, stored outside web root, access-checked download, image re-encoding when shrunk | Done |
| Payments | Gateway signature verified; each event applied once; amounts taken from the server's order, never from the browser | Done |
| Secrets | Integration secrets encrypted with data protection; dev passwords in user secrets; none in the repository | Code |
| Transport | HTTPS redirect, HSTS, secure cookies in Production | Code; proxy case **Open** |
| Headers | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, CSP | Done |
| Audit | Sensitive actions and support access recorded; sign-in history | Done |
| Data | Daily verified backup; soft delete keeps history | Done (backup test) |
| Dependencies | Hangfire is LGPL-licensed; no known-vulnerability scan was run | **Open** |
| Dummy modes | Dummy gateway and dummy messages refuse to run in Production | Done (test) |
| Logging | Serilog with correlation id; passwords and tokens are not logged. **In dummy mode OTP codes are logged on purpose; never use dummy mode with real users.** | Code |

Not done: an external penetration test, a dependency vulnerability scan (`dotnet list package --vulnerable`), rate limits beyond sign-in, malware scanning of uploads.
