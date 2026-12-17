# Backup, restore and disaster recovery

## What is backed up
* **Database**: a daily full SQL Server backup (job `backup`, hour from `Backup:Hour`, default 2), written to `Backup:Path` with `CHECKSUM`, then checked with
  `RESTORE VERIFYONLY`. Results are on the platform admin **System** page. A failed backup raises a platform alert.
* **Uploads**: files under `Storage:Path` are **not** in the database backup. Copy that folder with your normal file backup.
* **Encryption keys**: back up `DataProtection:Path` separately and restrict access to the same trusted operators who manage the application secrets.

## Keep copies elsewhere
Copy the database backup, uploads and encryption key ring to private off-host storage daily. Apply a retention policy to the off-host copies and monitor the age of the last successful copy. The app creates and verifies the SQL backup. Off-host copies and retention are managed by the hosting environment.

## Restore rehearsal

Use an isolated SQL instance with enough space for the restored database. Copy the backup to a folder readable by the SQL Server service account. Use a fresh database name and physical file paths that are absent on the target server. Inspect the logical files first.

```sql
RESTORE VERIFYONLY FROM DISK = N'D:\SalonMitraData\backups\<file>.bak' WITH CHECKSUM;
RESTORE FILELISTONLY FROM DISK = N'D:\SalonMitraData\backups\<file>.bak';
```

Substitute logical names from `FILELISTONLY` and include a `MOVE` entry for each file in the backup.

```sql
RESTORE DATABASE SalonMitra_Rehearsal
FROM DISK = N'D:\SalonMitraData\backups\<file>.bak'
WITH CHECKSUM, RECOVERY,
MOVE N'<logical data name>' TO N'D:\SalonMitraRehearsal\SalonMitra_Rehearsal.mdf',
MOVE N'<logical log name>' TO N'D:\SalonMitraRehearsal\SalonMitra_Rehearsal.ldf';

DBCC CHECKDB (N'SalonMitra_Rehearsal') WITH NO_INFOMSGS;
```

Restore uploads and the key ring to isolated, access-controlled paths. Start the matching app version against the restored copy with external notifications and background sends disabled. Production and staging startup require a pre-migrated database. Check `/health/ready`, sign in and reconcile aggregate invoice, stock and booking counts with the source snapshot. Test decryption and private media access in the rehearsal environment. Record the UTC backup timestamp, restore duration, verification results and any data created after the backup that would need reconciliation during recovery.

## Disaster recovery (the machine is gone)
Prepare a new host using [the IIS runbook](IIS-and-Windows-Server.md). Restore the latest verified copies, configure the app and validate the private deployment before routing traffic. Reconcile transactions since the recovery point before enabling new writes. Confirm the deployment's recovery point objective and recovery time objective against a timed restore. Daily backups provide a nominal 24-hour recovery point only while the SQL backup and off-host copy both succeed. A tighter objective requires a hosting service with verified point-in-time recovery or a more frequent backup schedule.
Settings saved in the Integrations screen live in the database, encrypted with the data-protection keys. **Set `DataProtection:Path` to a folder that is backed up** (and, in Docker, on a volume); without it the keys sit in the server profile, and a rebuilt machine cannot read the saved secrets or old sign-in cookies. If keys are lost, sign-ins reset and secrets must be typed again.

## Verification status

The local SQL test exercises app backup creation and `RESTORE VERIFYONLY`. The release rehearsal restored a separate disposable SQL Server Express database from a checksum backup in 1,297 ms, ran `DBCC CHECKDB` and matched all five migration records. This timing covers the SQL restore statement for a fresh schema. A timed restore with sanitized staging data, file and key recovery, and transaction reconciliation remains open.
