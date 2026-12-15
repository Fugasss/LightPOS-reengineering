# Migrating a legacy database and rolling back

The legacy application keeps its data in `POS.db` in its working directory (NHibernate schema).
The new data layer keeps it in `LightPOS.db`, by default in `%LOCALAPPDATA%\LightPOS\`
(`Database:Path` overrides it). `lightpos-migrate` moves the data from the first to the second.

## What the import guarantees

- The legacy file is opened read-only and its SHA-256 is compared before and after the import.
  It is never modified.
- Before anything else, the legacy file is copied to `backups\` next to the new database, and the
  copy is checked against the same hash.
- The data goes into `LightPOS.db.importing` inside one transaction. Record counts and the sums of
  product prices and sale totals are compared with the legacy file. Only when they match is the
  file renamed to `LightPOS.db`. A failure at any step deletes the temporary file.
- Running the import again with the same legacy file changes nothing. A `LightPOS.db` that did not
  come from this legacy file is never overwritten.
- What is not carried over is reported: customers (the new application has none), and the lines
  and dates of legacy sales, which the legacy schema did not keep (D1 to D3); legacy sales keep
  their totals in `LegacySales`.

## Migrating

1. Close the legacy application.
2. Run, with the path of the legacy file:

   ```powershell
   lightpos-migrate import --legacy C:\path\to\POS.db
   ```

   Add `--target <file>` for another location and `--time-zone <id>` if the legacy computer ran in
   another time zone than this one (legacy times were stored as local times).
3. Keep the printed report. It holds the source hash, the backup path, both sets of counts and the
   warnings.

## Rolling back

Use this if the new version cannot be used and the legacy one must come back.

1. Close the application.
2. Set the new database aside, do not delete it: rename `LightPOS.db` to `LightPOS.db.rolled-back`
   so that it can be examined later.
3. Install or start the previous version of the application in its old working directory. It uses
   `POS.db` there, which the import did not change.
4. If `POS.db` is missing or damaged, copy the newest file from `backups\` to `POS.db` and check its
   SHA-256 against `SourceSha256` of the import report:

   ```powershell
   (Get-FileHash POS.db -Algorithm SHA256).Hash.ToLowerInvariant()
   ```

5. Sales made in the new version after the migration are only in the set-aside `LightPOS.db`; they
   must be re-entered or exported by hand. The rollback does not merge them back.

To migrate again later, move the set-aside file out of the way and run the import once more; it
starts from the legacy file again.

## Drill

`scripts/rollback-drill.ps1` rehearses all of this on a copy of `tests/fixtures/legacy/POS.db`: a
failure injected in the middle of the import, the legacy application on the untouched file, the
real import, a second run, and the rollback with the legacy application on the restored backup. Its
log is `docs/evidence/phase4/rollback-drill.log`.
