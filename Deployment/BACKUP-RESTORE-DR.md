# Backup, restore and disaster recovery

## What is backed up
* **Database**: a daily full SQL Server backup (job `backup`, hour from `Backup:Hour`, default 2), written to `Backup:Path` with `CHECKSUM`, then checked with
  `RESTORE VERIFYONLY`. Results are on the platform admin **System** page. A failed backup raises a platform alert.
* **Uploads**: files under `Storage:Path` are **not** in the database backup. Copy that folder with your normal file backup.

## Keep copies elsewhere
The backup file sits on the same machine. Copy `Backup:Path` to another machine or cloud storage every day; the app does not do that. Old backup files are not deleted by the app.

## Restore
```sql
RESTORE DATABASE SalonMitra FROM DISK = N'D:\SalonMitraData\backups\<file>.bak' WITH REPLACE, RECOVERY;
```
1. Stop the site. 2. Restore the database. 3. Restore `uploads`. 4. Start the site (it applies any newer migrations). 5. Check `/health` and sign in.

## Disaster recovery (the machine is gone)
New server → install per `IIS-and-Windows-Server.md` → restore the latest database copy and uploads → set the same settings → point the DNS name at it.
Settings saved in the Integrations screen live in the database, encrypted with the data-protection keys. **Set `DataProtection:Path` to a folder that is backed up** (and, in Docker, on a volume); without it the keys sit in the server profile, and a rebuilt machine cannot read the saved secrets or old sign-in cookies. If keys are lost, sign-ins reset and secrets must be typed again.

## Not yet tested
A restore into a clean server has not been rehearsed. Do one before relying on this.
