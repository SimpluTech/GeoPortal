# Changelog

## Unreleased

- v0.4 candidate adds atomic PostgreSQL claims, database-timed leases, bounded retries and fenced private result publication for an opt-in synthetic development manifest. The released HTTP contract is preserved. The additive migration must be applied explicitly. See the [proposed release notes](docs/publication/v0.4-draft.md).

- M2.5 verifies the isolated development manifest through the released API contract and documents the debugger workflow. The owner observed expired lease recovery and verified the private manifest against the synthetic fixture. The owner accepted M2.5 on 6 December 2026.

- v0.3.2 M1.2 moves customer persistence behind a service and preserves the existing HTTP response shape. Request cancellation now reaches active service and EF operations. Adds focused regression tests and updates the offline architecture knowledge base.

## v0.3.1 — Linux and PostgreSQL/PostGIS Foundation

- M0.1 records the approved architecture and establishes agent guidance, milestone and review procedures, development runbooks, SDK selection and a secrets-free configuration template.
- M0.1 passed independent review, including the standard Linux build of all six projects. The project owner approved a local commit.
- M0.2 adds the pinned PostgreSQL 18/PostGIS 3.7 development database, Npgsql and NetTopologySuite, a PostgreSQL migration baseline and a repository-local EF Core tool. Independent review passed on 3 December 2026, including the standard Linux build, transitive security audit and database verification.
- M0.3 adds shared storage, validated multipart uploads with compensation, verified-file job submission, ProblemDetails and temporary database failure handling. Metadata-only upload registration and public job status updates now return 410. Independent review passed on 3 December 2026, including the standard Linux build, transitive audit and database health checks.
- M0.4 adds .NET 10 unit and isolated PostgreSQL/PostGIS integration tests, a local verification wrapper and a GitHub Actions workflow. Independent review passed on 3 December 2026, including the standard Linux build, complete test suite and transitive audit.
- M0.5A clean-clone build, tests, audit and fresh database verification passed. M0.5A received final local approval on 4 December 2026. The public repository moved to SimpluTech/GeoPortal. M0.5B and M0.5C completed hosted verification and published v0.3.1.

## v0.3 — Upload pipeline

- Added multipart file uploads to local storage and persisted upload metadata.

## v0.2 — File storage abstraction

- Added a storage contract and local file storage adapter.

## v0.1 — Service layer

- Established the early domain, persistence and API structure and introduced application service contracts.
