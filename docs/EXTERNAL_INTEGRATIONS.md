# Integration configuration and acceptance

## Payments

Set Razorpay__KeyId, Razorpay__KeySecret and Razorpay__WebhookSecret through the environment secret store. Use separate secrets, databases and access controls per deployment. Configure the provider's test account first. Keep Razorpay__Mode unset for actual provider calls. The pre-existing Dummy option is restricted to non-production and supplies no provider evidence.

Subscribe the HTTPS endpoint `/pay/webhook` to payment.captured, order.paid and payment.failed. Ensure the proxy passes the original body, signature and event identifier unchanged. The checkout callback verifies its signature with the stored order id and [fetches the payment](https://razorpay.com/docs/api/payments/fetch-with-id/). The [signed payment event](https://razorpay.com/docs/webhooks/payments/) is checked independently using [webhook validation guidance](https://razorpay.com/docs/webhooks/validate-test/). Both paths require matching captured INR amounts before settlement.

In provider test mode exercise positive, failed, authorized-only, delayed, repeated and out-of-order events. Simulate a provider outage, retry delivery and compare provider reports with PaymentOrders, PaymentLogs and the target invoice or appointment. Rehearse full and partial refunds, duplicate refund requests, failed settlements and reconciliation before any live use. No external results have been collected. Shop orders still use branch pickup payment. Do not enable marketplace funds collection until the merchant settlement arrangement and reconciliation are verified.

## Messaging

Configure Messaging__Email__Host, Messaging__Email__From and the SMTP settings required by Integrations/Messaging.cs. SMS uses Messaging__Sms__Url and Messaging__Sms__ApiKey. WhatsApp uses Messaging__WhatsApp__PhoneNumberId, Messaging__WhatsApp__AccessToken and Messaging__WhatsApp__Template. Use provider-approved templates, isolated test recipients and sandbox accounts. Verify opt-out, delivery failures, retry and language before enabling campaigns. Never include OTPs, raw requests, credentials or recipient lists in operational logs.

The OTP test inbox and payment HTTP handler run only in tests. External SMS, WhatsApp, email, push, merchant settlement and AI are unverified. Do not set test providers on production hosts.
