# Shared storage and uploads

Set `Storage__UploadRootPath` to the same absolute, GeoPortal-owned path in the API and Worker environments. From the repository root in WSL:

```bash
export Storage__UploadRootPath="$PWD/storage"
```

Set the absolute path before changing directories. Restrict the root and its ancestors to trusted local operators and the hosting identity. For a new root, create it under a private parent or choose appropriate local permissions before running the API. Both hosts validate that the setting is absolute and below the filesystem root. The storage adapter checks each directory component for symbolic links and refuses links when checking for existing files. The Worker registers the same adapter and continues to emit a heartbeat.

## Upload contract

Send `ProjectId` and `File` as multipart form data to `POST /api/uploaded-files/upload`. The default maximum is 100 MiB. Set `Uploads__MaxFileBytes` for a local override. Kestrel and the multipart parser permit an additional 64 KiB for framing and form fields. The adapter checks the actual bytes copied, including zero bytes and mismatch with the parsed file length. ASP.NET Core may spool larger form files to its temporary directory, so allow space for both request buffering and final storage.

The default allowlist is `.geojson` for vector exchange and synthetic tests, `.gpkg` for spatial packages, and `.dxf` for CAD exchange. Override the list with indexed settings such as `Uploads__AllowedExtensions__0`. Extension matching is case-insensitive. A permitted suffix is only an intake rule. The API does not verify format or safety from filename or MIME type, extract archives, or run uploaded content.

Use a simple original filename of at most 255 characters, without separators, colon or control characters. The API stores it as metadata. The managed key has the form `v1/{project-id:N}/{server-generated-guid:N}.{extension}` and uses forward slashes independent of host working directory. Responses expose that relative key rather than a physical path. Legacy rows remain readable, with null storage key and stored filename; the service does not look up old paths or move legacy bytes.

## Failures and recovery

The adapter writes into an exclusive temporary file in the destination directory, verifies the byte count, then moves without overwriting an existing file. Cancellation or write failure before placement triggers temporary-file cleanup. After placement, metadata is inserted in an explicit transaction. A failure before any commit attempt triggers deletion of the final file, regardless of request cancellation. Once a commit is attempted, an unconfirmed result retains the file and logs the project and file IDs for reconciliation.

Filesystem placement and the database transaction are separate. A process or host crash can leave a partial or unreferenced file. Review failed cleanup and unconfirmed commit logs, then compare the key with the database and the filesystem under operator supervision before deleting anything. Existing file checks validate key shape, ownership by project, file type and byte count. They do not detect same-length tampering. The path checks assume no local adversary can concurrently replace storage directories or create special files. Automated reconciliation and stricter deployment isolation are future work.

## Manual check

Start the database and loopback API with the [database runbook](database-migration.md). With a synthetic project and file, run:

```bash
curl --fail-with-body -sS \
  -F "ProjectId=$project_id" -F "File=@$synthetic_file" \
  http://127.0.0.1:5090/api/uploaded-files/upload
```

Compare the returned byte count and SHA-256 of the source and the stored file under the configured root. Use a small temporary `Uploads__MaxFileBytes` to check HTTP 413. Keep the configured storage and any test fixtures out of Git and review archives.


## Managed Worker input and private results

The opt-in development Worker uses the upload metadata joined to its live claim and opens the validated managed path once. Root or directory problems, permission denial and ambiguous I/O are retryable. A missing leaf is treated as permanent only with an available parent chain under the trusted-local-filesystem assumption. This does not detect every mount outage or defend against hostile local path replacement. Legacy paths, invalid keys and size violations are permanent.

The processor hashes bounded input bytes and writes one private JSON manifest under `results/v1/{job-id:N}/{lease-token:N}/result.json`. It writes an exclusive stage beside the destination, flushes and closes, then promotes without overwrite. PostgreSQL status and pointer commit together. The API does not serve these files. Filesystem visibility at promotion does not establish power-loss durability. Use the [manual reconciliation procedure](worker-operations.md#manual-orphan-reconciliation) for retained outputs.

On WSL Linux, managed input processing pins the final entry and checks the inode type before opening it for I/O. This rejects named pipes, sockets, devices, directories and links under the trusted-parent-directory assumption. It relies on Linux `statx` and `/proc/self/fd`. See the [isolated inspection walkthrough](background-processing-debugger-walkthrough.md).
