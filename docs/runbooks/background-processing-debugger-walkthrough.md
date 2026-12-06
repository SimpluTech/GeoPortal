# Debug the isolated manifest queue

Use VS Code connected to WSL2 Ubuntu with the Remote WSL and Microsoft C# extensions (`ms-vscode-remote.remote-wsl`, `ms-dotnettools.csharp`). Run the commands from the repository root inside WSL. Prerequisites are the repository's .NET 10 SDK, an accessible Docker engine, Bash, Python 3, curl and OpenSSL.

```bash
bash scripts/m2.5-demo.sh setup
bash scripts/m2.5-demo.sh migrate
```

Setup generates credentials in the ignored, owner-only `.review/m2.5-demo/env`. It creates a labelled disposable container with the pinned PostGIS image, a unique synthetic database, dedicated storage, a dynamically assigned loopback PostgreSQL port other than 5435 and an available loopback API port. The API port probe releases its socket before launch. If another process binds it, clean up and set up again. Migration is explicit. Neither host migrates on startup. The script refuses to overwrite an existing demonstration directory.

Launch **M2.5 isolated API** from Run and Debug. Leave the Worker stopped initially. The terminal alternative is `bash scripts/m2.5-demo.sh api`. Set the registration breakpoints below, then run the seed in another terminal. It creates the customer and project, uploads an original fictional GeoJSON point, and registers a job requesting GPKG. Resume the API if curl is waiting at a breakpoint.

```bash
bash scripts/m2.5-demo.sh seed
bash scripts/m2.5-demo.sh job
bash scripts/m2.5-demo.sh inspect
```

Watch Pending before launching **M2.5 isolated manifest Worker** (terminal equivalent `bash scripts/m2.5-demo.sh worker`). The **M2.5 isolated API and Worker** compound is convenient for repeat sessions when observing the initial Pending state is optional. All debug configurations require the same owned environment. The Worker reads and hashes the upload and writes a private JSON manifest. No GIS conversion is performed.

## Breakpoints and expected state

| Source and method | Recommended breakpoint and variables | Expected persisted state and what to observe |
| --- | --- | --- |
| [ConversionJobsController.cs](../../GeoPortal.Api/Controllers/ConversionJobsController.cs) · `Create` | At `jobs.CreateAsync`, inspect `dto.UploadedFileId` and `dto.TargetFormat`. Step into the service through the Application interface. | Upload already exists and no job exists yet. HTTP concerns stay in the controller. |
| [ConversionJobService.cs](../../GeoPortal.Infrastructure/Services/ConversionJobService.cs) · `CreateAsync` | After `storage.Exists` and around `SaveChangesAsync`, inspect `file.FilePath`, `fileAvailable`, `job.Id` and `job.Status`. | After the save, Pending, attempt 0, no lease or output. The API returns 201 and a Location. |
| [QueueWorker.cs](../../GeoPortal.Worker/QueueWorker.cs) · `ExecuteAsync` | At the call to `TryClaimAsync`, then at the next statement. Inspect `claim`. | A poll either finds no eligible work or receives a confirmed owner. |
| [PostgresJobClaimer.cs](../../GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs) · `ClaimAsync`, `TryClaimAsync` | Break at `CommitAsync` after the returned row was read, then at `return confirmed ? claim : null`. Inspect `claim.AttemptCount`, `claim.LeaseToken`, `claim.LeaseExpiresAt` and `confirmed`. | The claim is invisible to independent reads before commit. After commit it is Processing, attempt 1, with a unique token and live expiry. The Worker proceeds after confirmation. |
| [LocalManagedJobStorage.cs](../../GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs) · `OpenAsync` and [LinuxRegularFile.cs](../../GeoPortal.Infrastructure/Storage/LinuxRegularFile.cs) · `Open` | Break after the ownership query, at managed-key validation, and after the regular stream opens. Inspect `file.FilePath`, `file.FileSizeBytes` and `stream.Length`. | Processing with the current lease. PostgreSQL evaluates expiry. The input key and opened inode must pass separate checks. |
| [DevelopmentManifestProcessor.cs](../../GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs) · `ProcessAsync` | Break at `hash.AppendData`, then `outputs.PlaceAsync`. Inspect `read`, `total`, `input.ExpectedBytes` and `manifest`. | Processing without a published pointer. The manifest hashes the bytes actually read. |
| [LocalManagedJobStorage.cs](../../GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs) · `PlaceAsync` | Break at `File.Move` and `return output`. Inspect `partial`, `final` and `output`. | A private file can exist while the database pointer is still null. Promotion does not overwrite an existing output. |
| [QueueWorker.cs](../../GeoPortal.Worker/QueueWorker.cs) · `ProcessAsync` and [PostgresJobLifecycle.cs](../../GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs) · `CompleteAsync`, `ApplyAsync` | At the completed-result switch and the commit and confirmation in `ApplyAsync`, inspect `output`, `owner`, `transition` in the Worker and `confirmed` in the lifecycle. | The matching, live attempt publishes the exact pointer in the same transaction as Completed. The lease is cleared and `FinishedAt` is set. |
| [ConversionJobsController.cs](../../GeoPortal.Api/Controllers/ConversionJobsController.cs) · `GetById` | Break after `jobs.GetByIdAsync`. Inspect the public DTO `job`. | Completed is visible through GET. The output path and error message are null in the response, and internal failure and lease data stay private. |

