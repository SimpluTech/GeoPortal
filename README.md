# GeoPortal

GeoPortal is a geospatial data processing platform being built with .NET 10, Clean Architecture, background processing, and a staged path toward GDAL and PostGIS integration.

The goal is to provide a platform where users can upload spatial datasets such as Shapefiles, GeoPackages and GeoJSON files, process them asynchronously, and expose the processed data through a queryable API.

The current implementation uses SQL Server for the walking skeleton stage. PostgreSQL/PostGIS is planned for the spatial platform phase.

---

# Purpose

GeoPortal is a working reference implementation focused on the design and implementation of modern geospatial platforms.

The project documents architectural decisions, evaluates technical trade-offs, and builds a practical end-to-end geospatial processing platform using modern .NET technologies.

Key areas of focus include:

- Clean Architecture
- API-first development
- Background processing
- File upload and storage workflows
- GDAL-based dataset conversion
- Spatial database integration
- Cloud-ready storage patterns
- Multi-tenant SaaS design
- Operational resilience

The project intentionally favours simplicity, maintainability, and clear engineering decisions over premature optimisation.

---

# Current Status

**Status:** Work in Progress

The project is currently at the walking skeleton stage.

Implemented so far:

- Solution structure and project separation
- Core domain entities
- Service-layer architecture
- Dependency Injection wiring
- CRUD APIs for core entities
- Local file storage abstraction
- Foundation for upload and processing workflows

Current feature status:

| Feature | Status |
|----------|----------|
| Solution Structure | ✅ Complete |
| Service Layer | ✅ Complete |
| CRUD APIs | ✅ Complete |
| Local File Storage Abstraction | ✅ Complete |
| File Uploads | 🚧 In Progress |
| JWT Authentication | Planned |
| Worker Processing | Planned |
| GDAL Integration | Planned |
| PostgreSQL/PostGIS Spatial Platform | Planned |
| AWS/S3 Storage | Planned |

Target architecture:

```text
Browser
    |
    v
GeoPortal.Web
    |
    v
GeoPortal.Api
    |
    v
GeoPortal.Application
    |
    v
GeoPortal.Domain

GeoPortal.Infrastructure
    |
    +-- SQL Server currently
    +-- PostgreSQL/PostGIS planned
    +-- Local file storage currently
    +-- S3 planned
    +-- GDAL execution planned

GeoPortal.Worker
    |
    +-- Background processing planned
```

---

# Solution Structure

```text
GeoPortal.Api            HTTP API with thin controllers
GeoPortal.Application    Use cases, orchestration, DTOs and interfaces
GeoPortal.Domain         Entities, enums and domain rules
GeoPortal.Infrastructure Data access, storage and external integrations
GeoPortal.Worker         Background job processor
GeoPortal.Web            User interface
```

Dependency flow:

```text
Api
  |
  v
Application
  |
  v
Domain

Infrastructure
  |
  v
Application
  |
  v
Domain
```

The Application layer defines contracts and use-case-facing services. Infrastructure implements those contracts and is wired through Dependency Injection.

This keeps business logic testable without requiring direct coupling to a database, file storage provider, or GDAL installation.

---

# Architecture Decisions

The decisions below are recorded in options-considered, decision and trade-off format because the reasoning behind the design is as important as the implementation.

---

## 1. SQL Server First, PostgreSQL/PostGIS Later

### Options Considered

- SQL Server for the walking skeleton
- PostgreSQL/PostGIS from day one
- File-based querying through GDAL only

### Decision

Use SQL Server for the early walking skeleton and move to PostgreSQL/PostGIS during the spatial platform phase.

### Why

The immediate goal is to prove the application architecture, service layer, upload pipeline and worker workflow before introducing spatial database complexity.

SQL Server is already familiar and sufficient for the current CRUD and job-tracking requirements.

PostGIS remains the planned spatial foundation once the project reaches spatial querying, GeoJSON output and dataset storage.

### Trade-offs

This creates a future migration step from SQL Server to PostgreSQL/PostGIS.

That trade-off is accepted because the current priority is delivering a working end-to-end processing pipeline before optimising the spatial database layer.

---

## 2. PostGIS as the Future Spatial Foundation

### Options Considered

- PostgreSQL + PostGIS
- SQL Server Spatial
- File-based querying through GDAL

### Decision

PostGIS will be introduced when the project reaches spatial dataset storage and querying.

### Why

PostGIS is the industry standard for open-source spatial workloads and provides:

- Spatial indexing
- Rich spatial functions
- GeoJSON support
- Strong cloud support
- Excellent integration with modern GIS tooling

