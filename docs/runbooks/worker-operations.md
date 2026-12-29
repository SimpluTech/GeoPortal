# Worker lease operations

The Worker emits its heartbeat by default. The v0.4 candidate can opt in to a development-only JSON manifest against an isolated synthetic database. The processor does not convert GIS or CAD data.

## Development activation

Set the Worker environment to Development and explicitly set all three configuration values `DevelopmentManifest__Enabled=true`, `DevelopmentManifest__AcknowledgeSyntheticData=true` and `JobClaims__Enabled=true`. Supply an isolated loopback database through `ConnectionStrings__DefaultConnection`, using a name prefixed `geoportal_test_` or `geoportal_synthetic_` and a port other than 5435. Configure the shared absolute `Storage__UploadRootPath` under a trusted private parent. Use separately authorised synthetic data only. The Worker applies no migrations at startup.

Before activation, verify the server, port and database identity from a read-only connection. Confirm the database and filesystem belong to this test, inventory Pending rows and their uploads, and confirm all rows to be claimed are synthetic and intentionally in scope. Investigate any Processing row without lease metadata using the [M2.2 audit](../milestones/M2.2-queue-schema-and-atomic-claims.md). Verify the root and expected v1 directories, managed keys, byte limits and permissions. Do not start if the root, trust boundary or input identity is uncertain. The name and port checks supplement this audit.

`DevelopmentManifest__MaximumInputBytes` defaults to 100 MiB and accepts 1 byte through 1 GiB. JSON output is capped at 4 KiB and always uses the fixed result.json name. See [input and storage behaviour](storage-and-uploads.md#managed-worker-input-and-private-results).

## Defaults and bounds

| JobClaims setting | Default | Behaviour |
|---|---:|---|
| Enabled | false | QueueWorker exits before resolving queue services unless explicitly enabled and a processor is registered. |
| PollMilliseconds | 2,000 | Delay after each pass. One active attempt per host. |
| LeaseSeconds | 60 | PostgreSQL wall clock controls expiry. |
| RenewalMilliseconds | 15,000 | Separate scope and context. A rejected or unconfirmed renewal cancels the attempt. |
| MaximumAttempts | 3 | Count increments at committed claim only. |
| FirstRetryMilliseconds / LaterRetryMilliseconds | 5,000 / 30,000 | First retry and capped later delay. |
| RetryJitterMilliseconds | 1,000 | Deterministic inclusive jitter derived from low UUID bytes. |
| RecoveryBatchSize | 32 | At most 256 by validation. Use short skip-locked batches. |
| MaximumBackoffMilliseconds | 30,000 | Delay doubles from the poll interval on availability failure, capped here. |
| OperationTimeoutMilliseconds | 5,000 | Lifecycle command budget and separate reconciliation budget. M2.2 claims retain their five-second command and commit budgets. The orchestration call links a deadline to the host token. |
| ShutdownMilliseconds | 10,000 | Bounds how long the hosted service waits. Cancellation is cooperative. |

Validation requires the renewal interval plus two operation deadlines to fit inside the configured lease. Isolated tests may use short validated leases and deadlines. Driver cancellation and transaction disposal can take additional time. Treat any operation that misses its deadline as unconfirmed when the commit might have reached PostgreSQL. Do not retry the write blindly.

## Recovery and shutdown

Stopping the host stops claims and requests processor cancellation. If the processor actually exits while ownership is still usable, the Worker may attempt a guarded retry. If lease renewal failed, shutdown timed out or the check is uncertain, leave recovery to expiry. A processor may ignore cancellation. The single local active slot remains occupied until it exits, and its late result cannot authorise a transition after lost ownership or shutdown deadline.

An abrupt process termination has no cleanup or voluntary release. Recovery requeues only expired Processing rows with lease metadata, or marks them Failed at the attempt limit. Historical Processing rows with null leases remain subject to manual audit. Use the current job ID, token, attempt and timestamps to investigate privately. Log identifiers and safe categories. Keep tokens, credentials and physical paths out of public reports.

Database unavailability backs off between passes. A lost database connection during renewal cancels authorisation for durable effects. After reconnect the Worker resumes polling and expiry recovery. This does not imply exactly-once execution. The committed result pointer is fenced by the live lease. Keep private files if the outcome is uncertain.

Use the isolated [verification commands](automated-verification.md) for reproducible interruption and crash tests. Never pause, restart or migrate development databases for these tests.


## Manual orphan reconciliation

1. Record the job ID and exact attempt key from the private result directory. Stop the candidate attempt and establish that its process has exited or cannot use that key. A cancellation request alone is insufficient.
2. Query the exact job on the authoritative PostgreSQL database. Verify status, current token and expiry, and OutputFilePath. Reopen the connection if acknowledgement was lost and check the pointer, not just Completed status. If the pointer equals this key, retain it.
3. Retain when the database or root is unavailable, ownership or commit is unresolved, the attempt is active, or the result could be referenced. Treat a missing job row as requiring separate approval. Never remove another token's files or uploaded inputs.
4. With the original process definitively stopped and a durable row confirming another token's winning pointer, remove only the canonical unreferenced attempt file. Confirm the winning file and uploaded input still exist. Record the disposition and do not sweep unrelated directories.

For the M2.5 isolated API and Worker, follow the [debugger walkthrough](background-processing-debugger-walkthrough.md). It covers a second Worker, lease expiry and controlled synthetic storage failures. An actual manifest requires a private output owned by the current attempt before completion.

Before upgrade or rollback, see the [candidate migration and rollback guidance](../publication/v0.4-draft.md). Keep the Worker disabled while inspecting any backlog or preparing a rollback.

The [M3.2 toolchain checks](geojson-toolchain.md) are standalone. Real GeoJSON conversion remains unregistered.

## [M4.1 job classification](../milestones/M4.1-dxf-job-contract.md)

Use the matching schema and Worker together. Legacy Workers may stall on the new database guard. The manifest claim skips genuine jobs. Pending GeoJsonDxfDegreesV1 jobs with zero attempts are expected unless the Worker opts in.

## [M4.2 genuine job processing](../milestones/M4.2-safe-worker-execution.md)

The synthetic claim still selects Kind 0 only. Set `JobClaims:ClaimGeoJsonDxf` to `true` to let the isolated Development Worker also claim genuine jobs. The value must parse as a boolean or startup fails. The same switch registers the Kind 1 processor. Each genuine job ends Failed with the v0.5 validation code or `native_conversion_unavailable`, with no output file. Storage faults retry as for synthetic jobs. Stop every older Worker before migrating. A pre-M4.1 claim query has no kind filter and could lease a genuine row, so mixed-version fleets are not supported. Use disposable synthetic databases only.
