# GeoPortal project context

GeoPortal is a SimpluTech platform for GIS upload, validation and asynchronous processing. Its long-term aims include GIS and CAD conversion, coordinate reference system transformations, custom cutouts, spatial dataset management, CAD production, API-driven and commercial geospatial services, and potential multi-tenant SaaS.

## Baseline and current state

The accepted baseline is master at `064dfc6`. Historical milestones are v0.1 service layer, v0.2 file storage abstraction and v0.3 multipart upload pipeline. The local implementation tags cover v0.2 and v0.3. The v0.1 remote tag is a separate administrative matter.

The accepted baseline records successful Windows and WSL builds of all six projects, independently checked repository and LocalDB backups, and an uploaded file backup. The WSL review confirmed Ubuntu 24.04.5, x86-64, SDK 10.0.115, the Git baseline and existing restore artifacts. Windows verification and backup contents are supplied evidence. Preserve the existing Windows installation, database and backups.

The six application projects are Domain, Application, Infrastructure, API, Worker and Web. The [architecture overview](docs/architecture/overview.md) describes their dependencies. Source inspection established customer/project creation and lookup, upload metadata and multipart write paths, and conversion job records and manual status updates. Production processing and end-to-end runtime behaviour were outside the baseline source review.

EF Core currently targets SQL Server LocalDB. Customer owns projects and licences, projects own upload metadata and uploads own conversion jobs. Physical files use a relative local upload root. The supplied database inventory is two customers, two projects, three upload records, four jobs and zero licences, with one physical upload backed up. Contents and file-to-row correspondence remain unverified in WSL.

The Worker is heartbeat-only and Blazor contains template pages with no GeoPortal API client. Customer request binding exposes domain entities and job endpoints bypass the registered service. Uploads can leave partial or orphaned files and the JSON metadata path can register missing files. The public job status endpoint lacks guarded transitions. Authentication, ownership checks and automated tests are absent.

## Security baseline

Existing restore artifacts place System.Security.Cryptography.Pkcs 9.0.4 in API, Infrastructure and Worker via EF Core SQL Server 10.0.9 and Microsoft.Data.SqlClient 6.1.1. The advisories are [GHSA-846f-f764-76mx](https://github.com/advisories/GHSA-846f-f764-76mx) (High) and [GHSA-2fmv-rv2c-59x7](https://github.com/advisories/GHSA-2fmv-rv2c-59x7) (Moderate). The prior build reported 12 repeated warnings. Retain auditing and confirm remediation after provider replacement.

## Approved target and pending details

The [15 accepted ADRs](docs/decisions/README.md) cover WSL2, .NET 10, Clean Architecture, PostgreSQL/PostGIS, EF Core/Npgsql/NTS, a fresh synthetic database, shared storage, the dedicated Worker, Compose, loopback development, testing, review, secrets, AWS Linux and later GDAL. PostgreSQL, PostGIS, authentication, GDAL and conversion execution are pending implementation.

The local development image digest, confirmed port bindings, exact provider packages, seed approach, storage key and failure-handling contract, API compatibility for metadata creation and job status writes, test tooling and future AWS topology remain pending. The [.env template](.env.example) lists provisional defaults and empty secret fields.

## Milestones and review

M0.0 and [M0.1](docs/milestones/M0.1-project-foundation.md) are complete. The owner independently verified the standard Linux build and approved the M0.1 local commit. M0.2, the PostgreSQL/PostGIS database migration, is next and awaits authorisation. The [milestone register](docs/milestones/README.md) lists the remaining stages and future roadmap. Use narrowly scoped branches, milestone evidence, GitHub pull requests and independent review. Commit, push, merge and release only with authorisation.