### Trade-offs

The platform will become tied to PostgreSQL for spatial features.

Some advanced spatial operations may require raw SQL rather than pure EF Core.

---

## 3. GDAL via External Process Execution

### Options Considered

- GDAL C# bindings
- MaxRev.Gdal packages
- External process execution using ogr2ogr and gdal_translate

### Decision

GDAL will be executed as an external process.

### Why

External execution provides:

- Simpler deployment
- Better process isolation
- Easier containerisation
- Protection against crashes caused by malformed datasets

A failed conversion affects only the child process rather than the worker itself.

### Trade-offs

This approach provides less fine-grained in-process control.

It also requires careful process management, including timeout handling, exit-code checking and stderr capture.

---

## 4. File Storage Abstraction

### Options Considered

- Local filesystem only
- Amazon S3 from day one
- Storage abstraction with multiple implementations

### Decision

Use a storage abstraction from the beginning.

Current implementation:

- LocalFileStorageService

Planned implementation:

- S3FileStorageService

### Why

Storage is a core platform concern.

Introducing the abstraction early keeps local development simple while avoiding a larger refactor when cloud storage is introduced.

### Trade-offs

Abstractions created before multiple implementations exist can become overly tailored to the first implementation.

To reduce this risk, the interface is intentionally kept small and focused.

---

## 5. Background Worker Process

### Options Considered

- Hosted service inside the API
- Separate worker process
- Full queue broker such as RabbitMQ or SQS from day one

### Decision

Use a dedicated worker process.

### Why

Spatial processing is long-running and resource-intensive.

Separating processing from request handling provides:

- Independent scaling
- Cleaner deployments
- Better fault isolation
- Reduced API resource contention

### Trade-offs

This adds deployment and operational complexity compared with a single API process.

---

## 6. Job Processing Strategy

### Planned Approach

Jobs will move through a simple state machine:

```text
Pending
    |
    v
Processing
    |
    v
Succeeded

or

Failed
```

Future versions will introduce:

- Retry policies
- Poison-job limits
- Multi-worker support
- PostgreSQL row-locking with FOR UPDATE SKIP LOCKED
- Stale-job recovery

### Why

The goal is to keep the initial implementation simple while leaving a clear path toward horizontal scaling.

---

## 7. Authentication Early

### Decision

JWT authentication is planned early in the roadmap.

### Why

Authentication influences:

- API design
- Testing
- Data ownership
- Multi-tenancy

Adding it while the API surface remains relatively small reduces future rework.

### Trade-offs

Slightly slower early development due to token management during testing.

---

## 8. Web Front-End Strategy

### Decision

Start with a server-rendered ASP.NET Core front end.

A React SPA remains a future option once the API surface stabilises.

### Why

Benefits include:

- Simpler deployment
- Faster iteration
- Single solution structure
- Reduced front-end complexity during early development

### Trade-offs

Less flexibility compared with a dedicated SPA architecture.

---

# Roadmap

| Version | Theme | Scope |
|----------|--------|--------|
| v0.1 | Service Layer | Clean Architecture foundation, CRUD APIs |
| v0.2 | File Storage and Uploads | Storage abstraction and upload pipeline |
| v0.3 | Authentication | JWT security model |
| v0.4 | Worker Processing | Job execution and background processing |
| v0.5 | GDAL Integration | Dataset conversion workflows |
| v0.6 | Spatial Platform | PostgreSQL/PostGIS migration, spatial querying and GeoJSON output |
| v1.0 | MVP | End-to-end geospatial processing platform |

---

# Running Locally

## Prerequisites

- .NET 10 SDK
- SQL Server or SQL Server LocalDB
- Visual Studio 2026 or compatible .NET IDE

## Run the API

```bash
dotnet run --project GeoPortal.Api
```

## Run the Worker

```bash
dotnet run --project GeoPortal.Worker
```

Additional setup instructions, database migration steps, Docker Compose configuration and GDAL setup will be documented as the platform evolves.

---

# Technology Stack

## Current

- .NET 10
- ASP.NET Core
- Entity Framework Core
- SQL Server
- Clean Architecture
- Local file storage

## Planned

- JWT Authentication
- Background Worker processing
- GDAL
- PostgreSQL
- PostGIS
- NetTopologySuite
- Docker
- Amazon S3
- AWS deployment

---

# Project Status

This repository is under active development and documents the architecture, implementation decisions and evolution of a modern geospatial processing platform built with .NET, background processing, GDAL and PostGIS.
