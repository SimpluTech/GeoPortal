# GeoPortal

GeoPortal is a geospatial data processing platform being built with .NET 10, Clean Architecture, background processing, and a staged path toward GDAL and PostGIS integration.

The goal is to provide a platform where users can upload spatial datasets such as GeoJSON, Shapefiles, and GeoPackages, process them asynchronously, and expose the resulting data through a modern API.

The current implementation uses SQL Server for the early development phase. PostgreSQL/PostGIS is planned as the long-term spatial platform once spatial querying and dataset storage become core requirements.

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

# Current Status

**Status:** Active Development

Current milestone: **v0.3 – Upload Pipeline**

Implemented so far:

- Clean Architecture solution structure
- Domain-driven project separation
- Dependency Injection wiring
- CRUD APIs for Customers, Projects, Files and Jobs
- Service-layer architecture
- SQL Server persistence using Entity Framework Core
- File storage abstraction
- Local file storage implementation
- Multipart file upload endpoint
- Physical file persistence
- File metadata persistence
- Swagger/OpenAPI documentation

Current feature status:

| Feature | Status |
|----------|----------|
| Solution Structure | ✅ Complete |
| Service Layer | ✅ Complete |
| CRUD APIs | ✅ Complete |
| SQL Server Persistence | ✅ Complete |
| Local File Storage | ✅ Complete |
| File Upload Pipeline | ✅ Complete |
| Background Worker | 🚧 Next |
| JWT Authentication | Planned |
| GeoJSON Processing | Planned |
| GDAL Integration | Planned |
| PostgreSQL/PostGIS | Planned |
| AWS S3 Storage | Planned |

---

# Current Architecture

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
    +-- SQL Server
    +-- Local File Storage

GeoPortal.Worker
    |
    +-- Background Processing (planned)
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

The Application layer defines contracts, DTOs and service interfaces.

Infrastructure implements those contracts and is registered through Dependency Injection.

This allows business logic to remain independent from database implementations, file storage providers, cloud services, and GIS processing engines.

---

# Solution Structure

```text
GeoPortal.Api            HTTP API endpoints
GeoPortal.Application    DTOs, interfaces and application services
GeoPortal.Domain         Entities, enums and domain models
GeoPortal.Infrastructure EF Core, storage and external integrations
GeoPortal.Worker         Background processing services
GeoPortal.Web            User interface
```

---

# Implemented Features

## Customer Management

Supports CRUD operations for customer records.

## Project Management

Supports CRUD operations for projects linked to customers.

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
uploads/
└── {projectId}/
    └── {generated-file-name}
```

---

# Architecture Decisions

## SQL Server First, PostGIS Later

### Decision

Use SQL Server during the early development phase and introduce PostgreSQL/PostGIS once spatial querying becomes a core requirement.

### Why

Current priorities are:

- Application architecture
- Upload workflows
- Worker processing
- Job management

SQL Server provides a simple and familiar platform for delivering these capabilities before introducing spatial database complexity.

### Trade-off

A future migration will be required when PostGIS is introduced.

---

## Storage Abstraction

### Decision

Abstract storage from the beginning.

Current implementation:

- LocalFileStorageService

Future implementation:

- S3FileStorageService

### Why

Storage is a core platform concern.

Introducing the abstraction early avoids major refactoring when cloud storage is added.

---

## Dedicated Worker Process

### Decision

Use a separate worker process rather than processing files directly inside the API.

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

Execute GDAL tools through external processes rather than directly through native bindings.

### Why

Benefits include:

- Simpler deployment
- Better crash isolation
- Easier containerisation
- Greater operational stability

Future processing services will leverage:

- ogr2ogr
- gdal_translate
- gdalwarp

---

## Authentication

### Decision

JWT authentication will be introduced early in the roadmap.

### Why

Authentication impacts:

- API design
- Data ownership
- Multi-tenancy
- Authorisation

Adding it before the platform grows significantly reduces future rework.

---

# Roadmap

| Version | Theme | Scope |
|----------|--------|--------|
| v0.1 | Service Layer | Clean Architecture foundation and CRUD APIs |
| v0.2 | File Storage | Storage abstraction and local file storage |
| v0.3 | Upload Pipeline | Multipart uploads and metadata persistence |
| v0.4 | Worker Processing | Background jobs and processing lifecycle |
| v0.5 | GeoJSON Processing | Validation and dataset inspection |
| v0.6 | GDAL Integration | Dataset conversion workflows |
| v0.7 | Authentication | JWT authentication and user ownership |
| v0.8 | PostGIS Platform | Spatial storage and querying |
| v1.0 | MVP | End-to-end geospatial processing platform |

---

# Next Milestone (v0.4)

The next milestone introduces background processing.

Planned workflow:

```text
Upload File
    |
    v
Create Processing Job
    |
    v
Worker Picks Job
    |
    v
Processing
    |
    +--> Completed
    |
    +--> Failed
```

This provides the foundation for:

- GeoJSON validation
- Shapefile imports
- GDAL conversion
- Raster processing
- Queue-based processing
- Future AWS integrations

---

# Running Locally

## Prerequisites

- .NET 10 SDK
- SQL Server or LocalDB
- Visual Studio 2026 or compatible IDE

## Run API

```bash
dotnet run --project GeoPortal.Api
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
- SQL Server
- Clean Architecture
- Swagger / OpenAPI
- Local File Storage

## Planned

- JWT Authentication
- Background Workers
- GDAL
- PostgreSQL
- PostGIS
- NetTopologySuite
- Docker
- Amazon S3
- AWS Services

---

# Releases

| Version | Description |
|-----------|-------------|
| v0.1 | Service Layer Foundation |
| v0.2 | File Storage Abstraction |
| v0.3 | Upload Pipeline |

---

# Project Status

This repository is under active development and documents the architecture, implementation decisions, and evolution of a modern geospatial processing platform built with .NET, Clean Architecture, background processing, and open-source GIS technologies.
