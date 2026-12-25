# Architecture overview

## Current architecture

Arrows show direct project references declared in the six project files. API and Worker each reference Application, Infrastructure and Domain directly. They also reach Domain transitively through Application and Infrastructure. Domain has no project references. Web references Application and Infrastructure for validation.

```mermaid
flowchart LR
    Web["Web · restricted validation pilot"] --> Application
    Web --> Infrastructure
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
| GeoPortal.Web | Development Razor shell and restricted pilot validation host. |

The integration test project references the API, Web and Worker hosts. It uses the Worker reference to exercise scoped orchestration and a test-only child process.

Infrastructure services use EF Core with Npgsql and NetTopologySuite. Requests pass cancellation to the asynchronous service and database operations. The upload flow checks cancellation before issuing a commit that must run independently of the request token. The development database is PostgreSQL 18 with PostGIS 3.7. EF migrations are applied explicitly. Worker defaults to its heartbeat. Customer has many projects and licences. Project has many uploaded files, and UploadedFile has many conversion jobs. Relationships use required foreign keys with indexes and cascading deletes. Physical files are outside the database. The API stages bytes under an absolute shared root, promotes the verified file and persists a portable relative key. The storage contract supports save, existence checks and cleanup. API failures use ProblemDetails. The [API compatibility notes](api-compatibility.md) describe retired mutation routes. See the [context](../../GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs) and [upload service](../../GeoPortal.Infrastructure/Services/UploadedFileService.cs).

The [M2.2 migration](../milestones/M2.2-queue-schema-and-atomic-claims.md) adds queue metadata and partial indexes. A scoped [Infrastructure claim adapter](../../GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs) can atomically claim and confirm an eligible job in isolation. The [M2.3 lifecycle adapter and scoped orchestration](../milestones/M2.3-lease-renewal-retries-and-recovery.md) implement renewal, retries and recovery in isolated tests. The [M2.4 development manifest](../milestones/M2.4-managed-input-and-result-publication.md) opens managed input, produces a private JSON placeholder, and publishes its pointer through fenced completion. Activation is restricted to isolated synthetic processing. [M2.5](../milestones/M2.5-end-to-end-verification-and-debugging.md) verifies the released HTTP contract through the manifest Worker. Managed reads pin and verify regular Linux files, and manifest completion requires an attempt-owned output. The [debugger walkthrough](../runbooks/background-processing-debugger-walkthrough.md) uses a dedicated synthetic database and storage. Actual GIS conversion and public downloads remain future work.

## Approved target architecture

The diagram describes runtime relationships after the relevant milestones. The v0.4 prerelease implements opt-in synthetic manifest processing. Deployment and GIS conversion remain future work.

```mermaid
flowchart LR
    Api["API · validation and persistence"] --> Data["EF Core and Npgsql"]
    Worker["Dedicated Worker · execution from v0.4"] --> Data
    Api --> Storage["Shared configurable local storage"]
    Worker --> Storage
    Data --> Pg["PostgreSQL 18 and PostGIS 3.7"]
