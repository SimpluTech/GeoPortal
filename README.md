# GeoPortal

A geospatial data platform being built with .NET 10, PostgreSQL/PostGIS, and GDAL, using Clean Architecture and a dedicated background worker for long-running spatial processing.

The long-term goal is to provide a platform where users can upload spatial datasets (Shapefile, GeoPackage, GeoJSON, etc.), process them asynchronously, store them in PostGIS, and expose them through a queryable API — forming the foundation of a multi-tenant spatial SaaS platform.

---

# Purpose

GeoPortal is a working reference implementation focused on the design and implementation of modern geospatial platforms.

The project is used to document architectural decisions, evaluate technical trade-offs, and build a practical end-to-end geospatial processing platform using modern .NET technologies.

Key areas of focus include:

* Clean Architecture
* Background processing
* Spatial databases
* GDAL integration
* Cloud-ready storage patterns
* Multi-tenant SaaS design
* API-first development
* Operational resilience

The project intentionally favours simplicity, maintainability, and clear engineering decisions over premature optimisation.

---

# Current Status

**Status:** Work in Progress

The project is currently at the **walking skeleton stage (v0.1)**.

Implemented so far:

* Solution structure and project separation
* Core Domain entities
* Service-layer architecture
* Dependency Injection wiring
* CRUD APIs for core entities
* Foundation for upload and processing workflows

Current feature status:

| Feature                  | Status         |
| ------------------------ | -------------- |
| Solution Structure       | ✅ Complete     |
| Service Layer            | ✅ Complete     |
| CRUD APIs                | ✅ Complete     |
| File Storage Abstraction | 🚧 In Progress |
| File Uploads             | 🚧 In Progress |
| JWT Authentication       | Planned        |
| Worker Processing        | Planned        |
| GDAL Integration         | Planned        |
| PostGIS Spatial Queries  | Planned        |
| AWS Deployment           | Planned        |

Target architecture:

```text
Browser
    │
    ▼
GeoPortal.Web
    │
    ▼
GeoPortal.Api
    │
    ▼
GeoPortal.Application
    │
    ▼
GeoPortal.Domain

GeoPortal.Infrastructure
    │
    ├── PostgreSQL / PostGIS
    ├── File Storage
    └── GDAL Execution

GeoPortal.Worker
    │
    └── Background Processing
```

---

# Solution Structure

```text
GeoPortal.Api            HTTP API (thin controllers)
GeoPortal.Application    Use cases, orchestration, interfaces
GeoPortal.Domain         Entities, value objects, domain rules
GeoPortal.Infrastructure Data access, storage, external integrations
GeoPortal.Worker         Background job processor
GeoPortal.Web            User interface
```

Dependency flow:

```text
Api
  ↓
Application
  ↓
Domain

Infrastructure
  ↓
Application
  ↓
Domain
```

The Application layer defines contracts and use cases. Infrastructure implements those contracts and is wired through Dependency Injection.

This keeps business logic testable without requiring a database, file storage system, or GDAL installation.

---

# Architecture Decisions

The decisions below are recorded in "options considered → decision → trade-offs" format because understanding the reasoning behind a design is often more valuable than the implementation itself.

---

## 1. PostGIS as the Spatial Foundation

### Options Considered

* PostgreSQL + PostGIS
* SQL Server Spatial
* File-based querying through GDAL

### Decision

PostgreSQL is used as the primary database platform from the start.

PostGIS is the planned spatial foundation and will be introduced during the spatial-platform phase of the roadmap.

### Why

PostGIS is the industry standard for open-source spatial workloads and provides:

* Spatial indexing (GiST)
* Rich spatial functions (ST_*)
* GeoJSON support
* Strong cloud support
* Excellent integration with modern GIS tooling

### Trade-offs

* Platform becomes tied to PostgreSQL
* Some advanced spatial operations may require raw SQL rather than pure EF Core

---

## 2. GDAL via External Process Execution

### Options Considered

* GDAL C# bindings
* MaxRev.Gdal packages
* External process execution (ogr2ogr, gdal_translate)

