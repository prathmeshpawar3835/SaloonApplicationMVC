# Troubleshooting

| Symptom | Likely cause and fix |
|---|---|
| App will not start, "Cannot open database" | Connection string wrong or SQL Server not running. The login needs permission to create tables. |
| Start fails on Hangfire | Hangfire creates tables on first use; the database must exist and be reachable. |
| Every POST says the token is invalid | Cookies blocked, a proxy rewriting the host, or an old page left open. Reload the page. |
| Redirect loop behind a reverse proxy | The app does not read `X-Forwarded-Proto` yet (see `Deployment/HTTPS.md`). |
| Saved integration secrets suddenly empty, everyone signed out | Data-protection keys changed. Set `DataProtection:Path` to a stable, backed-up folder. |
| Customer says the sign-in code never arrived | Messaging is not configured (messages show "Not configured") or in Dummy mode (the code is only in the log). |
| "Someone else changed this record" | Two people saved the same row. Reload and redo the change. |
| "Your plan allows N MB of files" | Storage limit of the plan reached; delete files or change plan. |
| Backup shows failed | The **SQL Server service account** must be able to write to `Backup:Path`. See System page and the platform alerts. |
| Browser tests fail to start | Microsoft Edge missing; set `SALONMITRA_UI_CHANNEL` to `chrome`, or install browsers with the Playwright script in the test output folder. |
| Integration tests cannot connect | Set `SALONMITRA_TEST_SERVER` to a reachable SQL Server. |