Call `job` or `inspect` from a separate terminal during the Worker pause after the claim is confirmed, then again after completion. The released API emits numeric statuses Pending 1, Processing 2, Completed 3 and Failed 4. The `inspect` command runs the following read-only inspection (through `psql` in the owned container) against synthetic rows only.

```sql
BEGIN READ ONLY;
SELECT c."Id" AS customer_id, p."Id" AS project_id FROM "Customers" c JOIN "Projects" p ON p."CustomerId"=c."Id";
SELECT "Id", "ProjectId", "FilePath", "FileSizeBytes" FROM "UploadedFiles";
SELECT "Id", "UploadedFileId", "Status", "AttemptCount", "NextAttemptAt", "LeaseToken", "LeaseExpiresAt",
       "FinishedAt", "FailureCode", "OutputFilePath" FROM "ConversionJobs" ORDER BY "CreatedAt";
COMMIT;
```

Copy the completed job's relative `OutputFilePath` from local inspection. Read it directly from the synthetic store and compare the byte count and SHA-256.

```bash
relative_output='<OutputFilePath from inspect>'
cat -- ".review/m2.5-demo/storage/$relative_output"
wc -c < scripts/fixtures/m2.5-point.geojson
sha256sum scripts/fixtures/m2.5-point.geojson
```

## Leases, second Worker and failures

A debugger pause can suspend the renewal task along with the processing thread. PostgreSQL time continues. The walkthrough sets a bounded 600-second lease and 15-second renewal interval. The short launch sets a 12-second lease, one-second renewals and a two-second database operation timeout. Normal configuration and all fencing guards remain in effect. Inspect through the second terminal and resume before expiry unless demonstrating recovery.

1. Seed two jobs with both Workers stopped. Start the normal Worker and break after it confirms its first claim. Start **M2.5 second Worker (short lease)** and break at the same point. Check the two different job IDs and live tokens in `inspect`. Resume both, then repeat with one job to observe that only one Worker gets a live claim.
2. Stop both Workers and seed a fresh job. Use the job's `UploadedFileId` and `inspect` to locate that fixture's exact `FilePath`. Move the file to a sibling name with `.held` appended. Start a Worker. Expect Failed and `missing_input` in SQL and a redacted Failed GET. Stop the Worker and put the file back. A fresh registration is needed to repeat.
3. Stop both Workers and seed another job. Rename the synthetic `.review/m2.5-demo/storage` to `.review/m2.5-demo/storage.held` while the hosts are idle. Start a Worker and use `inspect` to watch `storage_unavailable`, increasing attempts and Pending with `NextAttemptAt`. Restore the root before the next claim to see recovery, or leave it unavailable through attempt three to see Failed with a finish timestamp. Stop the Worker and restore the root before continuing.
4. For lease expiry, seed a fresh job with Workers stopped. Run the short configuration first and pause just after `PlaceAsync` returns. Inspect the old token and let its recorded expiry pass. Start the normal Worker, wait for recovery and its next claim (the retry delay applies), inspect the fresh token, then let it complete. Resume the stale process and inspect the Worker lease check and guarded outcome. It must not replace the winning pointer. If lease maintenance stops it before completion, the [lifecycle integration tests](../../tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs) also exercise a direct stale-token transition. A debugger's scheduling can affect which guard rejects the stale attempt.

Stop the API and both Workers in VS Code or with Ctrl+C in their terminals, restore any deliberately moved synthetic paths, then run `bash scripts/m2.5-demo.sh cleanup`. It checks the container label against its generated owner file and removes only that container and its demonstration directory. Do not point these commands at development or other projects.

See the [Worker runbook](worker-operations.md) and [storage runbook](storage-and-uploads.md) for durability, trusted-directory and manual orphan reconciliation limits.

## VS Code SDK compatibility

During the owner's 6 December 2026 session, C# Dev Kit requested SDK 10.0.400 or later. The repository pins 10.0.115. The owner disabled C# Dev Kit for this workspace, reloaded VS Code and enabled the standard Microsoft C# extension. Debugging then worked with the pinned SDK and existing launch configuration.

The [M2.5 record](../milestones/M2.5-end-to-end-verification-and-debugging.md) distinguishes the breakpoints actually visited from behaviour verified by inspecting the finished manifest and from scenarios covered by automation.
