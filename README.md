# GeoPortal

The owner reports successful v0.5 Lightsail deployment and production verification for Web. The instance is retained stopped. This was an infrastructure proof only. External client access and live guest acceptance remain unverified.

GeoPortal is a geospatial data processing platform being built with .NET 10, Clean Architecture, background processing, and a staged path toward GDAL and PostGIS integration.

The goal is to provide a platform where users can upload spatial datasets such as GeoJSON, Shapefiles, and GeoPackages, process them asynchronously, and expose the resulting data through a modern API.

The Linux development database uses PostgreSQL 18 and PostGIS 3.7 through Docker Compose. The Windows LocalDB implementation remains available in Git history.

---

# Purpose

GeoPortal is a practical learning and reference implementation focused on the design and development of modern geospatial platforms using the Microsoft ecosystem and open-source GIS technologies.

The project serves several purposes:

- Demonstrate modern .NET architecture and engineering practices
- Explore geospatial processing workflows
- Evaluate technology choices and trade-offs
- Build a reusable foundation for future GIS products and services
- Document architectural decisions and lessons learned

Key areas of focus include:

- Clean Architecture
- API-first development
- Background processing
- File upload and storage workflows
- Spatial data processing
- GDAL integration
- PostGIS integration
- Cloud-ready storage patterns
- SaaS-ready architecture
- Operational resilience

The project intentionally favours simplicity, maintainability, and clear engineering decisions over premature optimisation.

---

# Current status

