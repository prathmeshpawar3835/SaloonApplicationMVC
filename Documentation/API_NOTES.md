# API notes

There is no separate public JSON API. The application is server-rendered MVC; JSON is used only by the POS screen's own scripts. The endpoints below are the ones other systems or the browser call directly.

| Endpoint | Method | Notes |
|---|---|---|
| `/health` | GET | Health check, anonymous. |
| `/pay/{orderId}` | GET | Payment window for a gateway order. Knowing the long random order id is what allows opening it. |
| `/pay/verify` | POST | Browser result with Razorpay signature; antiforgery token required. |
| `/pay/webhook` | POST | Razorpay webhook. HMAC-SHA256 of the raw body with `Razorpay:WebhookSecret`; no antiforgery; each event id is applied once. 401 on a bad signature. |
| `/pay/dummy` | POST | Dummy gateway result. 404 unless dummy mode is on and the environment is not Production. |
| `/files/{id}` | GET | Streams a stored file after an access check (public kinds such as logo and gallery are open; others need a user of the same salon, with owner-only rules for staff documents and expenses, and platform admins may open ticket files). |
| `/hubs/live` | WebSocket | SignalR hub for the notification bell and queue; sign-in required. |
| `/jobs` | GET | Hangfire dashboard, platform admin only. |
| `/book/{salon}/...` | GET/POST | Public booking portal for a salon. |

All other POST requests need the antiforgery token (the forms add it) and a signed-in user with the right role or permission.
Errors that a person can fix are returned as a friendly message (`BusinessException`); anything else shows a generic error page and is logged with a correlation id (`X-Correlation-ID`).