```

API handles request validation, metadata and job submission. The enabled Worker claims jobs and processes synthetic manifests independently. Attempts can overlap after expiry. PostgreSQL fencing protects the durable state transition and private pointer. Keep PostgreSQL, NetTopologySuite and future GDAL adapter details at the infrastructure boundary. Define job transitions, cancellation, recovery and output contracts before enabling execution. Choose spatial types, SRIDs and indexes to match approved spatial use cases.

WSL development uses a GeoPortal-owned Compose database, loopback bindings and synthetic data. The owner verified Web on Lightsail as an infrastructure proof. Customer deployment topology and managed services remain undecided. See the [accepted decisions](../decisions/README.md).

## Planned v0.5 architecture

The [GeoJSON to GeoPackage proposal](geojson-geopackage-proposal.md) describes an earlier proposed conversion and identifies the Worker, queue and storage changes that would require separate approval. The released manifest remains the only processor. The [M3.3B0 review](../milestones/M3.3b0-toolchain-verification.md) records the isolated execution prerequisites for the approved GDAL image. The owner selected a temporary [AWS EC2 qualification lab](../milestones/M3.3c1-aws-native-lab.md). The [lab reconciliation](../milestones/M3.3c2-aws-lab-reconciliation.md) records the reported manual deployment and unresolved verification. The [M3.4A standalone attempt](../milestones/M3.4a-local-conversion-orchestration.md) validates input and exercises an injected executor in tests. The [M3.4B topology profile](../milestones/M3.4b-standalone-2d-topology-validation.md) checks the same structurally accepted document through an Application port backed by NetTopologySuite, then passes the original bytes to the synthetic executor. The [M3.4C private staging and verification ports](../milestones/M3.4c-geopackage-verification-private-staging.md) use a dedicated Linux directory and read-only SQLite in Infrastructure. The [M3.4D handoff](../milestones/M3.4d-synthetic-handoff-fidelity.md) selects the strict conversion profile, validates topology and supplies original bytes to a fixture executor. Application bounds the output and awaits staging. Infrastructure compares the single layer with the retained document on the same read-only connection after structural verification. The verified synthetic file is discarded when the standalone operation ends. Deployment of native conversion and qualification of its runtime remain pending.

### Local synthetic transfer and proposed native boundary

[M3.4F](../milestones/M3.4f-closed-synthetic-transfer.md) implements a standalone Application transfer contract. Infrastructure checks the producer’s fixture identity, streams from a pinned descriptor into private staging and independently compares the closed copy’s count and SHA-256. M3.4C checks structure and M3.4D checks fidelity when input is supplied. The staging service deletes the copy. The producer owns the original and asserts writer closure.

The [M3.4G Application supervisor](../milestones/M3.4g-minimal-synthetic-supervisor.md) accepts one trusted closure per generation and awaits the existing transfer. Cancellation rejects late matches. Uncertain cleanup quarantines the attempt. State exists only in memory.

### Local GeoJSON validation

The [Check GeoJSON page](../milestones/M3.5a-geojson-validation-feature.md) sends a raw file directly from the browser to the Development-only API. The Application service calls the Infrastructure strict structure reader and XY topology validator on one bounded document. The browser displays the findings and downloads the same JSON response. No project, storage operation, conversion job or Worker participates. Both Development hosts remain unauthenticated and restricted to local demonstration.

[M3.5C](../milestones/M3.5c-aws-oidc-pilot-preparation.md) requires a persistent Data Protection directory and a separate RSA wrapping certificate for non-Development Web. The proposed Linux relay preserves end-to-end TLS. The owner reports successful v0.5 Lightsail deployment and production verification for Web. The instance is retained stopped. This was an infrastructure proof only. External client access and live guest acceptance remain unverified.

The [M3.5B pilot](../milestones/M3.5b-restricted-client-pilot.md) runs only Web behind TLS pass-through. In non-Development environments Web composes Application and Infrastructure for the same validation use case without the general API host. The page and route require a protected session for an invited OpenID Connect subject. The raw POST additionally requires an antiforgery token. The proof covered Web only.

The [M3.4E design](../milestones/M3.4e-closed-writer-transfer-design.md) separates native supervision from verification. A future host supervisor would confirm that the entire workload has stopped and remove all write access to exclusive scratch. A broker would then copy one pinned regular file into service-owned staging under a separate 64 MiB ceiling. Structural checks and fidelity would inspect the same private copy. The existing synthetic stage deletes its file. Retaining verified bytes and publishing through a live claim require separate approval.

## [M4.1 job classification](../milestones/M4.1-dxf-job-contract.md)

Domain selects the job kind and bounds GeoJSON input. Infrastructure checks managed bytes and persists the discriminator. The API reports eligibility errors. By default only SyntheticManifest rows enter the existing Worker. GeoJsonDxfDegreesV1 reserves angular XY coordinates and stays Pending unless the Development Worker opts in. [M4.2](../milestones/M4.2-safe-worker-execution.md) then routes it by kind to a processor that reopens the managed bytes, applies the v0.5 checks and ends the job Failed without output.
