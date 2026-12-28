# Changelog

## Unreleased

- The owner accepted the narrower M4.1 registration contract on 27 December 2026. GeoJSON → DXF registers a genuine Kind 1 job, GeoJSON → GPKG keeps the Kind 0 synthetic behaviour, and any other pair returns `400 unsupported_format`. Existing historical jobs remain preserved and readable.
- [M4.2](docs/milestones/M4.2-safe-worker-execution.md) adds an explicit opt-in (`JobClaims:ClaimGeoJsonDxf`, default off) for the isolated Development Worker to claim genuine GeoJSON → DXF jobs. Managed input is reopened and checked with the v0.5 rules. Each job ends Failed with a validation code or `native_conversion_unavailable`. No DXF, manifest or output is written. Migration `ConversionJobKindProcessing` relaxes the M4.1 check so genuine rows can be leased and failed, never completed or given output. Stop older API and Worker binaries before applying it. Kind 0 behaviour is unchanged.

- [M4.1](docs/milestones/M4.1-dxf-job-contract.md) registers local GeoJSON → DXF requests up to 16 MiB. They stay Pending. Only synthetic jobs can produce JSON manifests. A guarded migration distinguishes legacy jobs from genuine requests.

- [M3.5C](docs/milestones/M3.5c-aws-oidc-pilot-preparation.md) requires persistent certificate-protected keys outside Development. The local follow-up rejects reuse of the TLS key for Data Protection. The owner reports successful v0.5 Lightsail deployment and production verification for Web. The instance is retained stopped. This was an infrastructure proof only. External client access and live guest acceptance remain unverified.

- [M3.5B](docs/milestones/M3.5b-restricted-client-pilot.md) requires configured OpenID Connect and private TLS for non-Development Web startup and adds same-origin validation for invited users.

- [M3.5A](docs/milestones/M3.5a-geojson-validation-feature.md) adds the local Check GeoJSON page, validation endpoint and downloadable reports for accepted and rejected files.

- [M3.4D](docs/milestones/M3.4d-synthetic-handoff-fidelity.md) verifies synthetic single-layer GeoPackage fidelity in private staging. The Worker and API remain unchanged.
- M3.3B0 records the approved GDAL image identity and the isolation controls still required before standalone conversion.
- M3.2 adds standalone bounded GeoJSON structural validation and normalisation, plus Linux process and GDAL capability checks. Conversion and Worker activation remain planned.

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
