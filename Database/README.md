# Database folder
* `schema.sql` : full idempotent schema (tables, indexes, constraints, migration history). Generated from the migration.
* `apply-schema.ps1` : creates the database if missing and runs `schema.sql`.
* `ER-diagram.md` : entity relationship diagram (Mermaid).

Regenerate the script after adding a migration:
`dotnet ef migrations script --idempotent -p src/SalonMitra.Infrastructure -s src/SalonMitra.Web -o Database/schema.sql`

The app applies migrations at startup in Development. Apply a reviewed script before starting the app in staging or production. With the ODBC `sqlcmd`, use `-I` to enable `QUOTED_IDENTIFIER` for filtered indexes and `-b` to fail on a SQL error. `apply-schema.ps1` enables both options.