[v0.4](https://github.com/SimpluTech/GeoPortal/releases/tag/v0.4) is the latest published prerelease. The [v0.5 architecture](docs/architecture/geojson-geopackage-proposal.md) is accepted. [M3.2](docs/milestones/M3.2-geojson-validation.md) delivered accepted standalone validation and toolchain checks. The owner accepted M3.3A. The [M3.3B0 review](docs/milestones/M3.3b0-toolchain-verification.md) records the pinned image and the controls still required before conversion. [M3.4D](docs/milestones/M3.4d-synthetic-handoff-fidelity.md) checks synthetic GeoPackage fixtures against validated GeoJSON before deleting them. Try [Check GeoJSON on localhost](docs/milestones/M3.5a-geojson-validation-feature.md) for one-off structural and 2D topology checks with a JSON report. For non-Development Web startup see the [restricted pilot settings and mandatory key storage](docs/milestones/M3.5c-aws-oidc-pilot-preparation.md). Explore the [offline knowledge base](docs/interactive/README.md) for architecture, API, database and verification details.

| Feature | Current state |
|---|---|
| API | Create and read customers, projects, file metadata and conversion jobs. New jobs require a managed physical upload and start Pending. The public status route returns 410. |
| Persistence | EF Core with Npgsql and local file storage. |
| Uploads | Multipart upload validates input, writes physical bytes and persists metadata. The legacy JSON creation route returns 410. |
| Worker | Heartbeat by default. Explicit synthetic development activation enables PostgreSQL claims, lease recovery and private JSON manifest publication. GIS and CAD conversion are future work. |
| Web | Blazor template pages without GeoPortal API integration. |
| API documentation | Development OpenAPI and Swagger UI. |
| Spatial database | PostgreSQL/PostGIS foundation with NetTopologySuite provider support. Spatial business entities are future work. |

The API lacks authentication and customer ownership checks. Keep development services on loopback and use synthetic data. The historical SQL Server graph resolved vulnerable System.Security.Cryptography.Pkcs 9.0.4. See the [project context and advisories](PROJECT-CONTEXT.md#security-baseline).

---

# Architecture

Domain defines the core model. Application defines service contracts and DTOs. Infrastructure implements EF Core persistence and local storage. API wires scoped customer, project, upload and job services. Worker runs its hosted heartbeat or the explicitly activated synthetic manifest queue. Web serves its own template pages.

The [Worker operations runbook](docs/runbooks/worker-operations.md) describes activation, recovery and cleanup.

See the [current and target architecture](docs/architecture/overview.md), [approved ADRs](docs/decisions/README.md) and [development runbooks](docs/runbooks/README.md).

---

# Solution Structure

```text
GeoPortal.Api            HTTP API endpoints
GeoPortal.Application    DTOs and service interfaces
GeoPortal.Domain         Entities, enums and domain models
GeoPortal.Infrastructure EF Core, storage and external integrations
GeoPortal.Worker         Hosted Worker, currently a heartbeat
GeoPortal.Web            Blazor template and future user interface
```

---

# Implemented Features

## Customer Management

Supports listing, retrieving and creating customer records.

## Project Management

Supports listing, retrieving and creating projects, with a customer filter.

## File Metadata Management

Supports storage and retrieval of uploaded file information including:

- Original file name
- Stored file name
- File path
- File extension
- File size
- Processing status
- Associated project

## File Upload Pipeline

The platform now supports real multipart file uploads.

Workflow:

```text
Upload File
    |
    v
Store Physical File
    |
    v
Persist Metadata
    |
    v
Retrieve Through API
```

Uploaded files are currently stored on the local filesystem using the storage abstraction layer.

Example storage structure:

```text
configured-storage-root/
└── v1/
    └── {project-id}/
        └── {generated-file-name}
```

---

# Architecture Decisions

## Database foundation

The initial milestones used SQL Server LocalDB. M0.2 uses a fresh PostgreSQL 18/PostGIS 3.7 database for synthetic development data. The Windows database and backups remain separate. See the [database decision](docs/decisions/ADR-004-postgresql-postgis.md).

---

## Storage Abstraction

### Decision

Abstract storage from the beginning.

Current implementation:

- LocalFileStorageService

An S3 adapter is a possible future extension.

### Why

Storage is a core platform concern.

Introducing the abstraction early avoids major refactoring when cloud storage is added.

---

## Dedicated Worker Process

### Decision

Use a dedicated Worker process for future conversion execution.

### Why

Geospatial processing can be:

- CPU intensive
- Memory intensive
- Long running

Separating workloads provides:

- Better fault isolation
- Independent scaling
- Cleaner deployment boundaries
- Improved API responsiveness

---

## GDAL Integration Strategy

### Decision

The earlier design proposes invoking GDAL command-line tools as external processes. The integration mechanism remains pending v0.7.

### Why

Benefits include:

- Simpler deployment
- Better crash isolation
- Easier containerisation
- Greater operational stability

Candidate tools include:

- ogr2ogr
- gdal_translate
- gdalwarp

---

## Authentication

### Decision

[M4.1](docs/milestones/M4.1-dxf-job-contract.md) registers local GeoJSON → DXF requests up to 16 MiB. They stay Pending unless an isolated Development Worker explicitly opts in. [M4.2](docs/milestones/M4.2-safe-worker-execution.md) then validates the managed bytes and ends each genuine job as Failed, with a validation code or `native_conversion_unavailable`. It writes no DXF or output. Only synthetic jobs can produce JSON manifests. General authentication and authorisation move later in the proposed sequence and remain necessary for external use. Registration accepts only GeoJSON → DXF (genuine Kind 1) and GeoJSON → GPKG (Kind 0 synthetic). Any other pair returns `400 unsupported_format`, as the owner accepted on 27 December 2026. Historical jobs remain preserved and readable.

### Why

Authentication impacts:

- API design
- Data ownership
- Multi-tenancy
- Authorisation

Adding it before the platform grows significantly reduces future rework.

---

# Roadmap

[v0.3.1 foundation](docs/milestones/v0.3.1-foundation.md) progresses through M0.0 baseline review (complete), M0.1 governance (complete), M0.2 database migration (complete), M0.3 storage and API hardening (complete), M0.4 testing and tooling (complete), and M0.5A local release verification (complete). M0.5B and M0.5C completed controlled publication of v0.3.1.

| Version | Theme |
|---|---|
| v0.3.2 | Architecture cleanup |
| v0.4 | Background job processing |
| v0.5 | GeoJSON processing |
| v0.6 | Local GeoJSON → DXF job contract: M4.1 registration and M4.2 safe Worker execution, both implemented for review. No DXF is produced yet. Later work requires approval |
| v0.7 | GDAL integration |
| v0.8 | Spatial data platform |
| v0.9 | Web application and deployment |
| v1.0 | Functional MVP |
| v1.x | Commercial GIS and CAD services |
| v2.x | Multi-tenant SaaS platform |

Future work remains subject to review and approval. See the [milestone register](docs/milestones/README.md) and [changelog](CHANGELOG.md).

---

# Running Locally

## Prerequisites

- WSL2 Ubuntu 24.04 and the .NET 10 SDK selected by [global.json](global.json).
- Docker Engine and Compose for PostgreSQL/PostGIS. See the [database migration runbook](docs/runbooks/database-migration.md) for configuration and explicit migration commands.

Set the same absolute `Storage__UploadRootPath` for API and Worker. See the [storage runbook](docs/runbooks/storage-and-uploads.md) and [API compatibility notes](docs/architecture/api-compatibility.md).

Use the [automated verification runbook](docs/runbooks/automated-verification.md) to build and run the unit and isolated PostGIS test suites.

## Run API

Start the database, configure `ConnectionStrings__DefaultConnection` and apply the migrations in the same shell before launching. [Database migration runbook](docs/runbooks/database-migration.md)

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project GeoPortal.Api --no-launch-profile -- --urls http://127.0.0.1:5090
```

## Run Worker

```bash
dotnet run --project GeoPortal.Worker
```

---

# Technology Stack

## Current

- .NET 10
- ASP.NET Core
- Entity Framework Core
- PostgreSQL, PostGIS and Npgsql
- Clean Architecture
- Swagger / OpenAPI
- Local File Storage

## Planned

- JWT Authentication
- Background Workers
- GDAL
- Amazon S3
- AWS Services

---

# Source availability and licensing

GeoPortal source code is publicly visible in [SimpluTech/GeoPortal](https://github.com/SimpluTech/GeoPortal). First-party code remains under default copyright and carries no general open-source licence grant. Third-party components remain subject to their respective licences. Future licensing arrangements may be considered separately. [Third-party notices](THIRD-PARTY-NOTICES.md)

# Releases

See the [published v0.4 prerelease](https://github.com/SimpluTech/GeoPortal/releases/tag/v0.4) and the [M3.1 plan](docs/milestones/M3.1-geojson-processing-plan.md). The [publication readiness assessment](docs/publication/publication-readiness.md) records the existing licensing decision.

| Version | Description |
|-----------|-------------|
| v0.1 | Service Layer Foundation |
| v0.2 | File Storage Abstraction |
| v0.3 | Upload Pipeline |

---

# Project Status

This repository is under active development and documents the architecture, implementation decisions, and evolution of a modern geospatial processing platform built with .NET, Clean Architecture, background processing, and open-source GIS technologies.
