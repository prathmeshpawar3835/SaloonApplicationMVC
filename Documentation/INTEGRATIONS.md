# Integrations: Razorpay, WhatsApp, SMS, email, dummy mode

Settings can be set by the platform admin on **Integrations** (stored encrypted in the database) or as configuration/environment variables.

| Setting | Meaning |
|---|---|
| `Razorpay:KeyId`, `Razorpay:KeySecret`, `Razorpay:WebhookSecret` | Razorpay account. Keys starting `rzp_test_` show a "Test mode" label. |
| `Razorpay:Mode` | `Dummy` = pretend gateway (not in Production). Empty = real. |
| `Messaging:Email:Host/Port/From/User/Password` | SMTP account (MailKit, StartTLS). |
| `Messaging:WhatsApp:PhoneNumberId/AccessToken/Template/Language` | Meta WhatsApp Cloud API; the message goes in the approved template's one text variable. |
| `Messaging:Sms:Url/ApiKey` | A JSON HTTP SMS gateway: `POST {to, message}` with a Bearer key. |
| `Messaging:Mode` | `Dummy` = nothing is delivered; the text is written to the application log and the message is marked sent with the note "Test mode". Not in Production. |

## Razorpay flow
1. The app creates an order on Razorpay (or a local `order_dummy_…` id in dummy mode) and shows `/pay/{orderId}`.
2. Real mode: Razorpay's own window takes the card; the browser returns a signature that the server checks (HMAC-SHA256) before anything is marked paid.
3. Webhook `POST /pay/webhook`: signature checked, each event id counted once.
4. Dummy mode: `/pay/{orderId}` shows **Pay successfully / Make the payment fail / Cancel** buttons, labelled TEST MODE. No money or network is involved.
5. Platform admin **Reconcile** compares what the gateway said with what the system recorded and can re-apply a payment that was missed.

## Messages
Messages are queued in the database with up to 3 attempts. A channel with no account is recorded as "not configured", never as sent.
Customers can opt out per channel. **What was not verified:** sending through a real SMTP server, WhatsApp account, SMS gateway or Razorpay account. Only the dummy path and the request building are tested.

## Going live
1. Turn off dummy mode (clear `Razorpay:Mode` and `Messaging:Mode`).
2. Enter live credentials on the Integrations screen.
3. Register the webhook URL `https://<your-host>/pay/webhook` in Razorpay with the same webhook secret.
4. Make one small real payment and send one real message to yourself.
