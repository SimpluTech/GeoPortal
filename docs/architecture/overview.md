# Architecture overview

## Current architecture

Arrows show direct project references declared in the six project files. API and Worker each reference Application, Infrastructure and Domain directly. They also reach Domain transitively through Application and Infrastructure. Domain and Web declare no project references. Web currently serves Blazor template pages without a GeoPortal API client.

```mermaid
flowchart LR
    Web["Web · standalone Blazor template"]
    Api["API · HTTP endpoints"] --> Application
    Api --> Infrastructure
    Api --> Domain
    Worker["Worker · heartbeat"] --> Infrastructure
    Worker --> Application
    Worker --> Domain
    Infrastructure --> Application
    Infrastructure --> Domain
    Application --> Domain
```

| Project | Responsibility |
|---|---|
| GeoPortal.Domain | Entities, relationships expressed through navigation properties, and statuses. |
| GeoPortal.Application | Service contracts, DTOs and storage options. |
| GeoPortal.Infrastructure | EF Core context and migrations, service implementations and local storage adapter. |
| GeoPortal.Api | HTTP routes, model binding and dependency registration. Customer and job controllers access the context directly. |
| GeoPortal.Worker | Hosted heartbeat. Its project references Infrastructure; startup currently wires only the hosted service. |
| GeoPortal.Web | Interactive server Blazor shell and sample pages. |

The API uses EF Core with Npgsql and NetTopologySuite. The development database is PostgreSQL 18 with PostGIS 3.7. EF migrations are applied explicitly. Worker still runs only its heartbeat. Customer has many projects and licences. Project has many uploaded files, and UploadedFile has many conversion jobs. Relationships use required foreign keys with indexes and cascading deletes. Physical files are outside the database. The API writes bytes under a relative uploads root, then saves metadata. The storage contract currently supports saving only. See the [context](../../GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs) and [upload service](../../GeoPortal.Infrastructure/Services/UploadedFileService.cs).

## Approved target architecture

The diagram describes runtime relationships after the relevant milestones. Job execution remains a v0.4 feature and deployment and product Web integration are later work.

```mermaid
flowchart LR
    Api["API · validation and persistence"] --> Data["EF Core and Npgsql"]
    Worker["Dedicated Worker · execution from v0.4"] --> Data
    Api --> Storage["Shared configurable local storage"]
    Worker --> Storage
    Data --> Pg["PostgreSQL 18 and PostGIS 3.7"]
```

API handles request validation, metadata and job submission. Worker will claim and execute jobs independently when processing is implemented. Keep PostgreSQL, NetTopologySuite and future GDAL adapter details at the infrastructure boundary. Define job transitions, cancellation, recovery and output contracts before enabling execution. Choose spatial types, SRIDs and indexes to match approved spatial use cases.

WSL development uses a GeoPortal-owned Compose database, loopback bindings and synthetic data. Future deployment targets AWS Linux. Deployment topology and managed services remain pending. See the [accepted decisions](../decisions/README.md).
