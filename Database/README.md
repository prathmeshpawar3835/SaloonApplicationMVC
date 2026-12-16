# Database folder
* `schema.sql` : full idempotent schema (tables, indexes, constraints, migration history). Generated from the migration.
* `apply-schema.ps1` : creates the database if missing and runs `schema.sql`.
* `ER-diagram.md` : entity relationship diagram (Mermaid).

Regenerate the script after adding a migration:
`dotnet ef migrations script --idempotent -p src/SalonMitra.Infrastructure -s src/SalonMitra.Web -o Database/schema.sql`

The app also applies migrations itself on start, so this script is only for servers or early setup without the EF tools.
