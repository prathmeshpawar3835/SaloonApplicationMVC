# Deploying on Windows Server with IIS

Verified only by reading and by running the app locally; this guide has not been followed on a real server.

1. Install the **.NET 9 Hosting Bundle** and IIS (with the *Web Server* role). Restart IIS (`iisreset`).
2. Install SQL Server (2019 or later). Create an empty database `SalonMitra` and a login for the app with the `db_owner` role on it
   (the app applies its own migrations on start, so it needs to create tables).
3. Publish: `dotnet publish src/SalonMitra.Web -c Release -o C:\inetpub\salonmitra`.
4. Create folders outside the site for data: `D:\SalonMitraData\uploads` and `D:\SalonMitraData\backups`. Give the app-pool identity
   *Modify* on `uploads`. Give the **SQL Server service account** write access to `backups` (SQL Server writes the backup file, not the app).
5. In IIS create a site pointing at the publish folder, application pool *No Managed Code*, identity as above.
6. Set settings as **environment variables** on the pool (see `Deployment/appsettings.Production.example.json` for the names; use `__` for `:`):
   `ConnectionStrings__Default`, `App__PublicUrl`, `Storage__Path`, `Backup__Path`, `DataProtection__Path` (a backed-up folder the pool can write), and, for the first start only,
   `Bootstrap__SuperAdminEmail` and `Bootstrap__SuperAdminPassword`. Remove the bootstrap password afterwards.
7. Bind HTTPS (see `HTTPS.md`). Browse to `/health`; it must return `Healthy`.
8. Sign in as the platform admin and open **Integrations** to set Razorpay and messaging accounts (kept encrypted in the database).

Do **not** set `ASPNETCORE_ENVIRONMENT=Development` in production: it enables demo data and dummy gateways.
