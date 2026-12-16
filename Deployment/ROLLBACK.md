# Rollback

The application is replaceable; the database is the state.

1. Stop the site.
2. Put back the previous publish folder (keep the last two builds).
3. If the new release **applied a migration** the old code does not understand, restore the database backup taken before the release
   (`BACKUP-RESTORE-DR.md`). Anything entered after the backup is lost, so decide quickly and note the time.
4. Start the site and check `/health`.

Migrations are forward-only. To undo one on a non-production copy: `dotnet ef database update <PreviousMigration>`; do not do that on production data without a backup.
