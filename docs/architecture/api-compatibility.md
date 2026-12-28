# API compatibility and errors

GeoPortal development is loopback only. Customer ownership and authentication are deferred. Use synthetic data.

| Operation | Behaviour |
|---|---|
| `POST /api/customers` | Accepts name and email. IDs, timestamps and navigation properties are server-managed. Name and email are required and bounded at 200 and 254 characters. The scoped customer service returns a DTO with `id`, `name`, `email`, `createdAt`, nullable `updatedAt` and empty `projects` and `licences` arrays. The same fields are used on reads, and creation returns 201 with a Location to the read route. |
| `POST /api/projects` | Accepts name, optional description and customer ID. Name and description are bounded at 200 and 2,000 characters. A missing customer returns 404. |
| `POST /api/uploaded-files` | Returns 410 with migration guidance. Register new files with the multipart endpoint. Existing metadata records remain readable. |
| `POST /api/uploaded-files/upload` | Requires a valid project and a non-empty file. Invalid project identifiers or filenames return 400, missing projects return 404, oversized uploads return 413 and unsupported extensions return 415. |
| `POST /api/conversion-jobs` | Accepts a file ID and target identifier up to 16 characters. [M4.1](../milestones/M4.1-dxf-job-contract.md) adds the server-selected string kind to job responses. GeoJSON → DXF is genuine and GeoJSON → GPKG is synthetic. Other format pairs return 400 (unsupported_format). DXF inputs over 16 MiB return 413 (input_limit). The API verifies a managed physical file exists and has the recorded size. A missing file row returns 404. Legacy metadata or an unavailable physical file returns 409. New jobs always start Pending. |
| `PATCH /api/conversion-jobs/{id}/status` | Returns 410. Public status and output path mutations are disabled. Job reads remain available. Output path and raw error fields remain null pending approved processing. |

The future transitions are Pending → Processing and Processing → Completed or Failed. Claiming, execution, retry, leasing and cancellation require separate design.

**Compatibility note, M4.1 (accepted by the owner on 27 December 2026).** Job registration now returns 400 (unsupported_format) for format pairs other than GeoJSON → DXF and GeoJSON → GPKG. Earlier versions accepted any valid target as a synthetic job. Existing historical jobs remain preserved and readable. [M4.2](../milestones/M4.2-safe-worker-execution.md) does not change the API contract.

Validation and unexpected failures use ProblemDetails. Expected input errors contain safe guidance, and unexpected errors omit exception messages and physical paths. Database connection failures and PostgreSQL shutdown or startup conditions return 503 where the API can still send a response. Other database failures return 500. After a restart, a later request can reconnect without restarting the API. No automatic write retries are enabled. A 503 or a disconnected client can still reflect an unknown commit outcome. Confirm the operation's result before repeating a write.

See [storage and uploads](../runbooks/storage-and-uploads.md) for byte limits, legacy metadata and compensation boundaries.
