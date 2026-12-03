# Recovery and backup

The accepted baseline records a verified Git backup, a Windows LocalDB backup with checksum verification and an uploaded file backup. Treat the Windows installation and its backups as protected. Do not open backup directories during foundation work. A legacy recovery or import requires owner approval and an isolated destination.

## Repository recovery

Record the branch, commit and working-tree status. Preserve user edits and archive an explicit set of non-sensitive review files when authorised. Recover source using the known baseline and review records. Obtain permission for destructive resets, deletion or any restore involving Windows files.

## PostgreSQL and storage recovery pending migration

M0.2 and M0.3 will define the database and storage topology. Before documenting executable backup and restore procedures, verify the database version and volume ownership, dump and restore roles, destination isolation, and how stored file bytes correspond to uploaded-file rows. Verify restores in an isolated GeoPortal environment with synthetic data and reconcile missing and orphaned files. Restrict development resets to GeoPortal-owned resources and obtain approval before deleting data.