### Decision

GDAL will be executed as an external process.

### Why

External execution provides:

* Simpler deployment
* Better isolation
* Easier containerisation
* Protection against crashes caused by malformed datasets

A failed conversion affects only the child process rather than the worker itself.

### Trade-offs

* Less fine-grained control
* Process management complexity
* Need for timeout and error handling

Future worker implementations will capture exit codes and stderr output for diagnostics.

---

## 3. File Storage Abstraction

### Options Considered

* Local filesystem only
* Amazon S3 from day one
* Storage abstraction with multiple implementations

### Decision

Use a storage abstraction from the beginning.

Initial implementation:

* LocalFileStorageService

Planned implementation:

* S3FileStorageService

### Why

Storage is a core platform concern.

Introducing the abstraction early keeps development simple while avoiding future refactoring when cloud storage is introduced.

### Trade-offs

Abstractions created before multiple implementations exist can become overly tailored to the first implementation.

To mitigate this, the interface is intentionally kept small and focused.

---

## 4. Background Worker Process

### Options Considered

* Hosted service inside API
* Separate worker process
* Full queue broker (RabbitMQ, SQS)

### Decision

Use a dedicated worker process.

### Why

Spatial processing is long-running and resource-intensive.

Separating processing from request handling provides:

* Independent scaling
* Cleaner deployments
* Better fault isolation
* Reduced API resource contention

### Trade-offs

Additional deployment complexity and operational overhead.

---

## 5. Job Processing Strategy

### Planned Approach

Jobs will move through a simple state machine:

```text
Pending
    ↓
Processing
    ↓
Succeeded

or

Failed
```

Future versions will introduce:

* Retry policies
* Poison-job limits
* Multi-worker support
* PostgreSQL row-locking with FOR UPDATE SKIP LOCKED
* Stale-job recovery

### Why

The goal is to keep the initial implementation simple while leaving a clear path toward horizontal scaling.

---

## 6. Authentication Early

### Decision

JWT authentication is introduced early in the roadmap.

### Why

Authentication influences:

* API design
* Testing
* Data ownership
* Multi-tenancy

Adding it while the API surface remains relatively small reduces future rework.

### Trade-offs

Slightly slower early development due to token management during testing.

---

## 7. Web Front-End Strategy

### Decision

Start with a server-rendered ASP.NET Core front end.

A React SPA remains a future option once the API surface stabilises.

### Why

Benefits include:

* Simpler deployment
* Faster iteration
* Single solution structure
* Reduced front-end complexity during early development

### Trade-offs

Less flexibility compared with a dedicated SPA architecture.

---

# Roadmap

| Version | Theme             | Scope                                                    |
| ------- | ----------------- | -------------------------------------------------------- |
| v0.1    | Service Layer     | Clean Architecture foundation, CRUD APIs                 |
| v0.2    | File Storage      | Storage abstraction, upload pipeline                     |
| v0.3    | Authentication    | JWT security model                                       |
| v0.4    | Worker Processing | Job execution and background processing                  |
| v0.5    | GDAL Integration  | Dataset conversion workflows                             |
| v0.6    | Spatial Platform  | PostGIS integration, spatial querying and GeoJSON output |
| v1.0    | MVP               | End-to-end geospatial processing platform                |

---

# Running Locally

Prerequisites:

* .NET 10 SDK
* Docker
* PostgreSQL/PostGIS
* GDAL (ogr2ogr available on PATH)

```bash
docker compose up -d

dotnet run --project GeoPortal.Api

dotnet run --project GeoPortal.Worker
```

Additional setup instructions, Docker Compose configuration and database migrations will be documented as the platform evolves.

---

# Technology Stack

* .NET 10
* ASP.NET Core
* Entity Framework Core
* PostgreSQL
* PostGIS
* NetTopologySuite
* GDAL
* Docker
* JWT Authentication
* AWS (planned deployment target)

---

# Project Status

This repository is under active development and documents the architecture, implementation decisions, and evolution of a modern geospatial processing platform built with .NET, PostgreSQL, PostGIS, and GDAL.
