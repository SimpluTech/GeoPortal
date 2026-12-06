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
| GeoPortal.Api | HTTP routes, model binding and dependency registration. Controllers call scoped customer, project, upload and job services. |
| GeoPortal.Worker | Hosted heartbeat. Startup registers the shared storage adapter and the hosted heartbeat. |
| GeoPortal.Web | Interactive server Blazor shell and sample pages. |

The integration test project references the API and Worker hosts. It uses the Worker reference to exercise scoped orchestration and a test-only child process.

Infrastructure services use EF Core with Npgsql and NetTopologySuite. Requests pass cancellation to the asynchronous service and database operations. The upload flow checks cancellation before issuing a commit that must run independently of the request token. The development database is PostgreSQL 18 with PostGIS 3.7. EF migrations are applied explicitly. Worker defaults to its heartbeat. Customer has many projects and licences. Project has many uploaded files, and UploadedFile has many conversion jobs. Relationships use required foreign keys with indexes and cascading deletes. Physical files are outside the database. The API stages bytes under an absolute shared root, promotes the verified file and persists a portable relative key. The storage contract supports save, existence checks and cleanup. API failures use ProblemDetails. The [API compatibility notes](api-compatibility.md) describe retired mutation routes. See the [context](../../GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs) and [upload service](../../GeoPortal.Infrastructure/Services/UploadedFileService.cs).

The [M2.2 migration](../milestones/M2.2-queue-schema-and-atomic-claims.md) adds queue metadata and partial indexes. A scoped [Infrastructure claim adapter](../../GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs) can atomically claim and confirm an eligible job in isolation. The [M2.3 lifecycle adapter and scoped orchestration](../milestones/M2.3-lease-renewal-retries-and-recovery.md) implement renewal, retries and recovery in isolated tests. The [M2.4 development manifest](../milestones/M2.4-managed-input-and-result-publication.md) opens managed input, produces a private JSON placeholder, and publishes its pointer through fenced completion. Activation is restricted to isolated synthetic processing. [M2.5](../milestones/M2.5-end-to-end-verification-and-debugging.md) verifies the released HTTP contract through the manifest Worker. Managed reads pin and verify regular Linux files, and manifest completion requires an attempt-owned output. The [debugger walkthrough](../runbooks/background-processing-debugger-walkthrough.md) uses a dedicated synthetic database and storage. Actual GIS conversion and public downloads remain future work.

## Approved target architecture

The diagram describes runtime relationships after the relevant milestones. The v0.4 local candidate implements opt-in synthetic manifest processing. Deployment, GIS conversion and product Web integration remain future work.

```mermaid
flowchart LR
    Api["API · validation and persistence"] --> Data["EF Core and Npgsql"]
    Worker["Dedicated Worker · execution from v0.4"] --> Data
    Api --> Storage["Shared configurable local storage"]
    Worker --> Storage
    Data --> Pg["PostgreSQL 18 and PostGIS 3.7"]
```

API handles request validation, metadata and job submission. The enabled Worker claims jobs and processes synthetic manifests independently. Attempts can overlap after expiry. PostgreSQL fencing protects the durable state transition and private pointer. Keep PostgreSQL, NetTopologySuite and future GDAL adapter details at the infrastructure boundary. Define job transitions, cancellation, recovery and output contracts before enabling execution. Choose spatial types, SRIDs and indexes to match approved spatial use cases.

WSL development uses a GeoPortal-owned Compose database, loopback bindings and synthetic data. Future deployment targets AWS Linux. Deployment topology and managed services remain pending. See the [accepted decisions](../decisions/README.md).
