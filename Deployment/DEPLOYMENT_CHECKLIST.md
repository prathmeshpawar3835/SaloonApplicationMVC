# Deployment checklist

Before
- [ ] `dotnet test` passed on the commit being released (see `Documentation/TEST_REPORT.md`).
- [ ] Database backed up (`Database/` and `BACKUP-RESTORE-DR.md`), and the backup verified.
- [ ] Settings are environment variables; no password in a file in the repository.
- [ ] `ASPNETCORE_ENVIRONMENT` is `Production`; `Razorpay:Mode` and `Messaging:Mode` are **not** `Dummy`.
- [ ] The first deployment only: platform admin e-mail and password set, then removed after first sign-in.

Deploy
- [ ] Stop the site (or put up `app_offline.htm`), copy the new publish output, start the site.
- [ ] Migrations run on start. Watch the log for `Applying migration`.

After
- [ ] `/health` returns Healthy.
- [ ] Sign in as admin: Dashboard, System (last backup ran), Integrations (accounts present).
- [ ] Sign in as a test salon owner: Dashboard, Billing page, Appointments.
- [ ] Open `/jobs` as admin: the recurring jobs `send-messages`, `reminders`, `backup` exist.
- [ ] Send one real test message and make one small real payment in test keys before switching to live keys.
