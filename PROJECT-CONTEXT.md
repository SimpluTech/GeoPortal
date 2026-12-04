# GeoPortal project context

GeoPortal is a SimpluTech platform for GIS upload, validation and asynchronous processing. Its long-term aims include GIS and CAD conversion, coordinate reference system transformations, custom cutouts, spatial dataset management, CAD production, API-driven and commercial geospatial services, and potential multi-tenant SaaS.

## Repository

The public repository is [SimpluTech/GeoPortal](https://github.com/SimpluTech/GeoPortal). The owner completed the repository transfer and separation of GitHub access. Existing Git history is preserved and new commits use the configured SimpluTech identity. See the [Git workflow](docs/runbooks/git-workflow.md).

## Baseline and current state

The current released baseline is [v0.3.1](https://github.com/SimpluTech/GeoPortal/releases/tag/v0.3.1) at `1675c5bfd2d7c184c2e2d135ffeacc3c5ad3b45d`. The original foundation baseline was master at `064dfc6`. Historical milestones are v0.1 service layer, v0.2 file storage abstraction and v0.3 multipart upload pipeline. The historical v0.1 tag was restored from the verified Windows bundle in M0.5B. The v0.2 and v0.3 tags were preserved.

The accepted baseline records successful Windows and WSL builds of all six projects, independently checked repository and LocalDB backups, and an uploaded file backup. The WSL review confirmed Ubuntu 24.04.5, x86-64, SDK 10.0.115, the Git baseline and existing restore artifacts. Windows verification and backup contents are supplied evidence. Preserve the existing Windows installation, database and backups.

The six application projects are Domain, Application, Infrastructure, API, Worker and Web. The [architecture overview](docs/architecture/overview.md) describes their dependencies. Source inspection established customer/project creation and lookup, upload metadata and multipart write paths, and conversion job records. Production processing and end-to-end runtime behaviour were outside the baseline source review.

EF Core now targets PostgreSQL through Npgsql. The versioned Compose database enables PostGIS and EF Core is configured with NetTopologySuite. Customer owns projects and licences, projects own upload metadata and uploads own conversion jobs. Physical files use an absolute shared root and portable relative keys. The supplied historical Windows database inventory is two customers, two projects, three upload records, four jobs and zero licences, with one physical upload backed up. Contents and file-to-row correspondence remain unverified in WSL.

The Worker registers shared storage and remains heartbeat-only. Blazor contains template pages with no GeoPortal API client. Customer routes use a scoped service and a compatibility response DTO. Active persistence paths receive the request cancellation token. Uploads compensate for confirmed pre-commit failures. Metadata-only creation and public status mutations return 410. Crash reconciliation, authentication and ownership remain pending. M0.4 adds isolated automated regression tests.

## Security baseline

Historical SQL Server restore artifacts placed System.Security.Cryptography.Pkcs 9.0.4 in API, Infrastructure and Worker via EF Core SQL Server 10.0.9 and Microsoft.Data.SqlClient 6.1.1. The advisories are [GHSA-846f-f764-76mx](https://github.com/advisories/GHSA-846f-f764-76mx) (High) and [GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7) (Moderate). The prior build reported 12 repeated warnings. M0.2 removes the SQL Server provider path. See the [M0.2 verification record](docs/milestones/M0.2-postgis-migration.md) for the dependency audit.

## Approved target and pending details

The [15 accepted ADRs](docs/decisions/README.md) cover WSL2, .NET 10, Clean Architecture, PostgreSQL/PostGIS, EF Core/Npgsql/NTS, a fresh synthetic database, shared storage, the dedicated Worker, Compose, loopback development, testing, review, secrets, AWS Linux and later GDAL. Authentication, GDAL, conversion execution and spatial business entities remain future work.

The [database migration runbook](docs/runbooks/database-migration.md) documents the pinned database setup and explicit migrations. The [storage runbook](docs/runbooks/storage-and-uploads.md) and [API notes](docs/architecture/api-compatibility.md) describe M0.3 behaviour. The [verification runbook](docs/runbooks/automated-verification.md) documents local tests and CI. Future AWS topology remains pending.

## Milestones and review

M0.0 and [M0.1](docs/milestones/M0.1-project-foundation.md) are complete. The owner independently verified the standard Linux build and approved the M0.1 local commit. [M0.2](docs/milestones/M0.2-postgis-migration.md) is complete and independently approved. [M0.3](docs/milestones/M0.3-storage-api.md) is complete and independently approved. [M0.4](docs/milestones/M0.4-automated-verification.md) is complete and independently approved. [M0.5A](docs/milestones/M0.5a-local-release-readiness.md) is complete and approved for a local commit. M0.5B and M0.5C are complete. [PR #1](https://github.com/SimpluTech/GeoPortal/pull/1) merged and [master CI](https://github.com/SimpluTech/GeoPortal/actions/runs/47442693034) verified the released commit. The owner accepted the [M1.1 architecture review](docs/milestones/M1.1-architecture-review.md) and the [interactive knowledge base](docs/interactive/README.md). The owner accepted the [M1.2 implementation](docs/milestones/M1.2-architecture-cleanup-implementation.md) and its review archive. The unreleased v0.3.2 candidate is in [M1.3A local release readiness](docs/milestones/M1.3a-local-release-readiness.md). Publishing the branch or opening a pull request awaits separate M1.3B authorisation. The [milestone register](docs/milestones/README.md) lists the remaining stages and future roadmap. Use narrowly scoped branches, milestone evidence, GitHub pull requests and independent review. Commit, push, merge and release only with authorisation.
