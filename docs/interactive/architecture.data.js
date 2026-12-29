// Generated from architecture.json by sync-data.mjs.
window.geoPortalKnowledge = {
  "meta": {
    "release": "v0.4",
    "current": "v0.6 · M4.1 registration and M4.2 safe Worker execution, no conversion",
    "updated": "2026-12-17",
    "repository": "https://github.com/SimpluTech/GeoPortal",
    "releaseUrl": "https://github.com/SimpluTech/GeoPortal/releases/tag/v0.4",
    "ci": "https://github.com/SimpluTech/GeoPortal/actions/runs/47697792300",
    "commit": "de1d365657d011fe21b806921e9512b1cae7d724",
    "build": "Hosted master CI: eight projects, zero build warnings or errors; transitive audit passed.",
    "unit": 50,
    "integration": 71,
    "limitations": [
      "Default Worker emits a heartbeat. The isolated development manifest requires an explicit synthetic-data opt-in. GIS conversion and public downloads remain planned.",
      "Development endpoints lack authentication and must stay on loopback.",
      "PostGIS is installed; the model has no spatial columns or spatial processing.",
      "Storage and database commits require compensation or reconciliation on failure.",
      "The owner completed a scoped v0.4 debugger walkthrough. Real conversion and QGIS verification are planned.",
      "Conversion registration verifies size and managed path. It does not verify same-size content integrity.",
      "Missing, invalid or unavailable managed storage still yields 409 at job registration. A probe cannot reliably separate every root outage from missing bytes."
    ]
  },
  "components": [
    {
      "id": "domain",
      "title": "GeoPortal.Domain",
      "purpose": "Entities, common identifiers and status enums",
      "classes": "BaseEntity; Customer; Project; UploadedFile; ConversionJob; Licence",
      "di": "No container registrations.",
      "implemented": "Job kind, supported pairs and 16 MiB GeoJSON eligibility alongside the existing entities.",
      "limitations": "No execution state machine or spatial properties.",
      "planned": "Retain domain boundaries.",
      "sources": [
        "GeoPortal.Domain/GeoPortal.Domain.csproj",
        "GeoPortal.Domain/Common/BaseEntity.cs",
        "GeoPortal.Domain/Entities/ConversionJob.cs",
        "GeoPortal.Domain/ConversionPolicy.cs",
        "GeoPortal.Domain/Enums/ConversionJobKind.cs"
      ],
      "dependencies": []
    },
    {
      "id": "application",
      "title": "GeoPortal.Application",
      "purpose": "Use-case contracts, DTOs and upload policy",
      "classes": "ICustomerService; IProjectService; IUploadedFileService; IConversionJobService; IFileStorageService; UploadOptions",
      "di": "Contracts are bound by hosts.",
      "implemented": "Defines request and response shapes, including the customer compatibility DTO, cancellation-aware contracts and upload policy. Immutable Worker-facing claim contract.",
      "limitations": "Genuine DXF processing is pending.",
      "planned": "Keep processing contracts scoped to approved v0.4 use cases.",
      "sources": [
        "GeoPortal.Application/GeoPortal.Application.csproj",
        "GeoPortal.Application/Interfaces/IFileStorageService.cs",
        "GeoPortal.Application/Options/StorageOptions.cs",
        "GeoPortal.Application/Interfaces/ICustomerService.cs",
        "GeoPortal.Application/Dtos/Customers/CustomerResponseDto.cs",
        "GeoPortal.Application/Interfaces/IConversionJobClaimer.cs",
        "GeoPortal.Application/Dtos/ConversionJobs/ConversionJobClaim.cs",
        "GeoPortal.Application/Interfaces/IConversionJobLifecycle.cs"
      ],
      "dependencies": [
        "domain"
      ]
    },
    {
      "id": "infrastructure",
      "title": "GeoPortal.Infrastructure",
      "purpose": "EF Core persistence, use-case services and local storage",
      "classes": "GeoPortalDbContext; CustomerService; ProjectService; UploadedFileService; ConversionJobService; LocalFileStorageService; PostgresJobClaimer",
      "di": "Database and storage extension methods; API registers use-case services scoped.",
      "implemented": "Cancellable queries and writes, explicit migration, managed relative keys and compensation. Atomic claim persistence and lease metadata are implemented for isolated testing. Applies guarded renewal, retry, terminal transitions and expiry recovery. Opens managed input, places private JSON and atomically publishes a guarded result pointer.",
      "limitations": "The synthetic Worker can only claim kind 0. The input probe checks availability and size.",
      "planned": "Real GIS conversion and public outputs remain outside M2.4.",
      "sources": [
        "GeoPortal.Infrastructure/GeoPortal.Infrastructure.csproj",
        "GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs",
        "GeoPortal.Infrastructure/Data/DatabaseRegistration.cs",
        "GeoPortal.Infrastructure/Storage/StorageRegistration.cs",
        "GeoPortal.Infrastructure/Storage/LocalFileStorageService.cs",
        "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
        "GeoPortal.Infrastructure/Services/ProjectService.cs",
        "GeoPortal.Infrastructure/Services/ConversionJobService.cs",
        "GeoPortal.Infrastructure/Services/CustomerService.cs",
        "GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs",
        "GeoPortal.Infrastructure/Migrations/20261205144357_ConversionJobQueueClaims.cs",
        "GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs",
        "GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs"
      ],
      "dependencies": [
        "application",
        "domain"
      ]
    },
    {
      "id": "api",
      "title": "GeoPortal.Api",
      "purpose": "REST controllers and composition root",
      "classes": "CustomersController; ProjectsController; UploadedFilesController; ConversionJobsController; ApiErrors",
      "di": "Registers scoped customer, project, upload and job services, storage, DbContext, controllers and ProblemDetails.",
      "implemented": "Customer and project creation, physical upload, reads and job registration. Active actions pass request cancellation.",
      "limitations": "Unauthenticated local API. Job registration returns the same 409 for missing or unavailable managed bytes.",
      "planned": "Authentication and authorisation are future roadmap work.",
      "sources": [
        "GeoPortal.Api/GeoPortal.Api.csproj",
        "GeoPortal.Api/Program.cs",
        "GeoPortal.Api/Errors/ApiErrors.cs",
        "GeoPortal.Api/Controllers/CustomersController.cs"
      ],
      "dependencies": [
        "application",
        "domain",
        "infrastructure"
      ]
    },
    {
      "id": "worker",
      "title": "GeoPortal.Worker",
      "purpose": "Separate hosted process",
      "classes": "Worker; IFileStorageService; QueueWorker (opt-in)",
      "di": "Registers shared storage and AddHostedService<Worker>.",
      "implemented": "Heartbeat or opt-in synthetic manifests. Genuine jobs stay Pending unless the Worker explicitly opts in, then end Failed without output.",
      "limitations": "Development opt-in and isolated database required. No GIS conversion or public download.",
      "planned": "Compatibility walkthrough and operational release verification.",
      "sources": [
        "GeoPortal.Worker/GeoPortal.Worker.csproj",
        "GeoPortal.Worker/Program.cs",
        "GeoPortal.Worker/Worker.cs",
        "GeoPortal.Worker/QueueWorker.cs",
        "docs/runbooks/worker-operations.md",
        "GeoPortal.Worker/DevelopmentManifestActivation.cs",
        "GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs"
      ],
      "dependencies": [
        "application",
        "domain",
        "infrastructure"
      ]
    },
    {
      "id": "web",
      "title": "GeoPortal.Web",
      "purpose": "Blazor web host",
      "classes": "App; Razor components",
      "di": "Interactive server Razor components.",
      "implemented": "Development check page and non-Development OpenID Connect pilot with same-origin validation.",
      "limitations": "External guest acceptance pending.",
      "planned": "Restricted client acceptance.",
      "sources": [
        "GeoPortal.Web/GeoPortal.Web.csproj",
        "GeoPortal.Web/Program.cs",
        "GeoPortal.Web/Pilot.cs"
      ],
      "dependencies": [
        "application",
        "infrastructure"
      ]
    },
    {
      "id": "unit",
      "title": "GeoPortal.UnitTests",
      "purpose": "Docker-independent unit coverage",
      "classes": "UploadPolicyTests; LocalFileStorageTests; DatabaseAvailabilityTests",
      "di": "Direct construction and in-memory configuration in tests.",
      "implemented": "Rules, keys, streams, cleanup and exception classification.",
      "limitations": "No real PostgreSQL or Kestrel boundary.",
      "planned": "Regression coverage for changed rules where needed.",
      "sources": [
        "tests/GeoPortal.UnitTests/GeoPortal.UnitTests.csproj",
        "tests/GeoPortal.UnitTests/UploadPolicyTests.cs",
        "tests/GeoPortal.UnitTests/LocalFileStorageTests.cs",
        "tests/GeoPortal.UnitTests/DatabaseAvailabilityTests.cs",
        "tests/GeoPortal.UnitTests/ConversionPolicyTests.cs"
      ],
      "dependencies": [
        "infrastructure"
      ]
    },
    {
      "id": "integration",
      "title": "GeoPortal.IntegrationTests",
      "purpose": "Real PostgreSQL/PostGIS and in-process HTTP",
      "classes": "DatabaseFixture; ApiContractTests; DatabaseIntegrationTests; UploadRecoveryTests",
      "di": "WebApplicationFactory overrides resolved database, storage and test services.",
      "implemented": "Isolated database and storage, migration, customer wire compatibility, cancellation and failure injection. Two Generic Hosts, test child termination and disposable database interruption also exercise the queue.",
      "limitations": "TestServer does not cover all Kestrel wire behaviour or real ambiguous commits.",
      "planned": "Preserve isolation; add targeted compatibility and cancellation coverage.",
      "sources": [
        "tests/GeoPortal.IntegrationTests/GeoPortal.IntegrationTests.csproj",
        "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs",
        "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
        "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
        "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs",
        "tests/GeoPortal.IntegrationTests/RequestCancellationTests.cs",
        "tests/GeoPortal.IntegrationTests/QueueWorkerTests.cs",
        "tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs",
        "tests/GeoPortal.IntegrationTests/DxfRegistrationTests.cs"
      ],
      "dependencies": [
        "api",
        "worker",
        "web"
      ]
    },
    {
      "id": "client",
      "title": "HTTP client",
      "purpose": "Sends development requests, including multipart upload.",
      "sources": [
        "GeoPortal.Api/Controllers/UploadedFilesController.cs"
      ]
    },
    {
      "id": "errors",
      "title": "API error handling",
      "purpose": "Request limits, model validation, redacted ProblemDetails and database unavailability.",
      "sources": [
        "GeoPortal.Api/Errors/ApiErrors.cs"
      ]
    },
    {
      "id": "services",
      "title": "Use-case services",
      "purpose": "Scoped CustomerService, ProjectService, UploadedFileService and ConversionJobService. Each forwards request cancellation into EF Core.",
      "sources": [
        "GeoPortal.Infrastructure/Services/CustomerService.cs",
        "GeoPortal.Infrastructure/Services/ProjectService.cs",
        "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
        "GeoPortal.Infrastructure/Services/ConversionJobService.cs"
      ]
    },
    {
      "id": "ef",
      "title": "EF Core",
      "purpose": "DbContext, Npgsql and NTS provider configuration.",
      "sources": [
        "GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs",
        "GeoPortal.Infrastructure/Data/DatabaseRegistration.cs"
      ]
    },
    {
      "id": "postgres",
      "title": "PostgreSQL + PostGIS",
      "purpose": "Development container bound to loopback; migrations enable PostGIS.",
      "sources": [
        "compose.yaml",
        "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs"
      ]
    },
    {
      "id": "storage",
      "title": "Managed file storage",
      "purpose": "Configurable absolute root, staged files and relative keys. The job input probe collapses missing, invalid and unavailable inputs into the same boolean result. Private attempt results are separate from uploaded inputs.",
      "sources": [
        "GeoPortal.Infrastructure/Storage/LocalFileStorageService.cs",
        "GeoPortal.Infrastructure/Storage/StorageRegistration.cs",
        "GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs",
        "GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs"
      ]
    },
    {
      "id": "fixture",
      "title": "Isolated test fixture",
      "purpose": "Testcontainers instance, database per case and temporary file roots.",
      "sources": [
        "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs"
      ]
    },
    {
      "id": "ci",
      "title": "Hosted verification",
      "purpose": "Build, both suites, audit and test evidence on GitHub Actions.",
      "sources": [
        ".github/workflows/verification.yml",
        "scripts/verify.sh"
      ]
    },
    {
      "id": "wsl",
      "title": "WSL2 development",
      "purpose": "Ubuntu 24.04 and the repository .NET SDK policy.",
      "sources": [
        "global.json",
        "docs/runbooks/development-environment.md"
      ]
    },
    {
      "id": "target",
      "title": "AWS Linux target",
      "purpose": "The owner verified the Web infrastructure proof on Lightsail. Customer deployment controls remain pending.",
      "sources": [
        "docs/decisions/ADR-014-aws-linux-deployment.md"
      ]
    },
    {
      "id": "claim",
      "title": "PostgreSQL job claim",
      "purpose": "PostgreSQL claims and fenced lifecycle operations, including exact result pointer reconciliation.",
      "sources": [
        "GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs",
        "GeoPortal.Application/Interfaces/IConversionJobClaimer.cs",
        "GeoPortal.Application/Dtos/ConversionJobs/ConversionJobClaim.cs",
        "docs/milestones/M2.2-queue-schema-and-atomic-claims.md",
        "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
        "tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs"
      ]
    },
    {
      "id": "gdal",
      "title": "Future conversion engine",
      "purpose": "GDAL integration is deferred beyond v0.4.",
      "sources": [
        "docs/decisions/ADR-015-gdal-integration.md"
      ]
    }
  ],
  "diagrams": [
    {
      "id": "solution",
      "title": "Solution structure",
      "kind": "Compile time",
      "description": "Arrows point from a project to each direct ProjectReference. Indirect dependencies are reached through intermediate nodes.",
      "nodes": [
        "web",
        "unit",
        "integration",
        "worker",
        "api",
        "infrastructure",
        "application",
        "domain"
      ],
      "edges": [
        [
          "application",
          "domain"
        ],
        [
          "infrastructure",
          "application"
        ],
        [
          "infrastructure",
          "domain"
        ],
        [
          "api",
          "application"
        ],
        [
          "api",
          "domain"
        ],
        [
          "api",
          "infrastructure"
        ],
        [
          "worker",
          "application"
        ],
        [
          "worker",
          "domain"
        ],
        [
          "worker",
          "infrastructure"
        ],
        [
          "unit",
          "infrastructure"
        ],
        [
          "integration",
          "api"
        ],
        [
          "integration",
          "worker"
        ],
        [
          "web",
          "application"
        ],
        [
          "web",
          "infrastructure"
        ],
        [
          "integration",
          "web"
        ]
      ]
    },
    {
      "id": "boundaries",
      "title": "Clean Architecture boundaries",
      "kind": "Conceptual · current",
      "description": "Hosts compose adapters. Controllers delegate to scoped services through Application contracts. Infrastructure services own EF Core access.",
      "nodes": [
        "web",
        "worker",
        "api",
        "infrastructure",
        "application",
        "domain"
      ],
      "edges": [
        [
          "api",
          "infrastructure"
        ],
        [
          "worker",
          "infrastructure"
        ],
        [
          "infrastructure",
          "application"
        ],
        [
          "application",
          "domain"
        ],
        [
          "infrastructure",
          "domain"
        ]
      ]
    },
    {
      "id": "requests",
      "title": "API request processing",
      "kind": "Runtime · current",
      "description": "Requests pass size and model checks. Controllers pass the request token to a scoped service, which forwards it to EF Core. API errors shape safe client responses.",
      "nodes": [
        "client",
        "errors",
        "api",
        "services",
        "ef"
      ],
      "edges": [
        [
          "client",
          "errors"
        ],
        [
          "errors",
          "api"
        ],
        [
          "api",
          "services"
        ],
        [
          "services",
          "ef"
        ]
      ]
    },
    {
      "id": "service-map",
      "title": "Application and infrastructure services",
      "kind": "Runtime · current",
      "description": "MVC resolves registered service implementations. The upload and job services use storage.",
      "nodes": [
        "api",
        "services",
        "ef",
        "storage"
      ],
      "edges": [
        [
          "api",
          "services"
        ],
        [
          "services",
          "ef"
        ],
        [
          "services",
          "storage"
        ]
      ]
    },
    {
      "id": "persistence",
      "title": "Database persistence",
      "kind": "Runtime · current",
      "description": "API calls scoped services, which access PostgreSQL through EF Core and Npgsql. Schema migration is explicit. The isolated claim adapter uses an EF transaction with parameterised PostgreSQL SQL. The same isolated queue adapter supports renewal, retry and expiry sweeps.",
      "nodes": [
        "api",
        "services",
        "ef",
        "postgres",
        "claim"
      ],
      "edges": [
        [
          "api",
          "services"
        ],
        [
          "services",
          "ef"
        ],
        [
          "ef",
          "postgres"
        ],
        [
          "claim",
          "ef"
        ]
      ]
    },
    {
      "id": "file-storage",
      "title": "File storage",
      "kind": "Runtime · current",
      "description": "API upload persists bytes and metadata. Worker only registers the shared storage adapter.",
      "nodes": [
        "api",
        "services",
        "storage",
        "ef",
        "worker"
      ],
      "edges": [
        [
          "api",
          "services"
        ],
        [
          "services",
          "storage"
        ],
        [
          "services",
          "ef"
        ],
        [
          "worker",
          "storage"
        ]
      ]
    },
    {
      "id": "worker-map",
      "title": "Worker architecture",
      "kind": "Runtime · current",
      "description": "The Generic Host runs a heartbeat service. Storage is registered in the composition root.",
      "nodes": [
        "worker",
        "storage"
      ],
      "edges": [
        [
          "worker",
          "storage"
        ]
      ]
    },
    {
      "id": "testing-map",
      "title": "Testing architecture",
      "kind": "Execution · current",
      "description": "CI runs both suites. Integration tests provision their own PostgreSQL and storage.",
      "nodes": [
        "ci",
        "unit",
        "integration",
        "fixture",
        "api",
        "postgres",
        "storage"
      ],
      "edges": [
        [
          "ci",
          "unit"
        ],
        [
          "ci",
          "integration"
        ],
        [
          "integration",
          "fixture"
        ],
        [
          "fixture",
          "api"
        ],
        [
          "fixture",
          "postgres"
        ],
        [
          "fixture",
          "storage"
        ]
      ]
    },
    {
      "id": "dev",
      "title": "Development infrastructure",
      "kind": "Runtime · current",
      "description": "WSL2 runs the hosts and Docker development database. Developer-configured storage remains local.",
      "nodes": [
        "wsl",
        "api",
        "worker",
        "postgres",
        "storage"
      ],
      "edges": [
        [
          "wsl",
          "api"
        ],
        [
          "wsl",
          "worker"
        ],
        [
          "wsl",
          "postgres"
        ],
        [
          "api",
          "postgres"
        ],
        [
          "api",
          "storage"
        ]
      ]
    },
    {
      "id": "deployment",
      "title": "Future deployment architecture",
      "kind": "Conceptual · planned",
      "description": "The owner reports a successful Web infrastructure proof on Lightsail and a stopped instance. This diagram describes a future customer deployment. No external pilot is established.",
      "nodes": [
        "target",
        "api",
        "worker",
        "claim",
        "postgres",
        "storage",
        "gdal"
      ],
      "edges": [
        [
          "target",
          "api"
        ],
        [
          "target",
          "worker"
        ],
        [
          "worker",
          "claim"
        ],
        [
          "claim",
          "postgres"
        ],
        [
          "api",
          "postgres"
        ],
        [
          "worker",
          "storage"
        ],
        [
          "worker",
          "gdal"
        ]
      ]
    }
  ],
  "flows": [
    {
      "id": "customer-create",
      "title": "Customer creation",
      "status": "Implemented",
      "steps": [
        {
          "title": "Bind customer",
          "component": "api",
          "symbol": "CreateCustomerRequest",
          "input": "Name and email",
          "output": "Validated request; MVC binds the request cancellation token",
          "validation": "Required, 200/254 characters and email format",
          "database": "No database operation.",
          "errors": "400 ProblemDetails",
          "reference": "GeoPortal.Api/Models/CreateCustomerRequest.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Save and respond",
          "component": "infrastructure",
          "symbol": "CustomerService.CreateAsync / CustomersController.Create",
          "input": "Validated request",
          "output": "201 CustomerResponseDto, empty relationship arrays and a Location to the read route",
          "validation": "Trim both fields; IDs and timestamps server-managed",
          "database": "Add Customer and SaveChangesAsync with the request token",
          "errors": "Database middleware maps 503 or 500",
          "reference": "GeoPortal.Infrastructure/Services/CustomerService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        }
      ]
    },
    {
      "id": "project-create",
      "title": "Project creation",
      "status": "Implemented",
      "steps": [
        {
          "title": "Validate project",
          "component": "api",
          "symbol": "ProjectsController.Create",
          "input": "Name, description and customer GUID",
          "output": "Validated CreateProjectDto",
          "validation": "Required name; max 200/2,000; nonempty GUID",
          "database": "No database operation.",
          "errors": "400",
          "reference": "GeoPortal.Api/Controllers/ProjectsController.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Check parent and save",
          "component": "infrastructure",
          "symbol": "ProjectService.CreateAsync",
          "input": "Validated DTO",
          "output": "201 ProjectResponseDto and Location",
          "validation": "Customer must exist",
          "database": "Read customer then save project, using the request token for both operations",
          "errors": "Missing parent 404; DB errors handled centrally",
          "reference": "GeoPortal.Infrastructure/Services/ProjectService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        }
      ]
    },
    {
      "id": "upload",
      "title": "File upload",
      "status": "Implemented",
      "steps": [
        {
          "title": "Accept multipart",
          "component": "api",
          "symbol": "UploadedFilesController.Upload",
          "input": "ProjectId and File",
          "output": "Stream opened with request token passed onward",
          "validation": "Form binding and nonempty file",
          "database": "No database operation.",
          "errors": "400 or 413",
          "reference": "GeoPortal.Api/Controllers/UploadedFilesController.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Store and register",
          "component": "infrastructure",
          "symbol": "UploadedFileService.UploadAsync",
          "input": "Stream, name, size and project ID",
          "output": "201 metadata DTO and Location",
          "validation": "Policy and project lookup before storage",
          "database": "Read project and write UploadedFile in transaction",
          "errors": "404 for missing project; compensation on pre-commit failure",
          "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "validation",
      "title": "Request validation",
      "status": "Implemented",
      "steps": [
        {
          "title": "Limit request",
          "component": "api",
          "symbol": "ApiErrors.HandleAsync",
          "input": "HTTP request",
          "output": "Passed to MVC or rejected",
          "validation": "Content-Length against configured ceiling",
          "database": "No database operation.",
          "errors": "413",
          "reference": "GeoPortal.Api/Errors/ApiErrors.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Validate bound model",
          "component": "api",
          "symbol": "ApiErrors.InvalidModel",
          "input": "Model state",
          "output": "ValidationProblemDetails",
          "validation": "Data annotations or body/form read errors",
          "database": "No database operation.",
          "errors": "400 or 413",
          "reference": "GeoPortal.Api/Errors/ApiErrors.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Validate upload policy",
          "component": "application",
          "symbol": "UploadOptions.ValidateFile",
          "input": "Project GUID, filename, length",
          "output": "Normalised extension",
          "validation": "Reject malformed names, unsupported extensions and invalid sizes",
          "database": "No database operation.",
          "errors": "400, 413, 415",
          "reference": "GeoPortal.Application/Options/StorageOptions.cs",
          "tests": "tests/GeoPortal.UnitTests/UploadPolicyTests.cs"
        }
      ]
    },
    {
      "id": "physical-storage",
      "title": "Physical file storage",
      "status": "Implemented",
      "steps": [
        {
          "title": "Write staging file",
          "component": "infrastructure",
          "symbol": "LocalFileStorageService.SaveAsync",
          "input": "Stream, extension, project ID and expected bytes",
          "output": "Controlled temporary file",
          "validation": "Validate path and enforce actual byte limits",
          "database": "No database operation.",
          "errors": "Cancellation or read failure cleans up staging",
          "reference": "GeoPortal.Infrastructure/Storage/LocalFileStorageService.cs",
          "tests": "tests/GeoPortal.UnitTests/LocalFileStorageTests.cs"
        },
        {
          "title": "Place final file",
          "component": "infrastructure",
          "symbol": "LocalFileStorageService.SaveAsync",
          "input": "Completed staging file",
          "output": "Managed relative key and exact size",
          "validation": "Unique generated name; matching byte count",
          "database": "No database operation.",
          "errors": "Storage failure prevents metadata registration",
          "reference": "GeoPortal.Infrastructure/Storage/LocalFileStorageService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "metadata",
      "title": "Metadata persistence",
      "status": "Implemented",
      "steps": [
        {
          "title": "Map storage result",
          "component": "infrastructure",
          "symbol": "UploadedFileService.UploadAsync",
          "input": "Stored name, key and byte count",
          "output": "UploadedFile entity",
          "validation": "Parent was checked before storage",
          "database": "Begin transaction and add entity",
          "errors": "Failure before commit triggers compensation",
          "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Commit metadata",
          "component": "infrastructure",
          "symbol": "UploadedFileService.UploadAsync",
          "input": "Tracked entity",
          "output": "Committed metadata and safe response",
          "validation": "Last cancellation check before uncancellable commit",
          "database": "SaveChangesAsync then CommitAsync",
          "errors": "Unknown outcome retains file",
          "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "compensation",
      "title": "Upload failure compensation",
      "status": "Implemented",
      "steps": [
        {
          "title": "Delete after confirmed pre-commit failure",
          "component": "infrastructure",
          "symbol": "UploadedFileService.UploadAsync",
          "input": "Exception before commit attempt",
          "output": "Delete managed file",
          "validation": "Delete only the project-scoped generated key",
          "database": "Transaction disposed without commit",
          "errors": "Log failed compensation and rethrow original error",
          "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        },
        {
          "title": "Retain on unknown commit",
          "component": "infrastructure",
          "symbol": "UploadedFileService.UploadAsync",
          "input": "Exception after commit attempt",
          "output": "File retained for reconciliation",
          "validation": "Commit outcome cannot be inferred",
          "database": "Metadata may have been committed",
          "errors": "Log IDs and rethrow; no automatic write retry",
          "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "job-register",
      "title": "Conversion job registration",
      "status": "Implemented",
      "steps": [
        {
          "title": "Check input",
          "component": "api",
          "symbol": "ConversionJobsController.Create",
          "input": "File GUID and target format",
          "output": "Validated DTO",
          "validation": "Nonempty GUID and bounded identifier format",
          "database": "No database operation.",
          "errors": "400",
          "reference": "GeoPortal.Api/Controllers/ConversionJobsController.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Check file and persist Pending",
          "component": "infrastructure",
          "symbol": "ConversionJobService.CreateAsync",
          "input": "Validated DTO",
          "output": "201 Pending response and Location",
          "validation": "Check normalised format pair, DXF size and managed file availability.",
          "database": "Insert Pending with server-selected kind.",
          "errors": "400 invalid or unsupported, 404 absent row, 409 unavailable bytes, 413 oversized DXF source.",
          "reference": "GeoPortal.Infrastructure/Services/ConversionJobService.cs",
          "tests": "tests/GeoPortal.IntegrationTests/DxfRegistrationTests.cs"
        }
      ]
    },
    {
      "id": "db-failure",
      "title": "Database failure handling",
      "status": "Implemented",
      "steps": [
        {
          "title": "Classify exception",
          "component": "infrastructure",
          "symbol": "DatabaseAvailability.IsUnavailable",
          "input": "EF/provider/transport exception",
          "output": "Availability classification",
          "validation": "Checks known transient connection and shutdown/startup failures",
          "database": "No new transaction or retry",
          "errors": "Unexpected failures remain 500",
          "reference": "GeoPortal.Infrastructure/Data/DatabaseAvailability.cs",
          "tests": "tests/GeoPortal.UnitTests/DatabaseAvailabilityTests.cs"
        },
        {
          "title": "Respond and allow reconnect",
          "component": "api",
          "symbol": "ApiErrors.HandleAsync",
          "input": "Exception and live HTTP context",
          "output": "Redacted 503 or 500",
          "validation": "Can respond only before response has started",
          "database": "Later request may reconnect",
          "errors": "Disconnect cancellation handled separately",
          "reference": "GeoPortal.Api/Errors/ApiErrors.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "api-errors",
      "title": "API error responses",
      "status": "Implemented",
      "steps": [
        {
          "title": "Return expected status",
          "component": "api",
          "symbol": "ApiErrors.InvalidModel / controllers",
          "input": "Invalid input or missing resource",
          "output": "ValidationProblemDetails or ProblemDetails",
          "validation": "Safe validation detail",
          "database": "No database operation.",
          "errors": "400, 404, 409, 410, 413 or 415 as appropriate",
          "reference": "GeoPortal.Api/Errors/ApiErrors.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs"
        },
        {
          "title": "Handle unexpected exception",
          "component": "api",
          "symbol": "ApiErrors.HandleAsync",
          "input": "Unhandled exception",
          "output": "Generic 500 or availability 503",
          "validation": "Log error type and request ID",
          "database": "No database operation.",
          "errors": "No raw exception or storage path in response",
          "reference": "GeoPortal.Api/Errors/ApiErrors.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "migrations",
      "title": "Database migrations",
      "status": "Implemented",
      "steps": [
        {
          "title": "Apply explicitly",
          "component": "infrastructure",
          "symbol": "InitialPostgreSql.Up",
          "input": "Configured PostgreSQL database; dotnet ef database update --project GeoPortal.Infrastructure --startup-project GeoPortal.Api",
          "output": "PostGIS, five tables and foreign keys, plus the additive queue columns, checks and indexes",
          "validation": "Run migration using documented EF command",
          "database": "Creates tables and records 20261203120825_InitialPostgreSql",
          "errors": "Migration failure halts setup",
          "reference": "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs",
          "tests": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs"
        },
        {
          "title": "Verify effective schema",
          "component": "integration",
          "symbol": "DatabaseIntegrationTests",
          "input": "Migrated test database",
          "output": "Expected history and cascade behaviour",
          "validation": "Verify extension, GUID/UTC/enum round trips and cascade",
          "database": "Reads schema and exercises real rows",
          "errors": "Failed assertion fails suite",
          "reference": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
          "tests": "tests/GeoPortal.IntegrationTests/JobQueueMigrationTests.cs"
        }
      ]
    },
    {
      "id": "unit-run",
      "title": "Unit test execution",
      "status": "Implemented",
      "steps": [
        {
          "title": "Run unit project",
          "component": "unit",
          "symbol": "scripts/verify.sh unit",
          "input": "Built Debug assembly",
          "output": "43 baseline cases",
          "validation": "Inputs, storage isolation and exception classification",
          "database": "No database operation.",
          "errors": "Failure exits nonzero",
          "reference": "scripts/verify.sh",
          "tests": "tests/GeoPortal.UnitTests/UploadPolicyTests.cs"
        },
        {
          "title": "Clean temporary files",
          "component": "unit",
          "symbol": "LocalFileStorageTests.Dispose",
          "input": "Per-test temporary directory",
          "output": "Removed storage",
          "validation": "Tests exercise failed copy and cancellation",
          "database": "No database operation.",
          "errors": "Unexpected leftover files fail assertions",
          "reference": "tests/GeoPortal.UnitTests/LocalFileStorageTests.cs",
          "tests": "tests/GeoPortal.UnitTests/LocalFileStorageTests.cs"
        }
      ]
    },
    {
      "id": "integration-run",
      "title": "Integration test execution",
      "status": "Implemented",
      "steps": [
        {
          "title": "Create isolation",
          "component": "integration",
          "symbol": "DatabaseFixture.InitializeAsync / CreateApplicationAsync",
          "input": "Docker and pinned image",
          "output": "Ephemeral container, per-case DB and storage",
          "validation": "Reject development port; check effective settings",
          "database": "Apply EF migrations explicitly",
          "errors": "Docker unavailable fails suite",
          "reference": "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs",
          "tests": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs"
        },
        {
          "title": "Exercise and dispose",
          "component": "integration",
          "symbol": "ApiContractTests / UploadRecoveryTests",
          "input": "Synthetic requests",
          "output": "14 released baseline cases, plus development-branch regression cases",
          "validation": "Verify contract, rollback, retained file and recovery",
          "database": "Operate only on isolated DB; dispose test container and roots",
          "errors": "Test assertion fails suite",
          "reference": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs",
          "tests": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
        }
      ]
    },
    {
      "id": "ci-run",
      "title": "GitHub CI execution",
      "status": "Implemented",
      "steps": [
        {
          "title": "Build and audit",
          "component": "ci",
          "symbol": "verification.yml verify job",
          "input": "PR or master push",
          "output": "Audited restore and build",
          "validation": "Pinned actions, .NET SDK policy; scripts/verify.sh restore enforces high/critical and unavailable audit gates",
          "database": "No database operation.",
          "errors": "Failure blocks verification job",
          "reference": ".github/workflows/verification.yml",
          "tests": "scripts/verify.sh"
        },
        {
          "title": "Verify tests and publish evidence",
          "component": "ci",
          "symbol": "verification.yml test gates",
          "input": "Built projects and Docker",
          "output": "Executed results and per-suite coverage",
          "validation": "Reject absent results or coverage",
          "database": "Isolated integration DB only",
          "errors": "Failures fail verification; upload evidence",
          "reference": ".github/workflows/verification.yml",
          "tests": "scripts/verify.sh"
        }
      ]
    },
    {
      "id": "future-worker",
      "title": "Worker processing",
      "status": "Planned · actual GIS processing",
      "steps": [
        {
          "title": "Claim a job",
          "component": "worker",
          "symbol": "Explicit development manifest activation is implemented. Real conversion is planned.",
          "input": "Pending job",
          "output": "Proposed exclusive lease",
          "validation": "Concurrency and lease rules await design",
          "database": "Proposed atomic PostgreSQL claim",
          "errors": "Recovery and retry policy pending",
          "reference": "GeoPortal.Worker/QueueWorker.cs",
          "tests": "Proposed concurrent-claim integration test"
        },
        {
          "title": "Run and finalise",
          "component": "claim",
          "symbol": "Proposed processing boundary",
          "input": "Managed input and lease",
          "output": "Proposed terminal state and output references",
          "validation": "Idempotency, restart and output policy pending",
          "database": "Proposed guarded state update",
          "errors": "Reconcile failed or interrupted output writes",
          "reference": "docs/milestones/M1.2-architecture-cleanup-plan.md",
          "tests": "Proposed restart and failure-injection tests"
        }
      ]
    },
    {
      "id": "atomic-job-claim",
      "title": "Atomic PostgreSQL job claim",
      "status": "Implemented · isolated orchestration",
      "steps": [
        {
          "title": "Select and claim",
          "component": "claim",
          "symbol": "PostgresJobClaimer.ClaimAsync",
          "input": "Pending queue, attempt limit, lease duration",
          "output": "One provisional claim",
          "validation": "Order by effective due time, creation and ID",
          "database": "Read Committed transaction with SKIP LOCKED then update",
          "errors": "Empty queue gives no claim; pre-commit failure rolls back.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs",
          "tests": "tests/GeoPortal.IntegrationTests/JobClaimTests.cs"
        },
        {
          "title": "Confirm ownership",
          "component": "claim",
          "symbol": "PostgresJobClaimer.ConfirmAsync",
          "input": "Job ID and lease token",
          "output": "Live committed claim or no executable work",
          "validation": "Match Processing, token and unexpired lease",
          "database": "Fresh database connection after transaction disposal",
          "errors": "Reconcile lost acknowledgement before handing work to the explicitly registered processor.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs",
          "tests": "tests/GeoPortal.IntegrationTests/JobClaimTests.cs"
        }
      ]
    },
    {
      "id": "lease-renewal",
      "title": "Lease renewal",
      "status": "Implemented · isolated orchestration",
      "steps": [
        {
          "title": "Confirm a live renewal",
          "component": "claim",
          "symbol": "PostgresJobLifecycle.RenewAsync",
          "input": "Job and token",
          "output": "Extended lease",
          "validation": "Match token, Processing and live lease",
          "database": "Read Committed row lock and database time",
          "errors": "Cancel processor on rejected or unconfirmed ownership.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
          "tests": "tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs"
        }
      ]
    },
    {
      "id": "retry-scheduling",
      "title": "Retry scheduling",
      "status": "Implemented · isolated orchestration",
      "steps": [
        {
          "title": "Delay or exhaust an attempt",
          "component": "claim",
          "symbol": "PostgresJobLifecycle.RetryAsync",
          "input": "Live ownership and safe failure code",
          "output": "Pending with future eligibility or Failed",
          "validation": "Check token, expiry and configured attempt limit",
          "database": "Clear both lease fields and persist due time using database clock",
          "errors": "Unconfirmed transitions are reconciled without blind repeats.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
          "tests": "tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs"
        }
      ]
    },
    {
      "id": "expiry-recovery",
      "title": "Expiry recovery",
      "status": "Implemented · isolated orchestration",
      "steps": [
        {
          "title": "Sweep one bounded batch",
          "component": "claim",
          "symbol": "PostgresJobLifecycle.RecoverAsync",
          "input": "Expired Processing rows",
          "output": "Pending or Failed",
          "validation": "Skip locked rows and preserve null leases",
          "database": "Recheck expiry after acquiring the row locks",
          "errors": "Other sweepers can recover separate rows.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
          "tests": "tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs"
        }
      ]
    },
    {
      "id": "lost-ownership",
      "title": "Lost ownership",
      "status": "Implemented · isolated orchestration",
      "steps": [
        {
          "title": "Fence late processor results",
          "component": "worker",
          "symbol": "QueueWorker.MaintainLeaseAsync",
          "input": "Rejected or unconfirmed renewal",
          "output": "Cancellation requested and result discarded",
          "validation": "Keep active slot until processor exits",
          "database": "No completion or retry from lost owner",
          "errors": "Future processing and outputs require separate fencing.",
          "reference": "GeoPortal.Worker/QueueWorker.cs",
          "tests": "tests/GeoPortal.IntegrationTests/QueueWorkerTests.cs"
        }
      ]
    },
    {
      "id": "worker-shutdown",
      "title": "Worker shutdown",
      "status": "Implemented · isolated orchestration",
      "steps": [
        {
          "title": "Stop and release when safe",
          "component": "worker",
          "symbol": "QueueWorker.StopAsync",
          "input": "Host shutdown token",
          "output": "Stop claims and request cancellation",
          "validation": "Retry only after processor exit and before shutdown deadline",
          "database": "Guard any retry by current token and live lease",
          "errors": "An abrupt exit leaves the attempt for expiry recovery.",
          "reference": "GeoPortal.Worker/QueueWorker.cs",
          "tests": "tests/GeoPortal.IntegrationTests/QueueWorkerTests.cs"
        }
      ]
    },
    {
      "id": "managed-input",
      "title": "Managed input opening",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Managed input opening",
          "component": "storage",
          "symbol": "LocalManagedJobStorage.OpenAsync",
          "input": "Live claim",
          "output": "Opened validated stream",
          "validation": "Verify key, filename, parent chain and opened length",
          "database": "Join claimed job to uploaded file",
          "errors": "Classify missing, denied and indeterminate input conservatively.",
          "reference": "GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "stream-hash",
      "title": "Bounded streaming and hashing",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Bounded streaming and hashing",
          "component": "storage",
          "symbol": "DevelopmentManifestProcessor.ProcessAsync",
          "input": "Opened managed stream",
          "output": "Byte count and SHA-256",
          "validation": "Enforce input maximum and expected bytes",
          "database": "None",
          "errors": "Cancel or reject changed input.",
          "reference": "GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "development-manifest",
      "title": "Development manifest generation",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Development manifest generation",
          "component": "storage",
          "symbol": "DevelopmentManifestProcessor.ProcessAsync",
          "input": "Validated formats and digest",
          "output": "Small JSON with no private fields",
          "validation": "Fixed JSON format and explicit placeholder",
          "database": "None",
          "errors": "No GIS or CAD conversion.",
          "reference": "GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "private-placement",
      "title": "Private attempt output",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Private attempt output",
          "component": "storage",
          "symbol": "LocalManagedJobStorage.PlaceAsync",
          "input": "Owned attempt and JSON",
          "output": "Private relative immutable result key",
          "validation": "Exclusive same-directory stage and non-overwrite promotion",
          "database": "No pointer yet",
          "errors": "Remove only owned incomplete staging.",
          "reference": "GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "fenced-publication",
      "title": "Fenced result publication",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Fenced result publication",
          "component": "claim",
          "symbol": "PostgresJobLifecycle.CompleteAsync",
          "input": "Current token and validated attempt reference",
          "output": "Completed status and committed pointer",
          "validation": "Check active lease with database time",
          "database": "Atomic status and pointer update",
          "errors": "Stale owners cannot publish.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "uncertain-completion",
      "title": "Uncertain completion",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Uncertain completion",
          "component": "claim",
          "symbol": "PostgresJobLifecycle.ConfirmAsync",
          "input": "Expected transition receipt",
          "output": "Confirmed exact pointer or Unconfirmed",
          "validation": "Read using separate logical connection",
          "database": "Match status, pointer and remaining receipt fields",
          "errors": "Retain bytes on ambiguous result.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "manifest-crash",
      "title": "Crash after placement",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Crash after placement",
          "component": "worker",
          "symbol": "ManagedManifestTests.Killed_worker_leaves_private_orphan_and_only_the_recovered_owner_publishes",
          "input": "Private file after abrupt exit",
          "output": "Successor publishes a distinct pointer",
          "validation": "Wait for expiry before recovery",
          "database": "New attempt token fences the old Worker",
          "errors": "Orphan remains private.",
          "reference": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "manual-reconciliation",
      "title": "Manual orphan reconciliation",
      "status": "Implemented · development only",
      "steps": [
        {
          "title": "Manual orphan reconciliation",
          "component": "storage",
          "symbol": "Worker operations reconciliation",
          "input": "Exact job and attempt key",
          "output": "Remove only proven inactive and unreferenced bytes",
          "validation": "Process stopped and committed pointer differs",
          "database": "Read authoritative row before action",
          "errors": "Retain uncertain outputs.",
          "reference": "docs/runbooks/worker-operations.md",
          "tests": "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
        }
      ]
    },
    {
      "id": "manifest-debugger",
      "title": "Debug the isolated manifest lifecycle",
      "status": "Implemented",
      "steps": [
        {
          "title": "Register a pending job",
          "component": "api",
          "symbol": "ConversionJobsController.Create",
          "input": "Break at jobs.CreateAsync with the upload ID and requested format.",
          "output": "201 and Location after saving a Pending job.",
          "validation": "Managed upload and request validation.",
          "database": "Only synthetic kind 0 proceeds to the manifest Worker.",
          "errors": "400, 404, 409 or 413.",
          "reference": "GeoPortal.Api/Controllers/ConversionJobsController.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
        },
        {
          "title": "Confirm the claim",
          "component": "infrastructure",
          "symbol": "PostgresJobClaimer.TryClaimAsync",
          "input": "Break at the return after ConfirmAsync. Inspect claim and confirmed.",
          "output": "A confirmed claim bearing an attempt, lease token and expiry.",
          "validation": "Filter synthetic jobs before locking and confirm live ownership after commit.",
          "database": "Processing and a live lease after commit.",
          "errors": "No claim proceeds without confirmation.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
        },
        {
          "title": "Open and hash managed input",
          "component": "infrastructure",
          "symbol": "DevelopmentManifestProcessor.ProcessAsync",
          "input": "Break at hash.AppendData, then outputs.PlaceAsync. Inspect read, total and manifest.",
          "output": "Byte count, SHA-256 and a JSON manifest.",
          "validation": "PostgreSQL checks the lease and Linux verifies a regular inode.",
          "database": "Processing with no output pointer.",
          "errors": "Missing input is permanent; an inaccessible root retries.",
          "reference": "GeoPortal.Infrastructure/Storage/DevelopmentManifestProcessor.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
        },
        {
          "title": "Promote the private manifest",
          "component": "infrastructure",
          "symbol": "LocalManagedJobStorage.PlaceAsync",
          "input": "Break at File.Move and then return output. Inspect partial, final and output.",
          "output": "An attempt-owned private output reference.",
          "validation": "Promotion cannot overwrite an existing file.",
          "database": "Processing with no pointer until completion commits.",
          "errors": "Errors surface as bounded storage failure codes.",
          "reference": "GeoPortal.Infrastructure/Storage/LocalManagedJobStorage.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
        },
        {
          "title": "Publish through completion",
          "component": "infrastructure",
          "symbol": "PostgresJobLifecycle.ApplyAsync",
          "input": "Break at commit and confirmation. Inspect owner, candidate and confirmed.",
          "output": "A guarded transition result.",
          "validation": "Requires the current live owner.",
          "database": "Completed and exact pointer in one transaction; lease cleared.",
          "errors": "Expired or stale owners cannot overwrite a winner.",
          "reference": "GeoPortal.Infrastructure/Jobs/PostgresJobLifecycle.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
        },
        {
          "title": "Read public status",
          "component": "api",
          "symbol": "ConversionJobsController.GetById",
          "input": "Break after jobs.GetByIdAsync and inspect the public DTO.",
          "output": "Completed 3 or Failed 4 with redacted internal details.",
          "validation": "Private pointer and lease fields remain confidential.",
          "database": "GET leaves the job unchanged.",
          "errors": "404 for an unknown job.",
          "reference": "GeoPortal.Api/Controllers/ConversionJobsController.cs",
          "tests": "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
        }
      ]
    },
    {
      "id": "geojson-geopackage-planned",
      "title": "GeoJSON to GeoPackage",
      "status": "Planned · M3.1 proposal",
      "steps": [
        {
          "title": "Select eligible work",
          "component": "worker",
          "symbol": "Planned real-mode activation",
          "input": "An explicitly approved synthetic GeoJSON job",
          "output": "Confirmed claim",
          "validation": "Reject historical jobs outside the reviewed allowlist",
          "database": "Reuse PostgreSQL ownership",
          "errors": "Invalid enablement fails before polling",
          "reference": "docs/architecture/geojson-geopackage-proposal.md",
          "tests": "Planned M3.2–M3.5 verification"
        },
        {
          "title": "Validate and convert",
          "component": "infrastructure",
          "symbol": "Planned bounded GeoJSON validator and ogr2ogr adapter",
          "input": "Managed GeoJSON stream",
          "output": "Temporary GeoPackage",
          "validation": "Validate RFC 7946 and enforce limits",
          "database": "Lease remains active during file processing",
          "errors": "Cancel owned child and classify failures",
          "reference": "docs/architecture/geojson-geopackage-proposal.md",
          "tests": "Planned M3.2–M3.5 verification"
        },
        {
          "title": "Inspect and publish",
          "component": "infrastructure",
          "symbol": "Planned binary storage extension",
          "input": "Closed, independently validated GeoPackage",
          "output": "Private attempt-owned result",
          "validation": "Check GeoPackage schema and bounded non-overwriting placement",
          "database": "Existing fenced completion records exact pointer",
          "errors": "Retain uncertain commit output for reconciliation",
          "reference": "docs/architecture/geojson-geopackage-proposal.md",
          "tests": "Planned M3.2–M3.5 verification"
        }
      ]
    },
    {
      "id": "geojson-validation-foundation",
      "title": "Validate GeoJSON and check toolchain readiness",
      "status": "Implemented · standalone",
      "steps": [
        {
          "title": "Validate and normalise",
          "component": "infrastructure",
          "symbol": "GeoJsonStructuralValidator.ValidateAndNormaliseAsync",
          "input": "Bounded RFC 7946 Feature or FeatureCollection",
          "output": "Structural summary and fixed JSON-text attribute keys",
          "validation": "Check geometry structure, numeric bounds and resource limits.",
          "database": "No database interaction.",
          "errors": "Reject unsupported or invalid input. Topology remains a conversion gate.",
          "reference": "GeoPortal.Infrastructure/Geospatial/GeoJsonStructuralValidator.cs",
          "tests": "tests/GeoPortal.UnitTests/GeoJsonStructuralValidatorTests.cs"
        },
        {
          "title": "Verify tool capability",
          "component": "infrastructure",
          "symbol": "OgrToolchainProbe.CheckAsync",
          "input": "Explicit executable, SHA-256 and exact version",
          "output": "Capability verdict only",
          "validation": "Check version, -if, GeoJSON and GPKG driver availability with fixed probes.",
          "database": "No database interaction.",
          "errors": "Reject unsupported tools and unconfirmed process termination.",
          "reference": "GeoPortal.Infrastructure/Geospatial/OgrToolchainProbe.cs",
          "tests": "tests/GeoPortal.IntegrationTests/GeospatialProcessTests.cs"
        }
      ]
    }
  ],
  "endpoints": [
    {
      "id": "geojson-validate",
      "title": "POST /api/geojson/validate",
      "method": "POST",
      "route": "/api/geojson/validate",
      "purpose": "Development loopback API or invited-user Web pilot. No persistence.",
      "request": "Raw application/geo+json, UTF-8, up to 16 MiB",
      "response": "GeoJsonValidationReport 1.0 or ProblemDetails",
      "validation": "Pilot requires a session and X-CSRF. Strict single-kind XY profile. Malformed JSON returns a 400 report.",
      "status": "200, 400, 401, 403, 404, 413, 415, 429, 500, 504",
      "controller": "LocalGeoJsonValidation",
      "service": "GeoJsonValidationService",
      "entities": "None",
      "tests": "tests/GeoPortal.IntegrationTests/GeoJsonValidationApiTests.cs",
      "sources": [
        "docs/milestones/M3.5a-geojson-validation-feature.md",
        "GeoPortal.Api/LocalGeoJsonValidation.cs",
        "GeoPortal.Application/Geospatial/GeoJsonValidationService.cs",
        "GeoPortal.Infrastructure/Geospatial/GeoJsonStructureReader.cs",
        "GeoPortal.Web/Components/Pages/CheckGeoJson.razor",
        "GeoPortal.Web/wwwroot/check-geojson.js",
        "tests/GeoPortal.IntegrationTests/GeoJsonValidationApiTests.cs",
        "tests/GeoPortal.UnitTests/GeoJsonValidationServiceTests.cs",
        "GeoPortal.Web/Pilot.cs",
        "docs/milestones/M3.5b-restricted-client-pilot.md"
      ],
      "exampleRequest": "POST /api/geojson/validate\nContent-Type: application/geo+json\n\n{\"type\":\"Feature\",\"properties\":null,\"geometry\":{\"type\":\"Point\",\"coordinates\":[1,2]}}",
      "exampleResponse": {
        "schemaVersion": "1.0",
        "valid": true,
        "structure": {
          "status": "passed",
          "code": "structure_ok",
          "message": "The document meets the GeoPortal structure rules."
        },
        "topology": {
          "status": "passed",
          "code": "topology_ok",
          "message": "Each geometry passed the 2D topology check."
        },
        "summary": {
          "geometryType": "Point",
          "features": 1,
          "positions": 1
        },
        "limitations": "GeoPortal checks one Feature or a non-empty FeatureCollection of one supported XY type. It does not check relationships between features, attribute accuracy or conversion readiness."
      }
    },
    {
      "id": "customer-list",
      "title": "GET /api/customers",
      "method": "GET",
      "route": "/api/customers",
      "purpose": "List customers. The response keeps legacy empty projects and licences arrays.",
      "request": "None",
      "response": "CustomerResponseDto[]",
      "validation": "No body",
      "status": "200, 500, 503",
      "controller": "CustomersController",
      "service": "ICustomerService → CustomerService",
      "entities": "Customers",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/CustomersController.cs",
        "GeoPortal.Application/Interfaces/ICustomerService.cs",
        "GeoPortal.Infrastructure/Services/CustomerService.cs",
        "GeoPortal.Application/Dtos/Customers/CustomerResponseDto.cs"
      ],
      "exampleRequest": "GET /api/customers",
      "exampleResponse": [
        {
          "id": "11111111-1111-4111-8111-111111111111",
          "createdAt": "2026-12-04T12:00:00Z",
          "updatedAt": null,
          "name": "Example Survey",
          "email": "survey@example.invalid",
          "projects": [],
          "licences": []
        }
      ]
    },
    {
      "id": "customer-read",
      "title": "GET /api/customers/{id:guid}",
      "method": "GET",
      "route": "/api/customers/{id:guid}",
      "purpose": "Read one record. The response keeps legacy empty projects and licences arrays.",
      "request": "Route GUID",
      "response": "CustomerResponseDto",
      "validation": "GUID route constraint",
      "status": "200, 404, 500, 503",
      "controller": "CustomersController",
      "service": "ICustomerService → CustomerService",
      "entities": "Customers",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/CustomersController.cs",
        "GeoPortal.Application/Interfaces/ICustomerService.cs",
        "GeoPortal.Infrastructure/Services/CustomerService.cs",
        "GeoPortal.Application/Dtos/Customers/CustomerResponseDto.cs"
      ],
      "exampleRequest": "GET /api/customers/11111111-1111-4111-8111-111111111111",
      "exampleResponse": {
        "id": "11111111-1111-4111-8111-111111111111",
        "createdAt": "2026-12-04T12:00:00Z",
        "updatedAt": null,
        "name": "Example Survey",
        "email": "survey@example.invalid",
        "projects": [],
        "licences": []
      }
    },
    {
      "id": "project-list",
      "title": "GET /api/projects",
      "method": "GET",
      "route": "/api/projects",
      "purpose": "List projects",
      "request": "None",
      "response": "ProjectResponseDto[]",
      "validation": "No body",
      "status": "200, 500, 503",
      "controller": "ProjectsController",
      "service": "IProjectService → ProjectService",
      "entities": "Projects",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ProjectsController.cs"
      ],
      "exampleRequest": "GET /api/projects",
      "exampleResponse": [
        {
          "id": "22222222-2222-4222-8222-222222222222",
          "name": "Training parcel",
          "description": null,
          "customerId": "11111111-1111-4111-8111-111111111111",
          "customerName": "Example Survey",
          "createdAt": "2026-12-04T12:00:00Z"
        }
      ]
    },
    {
      "id": "project-read",
      "title": "GET /api/projects/{id:guid}",
      "method": "GET",
      "route": "/api/projects/{id:guid}",
      "purpose": "Read one record",
      "request": "Route GUID",
      "response": "ProjectResponseDto",
      "validation": "GUID route constraint",
      "status": "200, 404, 500, 503",
      "controller": "ProjectsController",
      "service": "IProjectService → ProjectService",
      "entities": "Projects",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ProjectsController.cs"
      ],
      "exampleRequest": "GET /api/projects/22222222-2222-4222-8222-222222222222",
      "exampleResponse": {
        "id": "22222222-2222-4222-8222-222222222222",
        "name": "Training parcel",
        "description": null,
        "customerId": "11111111-1111-4111-8111-111111111111",
        "customerName": "Example Survey",
        "createdAt": "2026-12-04T12:00:00Z"
      }
    },
    {
      "id": "project-parent",
      "title": "GET /api/projects/customer/{customerId:guid}",
      "method": "GET",
      "route": "/api/projects/customer/{customerId:guid}",
      "purpose": "List records for an existing customer",
      "request": "Parent route GUID",
      "response": "ProjectResponseDto[]",
      "validation": "Parent must exist; an existing parent may return an empty array",
      "status": "200, 404, 500, 503",
      "controller": "ProjectsController",
      "service": "IProjectService → ProjectService",
      "entities": "Projects, Customers",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ProjectsController.cs"
      ],
      "exampleRequest": "GET /api/projects/customer/11111111-1111-4111-8111-111111111111",
      "exampleResponse": [
        {
          "id": "22222222-2222-4222-8222-222222222222",
          "name": "Training parcel",
          "description": null,
          "customerId": "11111111-1111-4111-8111-111111111111",
          "customerName": "Example Survey",
          "createdAt": "2026-12-04T12:00:00Z"
        }
      ]
    },
    {
      "id": "file-list",
      "title": "GET /api/uploaded-files",
      "method": "GET",
      "route": "/api/uploaded-files",
      "purpose": "List uploaded-files",
      "request": "None",
      "response": "UploadedFileResponseDto[]",
      "validation": "No body",
      "status": "200, 500, 503",
      "controller": "UploadedFilesController",
      "service": "IUploadedFileService → UploadedFileService",
      "entities": "UploadedFiles",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/UploadedFilesController.cs"
      ],
      "exampleRequest": "GET /api/uploaded-files",
      "exampleResponse": [
        {
          "id": "33333333-3333-4333-8333-333333333333",
          "originalFileName": "training.geojson",
          "storedFileName": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
          "filePath": "v1/22222222222242228222222222222222/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
          "fileExtension": ".geojson",
          "fileSizeBytes": 42,
          "status": 1,
          "projectId": "22222222-2222-4222-8222-222222222222",
          "projectName": "Training parcel",
          "createdAt": "2026-12-04T12:00:00Z"
        }
      ]
    },
    {
      "id": "file-read",
      "title": "GET /api/uploaded-files/{id:guid}",
      "method": "GET",
      "route": "/api/uploaded-files/{id:guid}",
      "purpose": "Read one record",
      "request": "Route GUID",
      "response": "UploadedFileResponseDto",
      "validation": "GUID route constraint",
      "status": "200, 404, 500, 503",
      "controller": "UploadedFilesController",
      "service": "IUploadedFileService → UploadedFileService",
      "entities": "UploadedFiles",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/UploadedFilesController.cs"
      ],
      "exampleRequest": "GET /api/uploaded-files/33333333-3333-4333-8333-333333333333",
      "exampleResponse": {
        "id": "33333333-3333-4333-8333-333333333333",
        "originalFileName": "training.geojson",
        "storedFileName": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
        "filePath": "v1/22222222222242228222222222222222/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
        "fileExtension": ".geojson",
        "fileSizeBytes": 42,
        "status": 1,
        "projectId": "22222222-2222-4222-8222-222222222222",
        "projectName": "Training parcel",
        "createdAt": "2026-12-04T12:00:00Z"
      }
    },
    {
      "id": "file-parent",
      "title": "GET /api/uploaded-files/project/{projectId:guid}",
      "method": "GET",
      "route": "/api/uploaded-files/project/{projectId:guid}",
      "purpose": "List records for an existing project",
      "request": "Parent route GUID",
      "response": "UploadedFileResponseDto[]",
      "validation": "Parent must exist; an existing parent may return an empty array",
      "status": "200, 404, 500, 503",
      "controller": "UploadedFilesController",
      "service": "IUploadedFileService → UploadedFileService",
      "entities": "UploadedFiles, Projects",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/UploadedFilesController.cs"
      ],
      "exampleRequest": "GET /api/uploaded-files/project/22222222-2222-4222-8222-222222222222",
      "exampleResponse": [
        {
          "id": "33333333-3333-4333-8333-333333333333",
          "originalFileName": "training.geojson",
          "storedFileName": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
          "filePath": "v1/22222222222242228222222222222222/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
          "fileExtension": ".geojson",
          "fileSizeBytes": 42,
          "status": 1,
          "projectId": "22222222-2222-4222-8222-222222222222",
          "projectName": "Training parcel",
          "createdAt": "2026-12-04T12:00:00Z"
        }
      ]
    },
    {
      "id": "job-list",
      "title": "GET /api/conversion-jobs",
      "method": "GET",
      "route": "/api/conversion-jobs",
      "purpose": "List conversion-jobs",
      "request": "None",
      "response": "ConversionJobResponseDto[]",
      "validation": "No body",
      "status": "200, 500, 503",
      "controller": "ConversionJobsController",
      "service": "IConversionJobService → ConversionJobService",
      "entities": "ConversionJobs",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ConversionJobsController.cs"
      ],
      "exampleRequest": "GET /api/conversion-jobs",
      "exampleResponse": [
        {
          "id": "44444444-4444-4444-8444-444444444444",
          "uploadedFileId": "33333333-3333-4333-8333-333333333333",
          "uploadedFileName": "training.geojson",
          "sourceFormat": "geojson",
          "targetFormat": "gpkg",
          "status": 1,
          "outputFilePath": null,
          "errorMessage": null,
          "createdAt": "2026-12-04T12:00:00Z",
          "kind": "SyntheticManifest"
        }
      ]
    },
    {
      "id": "job-read",
      "title": "GET /api/conversion-jobs/{id:guid}",
      "method": "GET",
      "route": "/api/conversion-jobs/{id:guid}",
      "purpose": "Read one record",
      "request": "Route GUID",
      "response": "ConversionJobResponseDto",
      "validation": "GUID route constraint",
      "status": "200, 404, 500, 503",
      "controller": "ConversionJobsController",
      "service": "IConversionJobService → ConversionJobService",
      "entities": "ConversionJobs",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ConversionJobsController.cs"
      ],
      "exampleRequest": "GET /api/conversion-jobs/44444444-4444-4444-8444-444444444444",
      "exampleResponse": {
        "id": "44444444-4444-4444-8444-444444444444",
        "uploadedFileId": "33333333-3333-4333-8333-333333333333",
        "uploadedFileName": "training.geojson",
        "sourceFormat": "geojson",
        "targetFormat": "gpkg",
        "status": 1,
        "outputFilePath": null,
        "errorMessage": null,
        "createdAt": "2026-12-04T12:00:00Z",
        "kind": "SyntheticManifest"
      }
    },
    {
      "id": "job-parent",
      "title": "GET /api/conversion-jobs/uploaded-file/{uploadedFileId:guid}",
      "method": "GET",
      "route": "/api/conversion-jobs/uploaded-file/{uploadedFileId:guid}",
      "purpose": "List records for an existing uploaded-file",
      "request": "Parent route GUID",
      "response": "ConversionJobResponseDto[]",
      "validation": "Parent must exist; an existing parent may return an empty array",
      "status": "200, 404, 500, 503",
      "controller": "ConversionJobsController",
      "service": "IConversionJobService → ConversionJobService",
      "entities": "ConversionJobs, UploadedFiles",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ConversionJobsController.cs"
      ],
      "exampleRequest": "GET /api/conversion-jobs/uploaded-file/33333333-3333-4333-8333-333333333333",
      "exampleResponse": [
        {
          "id": "44444444-4444-4444-8444-444444444444",
          "uploadedFileId": "33333333-3333-4333-8333-333333333333",
          "uploadedFileName": "training.geojson",
          "sourceFormat": "geojson",
          "targetFormat": "gpkg",
          "status": 1,
          "outputFilePath": null,
          "errorMessage": null,
          "createdAt": "2026-12-04T12:00:00Z",
          "kind": "SyntheticManifest"
        }
      ]
    },
    {
      "id": "customer-post",
      "title": "POST /api/customers",
      "method": "POST",
      "route": "/api/customers",
      "purpose": "Create customer. The response keeps legacy empty projects and licences arrays.",
      "request": "CreateCustomerRequest",
      "response": "CustomerResponseDto and Location",
      "validation": "Required name and email; 200/254 character limits; email syntax",
      "status": "201, 400, 500, 503",
      "controller": "CustomersController",
      "service": "ICustomerService → CustomerService",
      "entities": "Customers",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/CustomersController.cs",
        "GeoPortal.Application/Interfaces/ICustomerService.cs",
        "GeoPortal.Infrastructure/Services/CustomerService.cs",
        "GeoPortal.Application/Dtos/Customers/CustomerResponseDto.cs"
      ],
      "exampleRequest": "POST /api/customers\n{\n  \"name\": \"Example Survey\",\n  \"email\": \"survey@example.invalid\"\n}",
      "exampleResponse": {
        "id": "11111111-1111-4111-8111-111111111111",
        "createdAt": "2026-12-04T12:00:00Z",
        "updatedAt": null,
        "name": "Example Survey",
        "email": "survey@example.invalid",
        "projects": [],
        "licences": []
      }
    },
    {
      "id": "project-post",
      "title": "POST /api/projects",
      "method": "POST",
      "route": "/api/projects",
      "purpose": "Create project",
      "request": "CreateProjectDto",
      "response": "ProjectResponseDto and Location",
      "validation": "Required name ≤200; description ≤2,000; nonempty existing customer ID",
      "status": "201, 400, 404, 500, 503",
      "controller": "ProjectsController",
      "service": "IProjectService → ProjectService",
      "entities": "Projects, Customers",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ProjectsController.cs"
      ],
      "exampleRequest": "POST /api/projects\n{\n  \"name\": \"Training parcel\",\n  \"customerId\": \"11111111-1111-4111-8111-111111111111\"\n}",
      "exampleResponse": {
        "id": "22222222-2222-4222-8222-222222222222",
        "name": "Training parcel",
        "description": null,
        "customerId": "11111111-1111-4111-8111-111111111111",
        "customerName": "Example Survey",
        "createdAt": "2026-12-04T12:00:00Z"
      }
    },
    {
      "id": "file-retired",
      "title": "POST /api/uploaded-files",
      "method": "POST",
      "route": "/api/uploaded-files",
      "purpose": "Retired metadata-only registration",
      "request": "None consumed",
      "response": "ProblemDetails",
      "validation": "Route is retired",
      "status": "410",
      "controller": "UploadedFilesController",
      "service": "No service call",
      "entities": "None",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/UploadedFilesController.cs"
      ],
      "exampleRequest": "POST /api/uploaded-files",
      "exampleResponse": {
        "status": 410,
        "detail": "Metadata-only registration is retired. Use POST /api/uploaded-files/upload with multipart/form-data."
      }
    },
    {
      "id": "file-upload",
      "title": "POST /api/uploaded-files/upload",
      "method": "POST",
      "route": "/api/uploaded-files/upload",
      "purpose": "Store bytes and metadata",
      "request": "UploadFileRequest (multipart/form-data)",
      "response": "UploadedFileResponseDto and Location",
      "validation": "Existing project GUID, approved safe filename and nonempty file within configured limits; default limit 100 MiB with .geojson, .gpkg and .dxf allowed",
      "status": "201, 400, 404, 413, 415, 500, 503",
      "controller": "UploadedFilesController",
      "service": "IUploadedFileService → UploadedFileService",
      "entities": "UploadedFiles, Projects",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/UploadedFilesController.cs"
      ],
      "exampleRequest": "POST /api/uploaded-files/upload\nContent-Type: multipart/form-data\nProjectId=22222222-2222-4222-8222-222222222222\nFile=@training.geojson (42 synthetic bytes)",
      "exampleResponse": {
        "id": "33333333-3333-4333-8333-333333333333",
        "originalFileName": "training.geojson",
        "storedFileName": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
        "filePath": "v1/22222222222242228222222222222222/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.geojson",
        "fileExtension": ".geojson",
        "fileSizeBytes": 42,
        "status": 1,
        "projectId": "22222222-2222-4222-8222-222222222222",
        "projectName": "Training parcel",
        "createdAt": "2026-12-04T12:00:00Z"
      }
    },
    {
      "id": "job-post",
      "title": "POST /api/conversion-jobs",
      "method": "POST",
      "route": "/api/conversion-jobs",
      "purpose": "Register Pending job",
      "request": "CreateConversionJobDto",
      "response": "ConversionJobResponseDto and Location",
      "validation": "Managed GeoJSON to DXF up to 16 MiB or legacy GeoJSON to GPKG manifest. Unsupported pairs return 400.",
      "status": "201, 400, 404, 409, 413, 500, 503",
      "controller": "ConversionJobsController",
      "service": "IConversionJobService → ConversionJobService",
      "entities": "ConversionJobs, UploadedFiles",
      "tests": "tests/GeoPortal.IntegrationTests/DxfRegistrationTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ConversionJobsController.cs",
        "docs/milestones/M4.1-dxf-job-contract.md"
      ],
      "exampleRequest": "POST /api/conversion-jobs\n{\n  \"uploadedFileId\": \"33333333-3333-4333-8333-333333333333\",\n  \"targetFormat\": \"gpkg\"\n}",
      "exampleResponse": {
        "id": "44444444-4444-4444-8444-444444444444",
        "uploadedFileId": "33333333-3333-4333-8333-333333333333",
        "uploadedFileName": "training.geojson",
        "sourceFormat": "geojson",
        "targetFormat": "gpkg",
        "status": 1,
        "outputFilePath": null,
        "errorMessage": null,
        "createdAt": "2026-12-04T12:00:00Z",
        "kind": "SyntheticManifest"
      }
    },
    {
      "id": "job-retired",
      "title": "PATCH /api/conversion-jobs/{id:guid}/status",
      "method": "PATCH",
      "route": "/api/conversion-jobs/{id:guid}/status",
      "purpose": "Retired public status mutation",
      "request": "Route GUID; body unused",
      "response": "ProblemDetails",
      "validation": "GUID route constraint",
      "status": "410",
      "controller": "ConversionJobsController",
      "service": "No service call",
      "entities": "None",
      "tests": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "sources": [
        "GeoPortal.Api/Controllers/ConversionJobsController.cs"
      ],
      "exampleRequest": "PATCH /api/conversion-jobs/44444444-4444-4444-8444-444444444444/status",
      "exampleResponse": {
        "status": 410,
        "detail": "Public job status mutation is retired. Jobs remain pending until background processing is available."
      }
    },
    {
      "id": "weather",
      "title": "GET /WeatherForecast",
      "method": "GET",
      "route": "/WeatherForecast",
      "purpose": "Template forecast",
      "request": "None",
      "response": "Five WeatherForecast objects",
      "validation": "None",
      "status": "200",
      "controller": "WeatherForecastController",
      "service": "None",
      "entities": "None",
      "tests": "No specific test found",
      "sources": [
        "GeoPortal.Api/Controllers/WeatherForecastController.cs"
      ],
      "exampleRequest": "GET /WeatherForecast",
      "exampleResponse": [
        {
          "date": "2026-12-05",
          "temperatureC": 10,
          "temperatureF": 49,
          "summary": "Cool"
        },
        {
          "date": "2026-12-06",
          "temperatureC": 10,
          "temperatureF": 49,
          "summary": "Cool"
        },
        {
          "date": "2026-12-07",
          "temperatureC": 10,
          "temperatureF": 49,
          "summary": "Cool"
        },
        {
          "date": "2026-12-08",
          "temperatureC": 10,
          "temperatureF": 49,
          "summary": "Cool"
        },
        {
          "date": "2026-12-09",
          "temperatureC": 10,
          "temperatureF": 49,
          "summary": "Cool"
        }
      ]
    }
  ],
  "database": {
    "title": "PostgreSQL schema",
    "description": "PostgreSQL 18 / PostGIS 3.7 development target. EF Core 10 uses Npgsql with NetTopologySuite configured. The initial migration registers PostGIS and creates five non-spatial tables. EF writes migration ID 20261203120825_InitialPostgreSql to __EFMigrationsHistory (verified product version 10.0.9). Each foreign key is indexed. Cascade deletion applies to database rows; stored bytes have a separate lifecycle. The M2.2 additive migration introduces queue metadata and partial indexes for due Pending and expired Processing jobs. M4.1 adds Kind with a synthetic default and a Pending-only guard for genuine requests.",
    "sources": [
      "GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs",
      "GeoPortal.Infrastructure/Data/DatabaseRegistration.cs",
      "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs",
      "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
      "docs/runbooks/database-migration.md",
      "GeoPortal.Domain/Enums/UploadedFileStatus.cs",
      "GeoPortal.Domain/Enums/ConversionJobStatus.cs",
      "GeoPortal.Infrastructure/Migrations/20261205144357_ConversionJobQueueClaims.cs",
      "tests/GeoPortal.IntegrationTests/JobQueueMigrationTests.cs"
    ],
    "entities": [
      {
        "id": "customers",
        "title": "Customers",
        "columns": [
          {
            "name": "Id",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "PK"
          },
          {
            "name": "Name",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "Email",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "CreatedAt",
            "type": "DateTime",
            "sql": "timestamp with time zone",
            "nullable": false,
            "key": ""
          },
          {
            "name": "UpdatedAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          }
        ],
        "sources": [
          "GeoPortal.Domain/Entities/Customer.cs",
          "GeoPortal.Domain/Common/BaseEntity.cs",
          "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs"
        ]
      },
      {
        "id": "licences",
        "title": "Licences",
        "columns": [
          {
            "name": "Id",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "PK"
          },
          {
            "name": "LicenceKey",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "ExpiryDate",
            "type": "DateTime",
            "sql": "timestamp with time zone",
            "nullable": false,
            "key": ""
          },
          {
            "name": "MonthlyConversionLimit",
            "type": "int",
            "sql": "integer",
            "nullable": false,
            "key": ""
          },
          {
            "name": "IsActive",
            "type": "bool",
            "sql": "boolean",
            "nullable": false,
            "key": ""
          },
          {
            "name": "CustomerId",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "FK"
          },
          {
            "name": "CreatedAt",
            "type": "DateTime",
            "sql": "timestamp with time zone",
            "nullable": false,
            "key": ""
          },
          {
            "name": "UpdatedAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          }
        ],
        "sources": [
          "GeoPortal.Domain/Entities/Licence.cs",
          "GeoPortal.Domain/Common/BaseEntity.cs",
          "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs"
        ]
      },
      {
        "id": "projects",
        "title": "Projects",
        "columns": [
          {
            "name": "Id",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "PK"
          },
          {
            "name": "Name",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "Description",
            "type": "string?",
            "sql": "text",
            "nullable": true,
            "key": ""
          },
          {
            "name": "CustomerId",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "FK"
          },
          {
            "name": "CreatedAt",
            "type": "DateTime",
            "sql": "timestamp with time zone",
            "nullable": false,
            "key": ""
          },
          {
            "name": "UpdatedAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          }
        ],
        "sources": [
          "GeoPortal.Domain/Entities/Project.cs",
          "GeoPortal.Domain/Common/BaseEntity.cs",
          "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs"
        ]
      },
      {
        "id": "uploadedfiles",
        "title": "UploadedFiles",
        "columns": [
          {
            "name": "Id",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "PK"
          },
          {
            "name": "OriginalFileName",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "StoredFileName",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "FilePath",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "FileExtension",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "FileSizeBytes",
            "type": "long",
            "sql": "bigint",
            "nullable": false,
            "key": ""
          },
          {
            "name": "Status",
            "type": "UploadedFileStatus",
            "sql": "integer",
            "nullable": false,
            "key": ""
          },
          {
            "name": "ProjectId",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "FK"
          },
          {
            "name": "CreatedAt",
            "type": "DateTime",
            "sql": "timestamp with time zone",
            "nullable": false,
            "key": ""
          },
          {
            "name": "UpdatedAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          }
        ],
        "sources": [
          "GeoPortal.Domain/Entities/UploadedFile.cs",
          "GeoPortal.Domain/Common/BaseEntity.cs",
          "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs"
        ]
      },
      {
        "id": "conversionjobs",
        "title": "ConversionJobs",
        "columns": [
          {
            "name": "Id",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "PK"
          },
          {
            "name": "Kind",
            "type": "ConversionJobKind",
            "sql": "integer",
            "nullable": false,
            "key": ""
          },
          {
            "name": "SourceFormat",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "TargetFormat",
            "type": "string",
            "sql": "text",
            "nullable": false,
            "key": ""
          },
          {
            "name": "Status",
            "type": "ConversionJobStatus",
            "sql": "integer",
            "nullable": false,
            "key": ""
          },
          {
            "name": "OutputFilePath",
            "type": "string?",
            "sql": "text",
            "nullable": true,
            "key": ""
          },
          {
            "name": "ErrorMessage",
            "type": "string?",
            "sql": "text",
            "nullable": true,
            "key": ""
          },
          {
            "name": "UploadedFileId",
            "type": "Guid",
            "sql": "uuid",
            "nullable": false,
            "key": "FK"
          },
          {
            "name": "CreatedAt",
            "type": "DateTime",
            "sql": "timestamp with time zone",
            "nullable": false,
            "key": ""
          },
          {
            "name": "UpdatedAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          },
          {
            "name": "AttemptCount",
            "type": "int",
            "sql": "integer",
            "nullable": false,
            "key": ""
          },
          {
            "name": "NextAttemptAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          },
          {
            "name": "LeaseToken",
            "type": "Guid?",
            "sql": "uuid",
            "nullable": true,
            "key": ""
          },
          {
            "name": "LeaseExpiresAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          },
          {
            "name": "FinishedAt",
            "type": "DateTime?",
            "sql": "timestamp with time zone",
            "nullable": true,
            "key": ""
          },
          {
            "name": "FailureCode",
            "type": "string?",
            "sql": "character varying(64)",
            "nullable": true,
            "key": ""
          }
        ],
        "sources": [
          "GeoPortal.Domain/Entities/ConversionJob.cs",
          "GeoPortal.Domain/Common/BaseEntity.cs",
          "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs",
          "GeoPortal.Infrastructure/Migrations/20261205144357_ConversionJobQueueClaims.cs",
          "GeoPortal.Infrastructure/Migrations/20261216230945_ConversionJobKind.cs"
        ]
      }
    ],
    "relationships": [
      {
        "parent": "customers",
        "child": "projects",
        "foreignKey": "CustomerId",
        "cardinality": "Parent 1 → children 0..*; required parent per child",
        "delete": "Cascade"
      },
      {
        "parent": "customers",
        "child": "licences",
        "foreignKey": "CustomerId",
        "cardinality": "Parent 1 → children 0..*; required parent per child",
        "delete": "Cascade"
      },
      {
        "parent": "projects",
        "child": "uploadedfiles",
        "foreignKey": "ProjectId",
        "cardinality": "Parent 1 → children 0..*; required parent per child",
        "delete": "Cascade"
      },
      {
        "parent": "uploadedfiles",
        "child": "conversionjobs",
        "foreignKey": "UploadedFileId",
        "cardinality": "Parent 1 → children 0..*; required parent per child",
        "delete": "Cascade"
      }
    ],
    "enums": {
      "ConversionJobStatus": {
        "Pending": 1,
        "Processing": 2,
        "Completed": 3,
        "Failed": 4
      },
      "UploadedFileStatus": {
        "Uploaded": 1,
        "Validated": 2,
        "Invalid": 3
      }
    }
  },
  "milestones": [
    {
      "id": "v0.1",
      "title": "Service layer",
      "status": "Completed",
      "objective": "Refactor conversion jobs to use a service layer",
      "completed": "Refactor conversion jobs to use a service layer",
      "remaining": "Superseded by later foundation work",
      "decisions": [],
      "acceptance": "Historical tagged implementation",
      "evidence": "Local tag resolved to commit",
      "sources": [
        "CHANGELOG.md"
      ],
      "tag": "v0.1-service-layer",
      "commit": "61e6029a46b67c0e3c70cb158db79ad56a0794c2"
    },
    {
      "id": "v0.2",
      "title": "File storage",
      "status": "Completed",
      "objective": "Introduce a file storage abstraction",
      "completed": "Introduce a file storage abstraction",
      "remaining": "Superseded by later foundation work",
      "decisions": [],
      "acceptance": "Historical tagged implementation",
      "evidence": "Local tag resolved to commit",
      "sources": [
        "CHANGELOG.md"
      ],
      "tag": "v0.2-file-storage",
      "commit": "39a7b003d30c139428eb86d6ab294e9b1bb79e76"
    },
    {
      "id": "v0.3",
      "title": "Upload pipeline",
      "status": "Completed",
      "objective": "Introduce a physical file upload pipeline",
      "completed": "Introduce a physical file upload pipeline",
      "remaining": "Superseded by later foundation work",
      "decisions": [],
      "acceptance": "Historical tagged implementation",
      "evidence": "Local tag resolved to commit",
      "sources": [
        "CHANGELOG.md"
      ],
      "tag": "v0.3-upload-pipeline",
      "commit": "0f292cce424d74b802874318d4a2ea9ab11799a4"
    },
    {
      "id": "v0.3.1",
      "title": "Linux and PostgreSQL/PostGIS foundation",
      "status": "Completed",
      "objective": "Release the Linux, PostgreSQL and verified development foundation",
      "completed": "M0.0 through M0.5C",
      "remaining": "Architecture cleanup proceeds separately",
      "decisions": [
        "ADR-001",
        "ADR-004",
        "ADR-011",
        "ADR-012"
      ],
      "acceptance": "Build, both suites, audit, database setup and hosted verification",
      "evidence": "Hosted master verification, 43 unit plus 10 integration tests",
      "sources": [
        "docs/milestones/v0.3.1-foundation.md"
      ],
      "release": "https://github.com/SimpluTech/GeoPortal/releases/tag/v0.3.1",
      "pr": "https://github.com/SimpluTech/GeoPortal/pull/1",
      "commit": "1675c5bfd2d7c184c2e2d135ffeacc3c5ad3b45d"
    },
    {
      "id": "m0.0",
      "title": "Baseline review",
      "status": "Completed",
      "objective": "Baseline review",
      "completed": "Baseline and limitations recorded",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "Owner accepted baseline review",
      "evidence": "Owner accepted baseline review",
      "sources": [
        "PROJECT-CONTEXT.md"
      ]
    },
    {
      "id": "m0.1",
      "title": "Project foundation",
      "status": "Completed",
      "objective": "Project foundation",
      "completed": "Established governance, architecture and runbooks",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "Owner independently verified standard build",
      "evidence": "Owner independently verified standard build",
      "sources": [
        "docs/milestones/M0.1-project-foundation.md"
      ],
      "commit": "d9abf11928f9b0bd68380ecfb8a2acdebe6497c2"
    },
    {
      "id": "m0.2",
      "title": "PostgreSQL/PostGIS migration",
      "status": "Completed",
      "objective": "PostgreSQL/PostGIS migration",
      "completed": "Replaced SQL Server development baseline with PostgreSQL/PostGIS",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-004"
      ],
      "acceptance": "Owner verified five tables, migration and extensions",
      "evidence": "Owner verified five tables, migration and extensions",
      "sources": [
        "docs/milestones/M0.2-postgis-migration.md"
      ],
      "commit": "8a3d79bf7986dee3fc5e3c0497c0729788be0c96"
    },
    {
      "id": "m0.3",
      "title": "Storage and API hardening",
      "status": "Completed",
      "objective": "Storage and API hardening",
      "completed": "Hardened uploads, API validation and error responses",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-007"
      ],
      "acceptance": "Owner accepted contract and storage verification",
      "evidence": "Owner accepted contract and storage verification",
      "sources": [
        "docs/milestones/M0.3-storage-api.md"
      ],
      "commit": "018a7413dc740feb0bf69ce6f77b92df126115f7"
    },
    {
      "id": "m0.4",
      "title": "Automated verification",
      "status": "Completed",
      "objective": "Automated verification",
      "completed": "Added tests, Docker isolation and hosted workflow",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-011"
      ],
      "acceptance": "53 tests passed in independent verification",
      "evidence": "53 tests passed in independent verification",
      "sources": [
        "docs/milestones/M0.4-automated-verification.md"
      ],
      "commit": "e8d416c5fb7eb5d41cdfa80c40e713cb76bd2780"
    },
    {
      "id": "m0.5a",
      "title": "Local release readiness",
      "status": "Completed",
      "objective": "Local release readiness",
      "completed": "Clean clone, release docs and safety review",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "Local verification and owner approval",
      "evidence": "Local verification and owner approval",
      "sources": [
        "docs/milestones/M0.5a-local-release-readiness.md"
      ],
      "commit": "3efc604bcb5568c9986c197c2fc1c6736f7de82c"
    },
    {
      "id": "m0.5b",
      "title": "Controlled publication",
      "status": "Completed",
      "objective": "Controlled publication",
      "completed": "Published branch and restored historical service-layer tag",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "Historical tag record and PR #1",
      "evidence": "Historical tag record and PR #1",
      "sources": [
        "PROJECT-CONTEXT.md"
      ]
    },
    {
      "id": "m0.5c",
      "title": "Final publication",
      "status": "Completed",
      "objective": "Final publication",
      "completed": "Merged PR #1 and published v0.3.1",
      "remaining": "Carried-forward limits are recorded in the source milestone",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "Hosted master CI and release",
      "evidence": "Hosted master CI and release",
      "sources": [
        "PROJECT-CONTEXT.md"
      ],
      "commit": "1675c5bfd2d7c184c2e2d135ffeacc3c5ad3b45d"
    },
    {
      "id": "v0.3.2",
      "title": "Architecture cleanup",
      "status": "Completed",
      "objective": "Reduce risk before v0.4 processing",
      "completed": "M1.1, M1.2 and M1.3A–C completed. Published v0.3.2.",
      "remaining": "Follow the v0.4 milestone gates.",
      "decisions": [
        "ADR-003",
        "ADR-011",
        "ADR-012"
      ],
      "acceptance": "Preserve API contracts and add targeted regression evidence",
      "evidence": "Hosted master verification passed with 43 unit and 14 integration tests.",
      "sources": [
        "docs/milestones/M1.1-architecture-review.md",
        "docs/milestones/M1.3a-local-release-readiness.md",
        "docs/publication/v0.3.2-draft.md"
      ],
      "commit": "0323032aab9a376fd4abb8fec490303057e16cc3",
      "release": "https://github.com/SimpluTech/GeoPortal/releases/tag/v0.3.2",
      "pr": "https://github.com/SimpluTech/GeoPortal/pull/2"
    },
    {
      "id": "m1.1",
      "title": "Architecture review",
      "status": "Completed",
      "objective": "Review actual references and architecture",
      "completed": "Review and archive prepared",
      "remaining": "Accepted by owner",
      "decisions": [
        "ADR-003",
        "ADR-012"
      ],
      "acceptance": "Evidence-backed review and scoped M1.2 plan",
      "evidence": "Owner accepted architecture review and reviewed the offline knowledge base.",
      "sources": [
        "docs/milestones/M1.1-architecture-review.md"
      ]
    },
    {
      "id": "m1.2",
      "title": "Architecture cleanup implementation",
      "status": "Completed",
      "objective": "Isolate customer API boundary and propagate cancellation",
      "completed": "Customer DTO/service, request cancellation and storage investigation implemented.",
      "remaining": "Worker storage classification deferred to v0.4.",
      "decisions": [
        "ADR-003",
        "ADR-011"
      ],
      "acceptance": "Preserve shape, status, Location and storage semantics",
      "evidence": "Local standard build and audit passed. 43 unit and 14 integration tests passed. No pending EF model changes. Knowledge-base checks passed.",
      "sources": [
        "docs/milestones/M1.2-architecture-cleanup-implementation.md",
        "docs/milestones/M1.2-architecture-cleanup-plan.md"
      ]
    },
    {
      "id": "m1.3a",
      "title": "Local release readiness",
      "status": "Completed",
      "objective": "Verify the committed v0.3.2 candidate locally.",
      "completed": "Isolated build, audit, migration, tests and browser checks accepted.",
      "remaining": "Publication completed under M1.3C.",
      "decisions": [
        "ADR-011",
        "ADR-012"
      ],
      "acceptance": "Clean standard build, both suites, audit, fresh isolated migration and offline knowledge-base checks.",
      "evidence": "M1.3A review archive records the committed-candidate results.",
      "sources": [
        "docs/milestones/M1.3a-local-release-readiness.md",
        "docs/publication/v0.3.2-draft.md"
      ]
    },
    {
      "id": "v0.4",
      "title": "Background job processing",
      "status": "Complete",
      "objective": "Provide isolated synthetic background processing with fenced private output.",
      "completed": "Published as a GitHub prerelease.",
      "remaining": "Real conversion and production operation remain future work.",
      "decisions": [
        "ADR-008",
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Local build, test, audit, migration and compatibility verification.",
      "evidence": "Master CI passed 50 unit and 71 integration tests.",
      "sources": [
        "docs/milestones/M2-v0.4-implementation-plan.md",
        "docs/milestones/M2.2-queue-schema-and-atomic-claims.md",
        "docs/milestones/M2.3-lease-renewal-retries-and-recovery.md",
        "docs/milestones/M2.4-managed-input-and-result-publication.md",
        "docs/milestones/M2.6a-local-release-candidate.md",
        "docs/publication/v0.4-draft.md"
      ],
      "release": "https://github.com/SimpluTech/GeoPortal/releases/tag/v0.4",
      "ci": "https://github.com/SimpluTech/GeoPortal/actions/runs/47697792300"
    },
    {
      "id": "v0.5",
      "title": "GeoJSON processing and spatial validation",
      "status": "Planned",
      "objective": "Plan the first real conversion from GeoJSON to GeoPackage.",
      "completed": "M3.1, M3.2 and M3.3A accepted. M3.3B0 verified the official image identity and measured selected isolation primitives. M3.4A added standalone local attempt orchestration with a synthetic executor. M3.4B adds a bounded XY topology gate for standalone use.",
      "remaining": "The owner cut over the lab to the dedicated Session Manager profile. M3.3C6 verified connectivity during the live window and the new association after stop. M3.3C7 verified applied IMDSv2 hop limit 1 on the stopped lab. The owner verified fresh SSM access and credential acquisition during the live window. Scheduled rotation and containment remain pending.",
      "decisions": [
        "ADR-004",
        "ADR-005"
      ],
      "acceptance": "See proposed gates for M3.2 through M3.6.",
      "evidence": "M3.4A through M3.4D record local synthetic verification. Native conversion remains pending.",
      "sources": [
        "docs/milestones/M3.1-geojson-processing-plan.md",
        "docs/architecture/geojson-geopackage-proposal.md"
      ]
    },
    {
      "id": "v0.6",
      "title": "Local GeoJSON → DXF",
      "status": "Planned",
      "objective": "Register genuine jobs safely before implementing conversion.",
      "completed": "M4.1 local contract for review.",
      "remaining": "The earlier authentication roadmap is deferred. Later implementation requires approval.",
      "decisions": [
        "ADR-010",
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Genuine jobs remain Pending and cannot produce synthetic results.",
      "evidence": "See M4.1 for the local registration and migration checks.",
      "sources": [
        "docs/milestones/README.md",
        "docs/milestones/M4.1-dxf-job-contract.md"
      ]
    },
    {
      "id": "v0.7",
      "title": "GDAL and geospatial conversion",
      "status": "Deferred",
      "objective": "Add GDAL-backed conversion subject to design",
      "completed": "Roadmap entry recorded",
      "remaining": "Separate scope and approval",
      "decisions": [
        "ADR-015"
      ],
      "acceptance": "Acceptance criteria to be defined when authorised",
      "evidence": "No implementation verification recorded",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "v0.8",
      "title": "Spatial data platform",
      "status": "Planned",
      "objective": "Design spatial data workflows and persistence",
      "completed": "Roadmap entry recorded",
      "remaining": "Separate scope and approval",
      "decisions": [
        "ADR-004"
      ],
      "acceptance": "Acceptance criteria to be defined when authorised",
      "evidence": "No implementation verification recorded",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "v0.9",
      "title": "Web interface and deployment",
      "status": "Deferred",
      "objective": "Design usable web flows and Linux deployment",
      "completed": "Roadmap entry recorded",
      "remaining": "Separate scope and approval",
      "decisions": [
        "ADR-014"
      ],
      "acceptance": "Acceptance criteria to be defined when authorised",
      "evidence": "No implementation verification recorded",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "v1.0",
      "title": "Functional MVP",
      "status": "Planned",
      "objective": "Integrate an approved end-to-end MVP",
      "completed": "Roadmap entry recorded",
      "remaining": "Separate scope and approval",
      "decisions": [],
      "acceptance": "Acceptance criteria to be defined when authorised",
      "evidence": "No implementation verification recorded",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "v1.x",
      "title": "Commercial GIS and CAD",
      "status": "Deferred",
      "objective": "Design commercial GIS and CAD capabilities",
      "completed": "Roadmap entry recorded",
      "remaining": "Separate scope and approval",
      "decisions": [],
      "acceptance": "Acceptance criteria to be defined when authorised",
      "evidence": "No implementation verification recorded",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "v2.x",
      "title": "Multi-tenant SaaS",
      "status": "Deferred",
      "objective": "Design multi-tenant service boundaries",
      "completed": "Roadmap entry recorded",
      "remaining": "Separate scope and approval",
      "decisions": [],
      "acceptance": "Acceptance criteria to be defined when authorised",
      "evidence": "No implementation verification recorded",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "m1.3b",
      "title": "Candidate branch and hosted CI",
      "status": "Completed",
      "objective": "Candidate branch and hosted CI",
      "completed": "PR #2 opened and hosted verification passed.",
      "remaining": "None",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "See milestone record.",
      "evidence": "PR #2 opened and hosted verification passed.",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "m1.3c",
      "title": "v0.3.2 merge and release",
      "status": "Completed",
      "objective": "v0.3.2 merge and release",
      "completed": "Merged PR #2 and published the prerelease after master CI.",
      "remaining": "None",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "See milestone record.",
      "evidence": "Merged PR #2 and published the prerelease after master CI.",
      "sources": [
        "docs/milestones/README.md"
      ]
    },
    {
      "id": "master-governance",
      "title": "Master branch protection",
      "status": "Completed",
      "objective": "Master branch protection",
      "completed": "Single classic rule verified using GitHub read-back.",
      "remaining": "End-to-end enforcement from the first authorised v0.4 PR.",
      "decisions": [
        "ADR-012"
      ],
      "acceptance": "See milestone record.",
      "evidence": "Single classic rule verified using GitHub read-back.",
      "sources": [
        "docs/runbooks/git-workflow.md"
      ]
    },
    {
      "id": "m2.1",
      "title": "Background job processing architecture",
      "status": "Completed",
      "objective": "Background job processing architecture",
      "completed": "Owner approved architecture and authorised M2.2.",
      "remaining": "Later stages require separate authorisation.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "See milestone record.",
      "evidence": "Owner approved architecture and authorised M2.2.",
      "sources": [
        "docs/milestones/M2.1-background-processing-architecture.md"
      ]
    },
    {
      "id": "m2.2",
      "title": "Queue schema and atomic claims",
      "status": "Completed",
      "objective": "Queue schema and atomic claims",
      "completed": "Schema and isolated claim adapter implemented.",
      "remaining": "Owner accepted the schema and claim adapter.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "See milestone record.",
      "evidence": "Standard build and audit passed, with 43 unit and 30 integration tests. Independent M2.2 review pending.",
      "sources": [
        "docs/milestones/M2.2-queue-schema-and-atomic-claims.md"
      ]
    },
    {
      "id": "m2.3",
      "title": "Lease renewal, retries and recovery",
      "status": "Completed",
      "objective": "Validate scoped orchestration and the fenced job lifecycle.",
      "completed": "Lease renewal, guarded transitions, bounded retries and expiry recovery implemented.",
      "remaining": "Owner accepted the lease lifecycle and Worker orchestration.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Prove database interruption, crash and ownership behaviour in isolation.",
      "evidence": "43 unit and 47 integration tests passed. Standard build, audit, pending-model check and offline Chromium passed.",
      "sources": [
        "docs/milestones/M2.3-lease-renewal-retries-and-recovery.md",
        "docs/runbooks/worker-operations.md"
      ]
    },
    {
      "id": "m2.4",
      "title": "Managed input and private result publication",
      "status": "Complete",
      "objective": "Verify a fenced development manifest without GIS conversion.",
      "completed": "Managed input, private JSON placement and exact-pointer publication implemented.",
      "remaining": "Accepted independently.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Demonstrate actual input, output and crash recovery in isolation.",
      "evidence": "All 115 tests passed, with standard build, audit, isolated migration and offline Chromium.",
      "sources": [
        "docs/milestones/M2.4-managed-input-and-result-publication.md",
        "docs/runbooks/worker-operations.md",
        "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
      ]
    },
    {
      "id": "m2.5",
      "title": "End-to-end verification and debugger walkthrough",
      "status": "Complete",
      "objective": "Verify the released API contract through the isolated manifest Worker.",
      "completed": "Automated API and Worker compatibility verified. Owner observed registration, claim, lease recovery and private manifest completion on 6 December 2026.",
      "remaining": "Accepted by the owner on 6 December 2026.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Trace registration, claim, processing, publication and readback with synthetic data.",
      "evidence": "Integration tests exercise the actual manifest Worker and the released HTTP contract.",
      "sources": [
        "docs/milestones/M2.5-end-to-end-verification-and-debugging.md",
        "docs/runbooks/background-processing-debugger-walkthrough.md",
        "tests/GeoPortal.IntegrationTests/ManifestCompatibilityTests.cs"
      ]
    },
    {
      "id": "m2.6a",
      "title": "v0.4 local release candidate",
      "status": "Complete",
      "objective": "Verify the candidate for owner approval before local commits.",
      "completed": "Release draft and fresh isolated release verification prepared.",
      "remaining": "Completed as part of the v0.4 prerelease.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Build, tests, audit, coverage, migration, compatibility and offline knowledge base verified.",
      "evidence": "See release verification record for exact results and scope.",
      "sources": [
        "docs/milestones/M2.6a-local-release-candidate.md",
        "docs/publication/v0.4-draft.md"
      ]
    },
    {
      "id": "m3.1",
      "title": "GeoJSON to GeoPackage architecture",
      "status": "Complete",
      "objective": "Define the first real conversion without implementing it.",
      "completed": "Proposed contract, adapter and release sequence documented.",
      "remaining": "Accepted by the owner.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Review proposed toolchain, contract, limits and activation policy.",
      "evidence": "Source inspection and planning verification only.",
      "sources": [
        "docs/milestones/M3.1-geojson-processing-plan.md",
        "docs/architecture/geojson-geopackage-proposal.md"
      ]
    },
    {
      "id": "m3.2",
      "title": "GeoJSON validation and process foundation",
      "status": "Complete",
      "objective": "Validate bounded input and prove a standalone process boundary.",
      "completed": "Structural validator, normalisation, process runner and explicit capability probe implemented.",
      "remaining": "Accepted by the owner.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Verify supported geometry, limits, cancellation and synthetic tool capabilities.",
      "evidence": "See local build and tests in the M3.2 record. Actual conversion remains planned.",
      "sources": [
        "docs/milestones/M3.2-geojson-validation.md",
        "docs/runbooks/geojson-toolchain.md",
        "GeoPortal.Infrastructure/Geospatial/GeoJsonStructuralValidator.cs",
        "GeoPortal.Infrastructure/Geospatial/OgrToolchainProbe.cs"
      ]
    },
    {
      "id": "m3.3a",
      "title": "GDAL toolchain and topology readiness",
      "status": "Accepted",
      "objective": "Verify provenance metadata and test selected isolation and topology assumptions without conversion.",
      "completed": "Platform digests, synthetic Linux controls and topology cases recorded.",
      "remaining": "M3.3B0 verified provenance. Runner qualification and native execution checks remain open.",
      "decisions": [
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Review pinned artifacts and evidence limits before approving native execution.",
      "evidence": "Registry metadata and standalone synthetic checks only.",
      "sources": [
        "docs/milestones/M3.3a-native-toolchain-readiness.md",
        "docs/milestones/M3.3b0-toolchain-verification.md",
        "docs/milestones/M3.3b1-rootless-feasibility.md",
        "docs/milestones/M3.3b2-podman-provisioning.md",
        "docs/milestones/M3.3b3-package-installation.md",
        "docs/milestones/M3.3b3r-package-remediation.md",
        "docs/milestones/M3.3b4-vm-preparation.md",
        "docs/milestones/M3.3b5-hyperv-preflight.md",
        "docs/milestones/M3.3c1-aws-native-lab.md",
        "docs/milestones/M3.3c2-aws-lab-reconciliation.md",
        "docs/milestones/M3.3c3-aws-discovery-recovery.md",
        "docs/milestones/M3.3c4-rootless-runtime-security.md",
        "docs/milestones/M3.3c5-iam-hardening-review.md",
        "docs/milestones/M3.3c6-iam-cutover-evidence.md",
        "docs/milestones/M3.3c7-ec2-metadata-preflight.md",
        "docs/milestones/M3.3c7-ec2-metadata-completion.md",
        "docs/milestones/M3.4a-local-conversion-orchestration.md",
        "GeoPortal.Application/Geospatial/GeoJsonConversionAttempt.cs",
        "docs/runbooks/geojson-toolchain.md"
      ]
    },
    {
      "id": "m3.4a",
      "title": "Local conversion orchestration",
      "status": "Accepted",
      "objective": "Exercise a bounded application attempt without native conversion.",
      "completed": "A single-use attempt wraps structural validation, cancellation and a synthetic executor. It counts and discards output.",
      "remaining": "Binary output verification and native runner qualification. M3.4B adds the optional standalone topology gate.",
      "decisions": [
        "ADR-003",
        "ADR-017"
      ],
      "acceptance": "Verify input bounds, explicit outcome classification and single invocation.",
      "evidence": "See local test results in the M3.4A review.",
      "sources": [
        "docs/milestones/M3.4a-local-conversion-orchestration.md",
        "GeoPortal.Application/Geospatial/GeoJsonConversionAttempt.cs",
        "GeoPortal.Infrastructure/Geospatial/StructuralGeoJsonInputValidator.cs"
      ]
    },
    {
      "id": "m3.4b",
      "title": "Standalone 2D topology validation",
      "status": "Accepted",
      "objective": "Check bounded, structurally accepted GeoJSON for XY topology before synthetic execution.",
      "completed": "The standalone profile shares structural checks and uses NetTopologySuite IsValidOp. It passes original bytes after both gates succeed.",
      "remaining": "M3.4C implements standalone binary output verification. Native runtime qualification and host activation require separate milestones.",
      "decisions": [
        "ADR-003",
        "ADR-017"
      ],
      "acceptance": "Verify structural and topological rejection order, geometry compatibility, cancellation and resource bounds.",
      "evidence": "See the geometry matrix and local verification in the M3.4B review.",
      "sources": [
        "docs/milestones/M3.4b-standalone-2d-topology-validation.md",
        "GeoPortal.Application/Geospatial/IGeoJsonTopologyValidator.cs",
        "GeoPortal.Infrastructure/Geospatial/NetTopologySuiteGeoJsonValidator.cs"
      ]
    },
    {
      "id": "m3.4c",
      "title": "Bounded GeoPackage verification and private staging",
      "status": "Accepted",
      "objective": "Inspect synthetic GeoPackage output in a dedicated bounded directory.",
      "completed": "Standalone Application ports stage one file and verify the GeoPackage 1.2 XY vector subset in read-only SQLite before removing it.",
      "remaining": "M3.4D checks synthetic fidelity. Native runtime qualification and fenced result publication remain pending.",
      "decisions": [
        "ADR-003",
        "ADR-017"
      ],
      "acceptance": "Verify schema, binary geometry, filesystem boundaries, resource limits and cleanup with synthetic fixtures.",
      "evidence": "See the M3.4C review and milestone.",
      "sources": [
        "docs/milestones/M3.4c-geopackage-verification-private-staging.md",
        "GeoPortal.Application/Geospatial/IGeoPackageOutputVerifier.cs",
        "GeoPortal.Infrastructure/Geospatial/SqliteGeoPackageOutputVerifier.cs",
        "GeoPortal.Infrastructure/Geospatial/PrivateGeoPackageStaging.cs"
      ]
    },
    {
      "id": "m3.4d",
      "title": "Synthetic handoff and fidelity",
      "status": "Accepted",
      "objective": "Check the staged fixture against the accepted GeoJSON.",
      "completed": "Strict structure and XY topology precede fixture execution. Private staging verifies the package, then compares ordered rows, exact XY structure and JSON text before cleanup.",
      "remaining": "Independent native qualification, writer isolation and fenced publication.",
      "decisions": [
        "ADR-003",
        "ADR-017"
      ],
      "acceptance": "Reject altered geometry, attributes, schema or identity and discard every staged file.",
      "evidence": "The milestone records default integration results and synthetic corruption tests.",
      "sources": [
        "docs/milestones/M3.4d-synthetic-handoff-fidelity.md",
        "GeoPortal.Infrastructure/Geospatial/SyntheticConversionHandoff.cs",
        "tests/GeoPortal.IntegrationTests/SyntheticHandoffTests.cs"
      ]
    },
    {
      "id": "m3.4e",
      "title": "Closed-writer transfer and isolation design",
      "status": "Accepted",
      "objective": "Define how a future native writer would relinquish access before private verification.",
      "completed": "Design review only. The proposed supervisor would confirm workload termination, seal exclusive scratch and permit a bounded descriptor copy. The synthetic handoff remains the implemented boundary.",
      "remaining": "M3.4F implements local synthetic transfer. Runtime fixes, containment, native execution and publication require separate decisions.",
      "decisions": [
        "ADR-015",
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Separate local fault tests from runtime enforcement and future publication tests.",
      "evidence": "See the M3.4E threat model and acceptance matrix. No native execution.",
      "sources": [
        "docs/milestones/M3.4e-closed-writer-transfer-design.md",
        "docs/runbooks/geojson-toolchain.md",
        "docs/architecture/overview.md"
      ]
    },
    {
      "id": "m3.4f",
      "title": "Closed synthetic fixture transfer",
      "status": "Accepted",
      "objective": "Stream a trusted closed fixture to private verification.",
      "completed": "Infrastructure pins the source, checks two digests and verifies the staged GeoPackage. Optional GeoJSON enables strict fidelity. Cleanup removes the copy.",
      "remaining": "Host proof of writer closure, quotas, isolation and publication remain separate gates.",
      "decisions": [
        "ADR-003",
        "ADR-017"
      ],
      "acceptance": "Reject changed or excessive fixtures, replay and unsafe entries. Block uncertain cleanup.",
      "evidence": "M3.4F synthetic transfer tests and local verification.",
      "sources": [
        "docs/milestones/M3.4f-closed-synthetic-transfer.md",
        "GeoPortal.Application/Geospatial/IClosedFixtureTransfer.cs",
        "GeoPortal.Infrastructure/Geospatial/ClosedFixtureTransfer.cs",
        "GeoPortal.Infrastructure/Geospatial/LinuxFixtureSource.cs",
        "tests/GeoPortal.IntegrationTests/ClosedFixtureTransferTests.cs"
      ]
    },
    {
      "id": "m3.4g",
      "title": "Minimal synthetic supervisor",
      "status": "Accepted",
      "objective": "Guard one synthetic transfer against stale and late completion.",
      "completed": "One in-memory generation accepts a trusted closure once, rejects late success and quarantines uncertain cleanup.",
      "remaining": "M3.5 added one-off GeoJSON reports and restricted Web access. See M3.5C for the later infrastructure proof. Guest acceptance remains unverified.",
      "decisions": [
        "ADR-003",
        "ADR-017"
      ],
      "acceptance": "Test lifecycle transitions, cancellation, fidelity and abandoned staging.",
      "evidence": "M3.4G unit and integration tests.",
      "sources": [
        "docs/milestones/M3.4g-minimal-synthetic-supervisor.md",
        "GeoPortal.Application/Geospatial/SyntheticSupervisor.cs",
        "tests/GeoPortal.UnitTests/SyntheticSupervisorTests.cs",
        "tests/GeoPortal.IntegrationTests/SyntheticSupervisorTests.cs"
      ]
    },
    {
      "id": "m3.5a",
      "title": "Check GeoJSON",
      "status": "In review",
      "objective": "Check one file and download the findings.",
      "completed": "Local Development page, 16 MiB endpoint, strict structure and per-geometry XY topology checks and versioned JSON reports.",
      "remaining": "M3.5B adds pilot controls. See M3.5C for the subsequent infrastructure proof.",
      "decisions": [
        "ADR-003"
      ],
      "acceptance": "Check valid, malformed and invalid topology reports through the browser.",
      "evidence": "M3.5A API, application and Chromium checks.",
      "sources": [
        "docs/milestones/M3.5a-geojson-validation-feature.md",
        "GeoPortal.Api/LocalGeoJsonValidation.cs",
        "GeoPortal.Application/Geospatial/GeoJsonValidationService.cs",
        "GeoPortal.Infrastructure/Geospatial/GeoJsonStructureReader.cs",
        "GeoPortal.Web/Components/Pages/CheckGeoJson.razor",
        "GeoPortal.Web/wwwroot/check-geojson.js",
        "tests/GeoPortal.IntegrationTests/GeoJsonValidationApiTests.cs",
        "tests/GeoPortal.UnitTests/GeoJsonValidationServiceTests.cs"
      ]
    },
    {
      "id": "m3.5b",
      "title": "Restricted validation pilot",
      "status": "In review",
      "objective": "Restrict one HTTPS origin to invited validators.",
      "completed": "Web-only pilot with OpenID Connect, session cookie, antiforgery, rate and concurrency limits and a private listener.",
      "remaining": "Live guest and external client acceptance remain unverified.",
      "decisions": [
        "ADR-003"
      ],
      "acceptance": "Test invited and excluded identities, request limits and unchanged reports.",
      "evidence": "Local TLS test issuer and browser checks. Later deployment evidence is recorded in M3.5C.",
      "sources": [
        "docs/milestones/M3.5b-restricted-client-pilot.md",
        "GeoPortal.Web/Pilot.cs",
        "tests/GeoPortal.IntegrationTests/PilotTests.cs"
      ]
    },
    {
      "id": "m3.5c",
      "title": "AWS and OIDC pilot preparation",
      "status": "In review",
      "objective": "Prepare a restricted Web release for invited users.",
      "completed": "Persistent Web keys and Linux release scripts. Local startup also rejects shared TLS and Data Protection keys.",
      "remaining": "External acceptance requires separate verification and approval.",
      "decisions": [
        "ADR-013",
        "ADR-014"
      ],
      "acceptance": "Verify protected sessions across restart and fail closed on missing configuration.",
      "evidence": "Owner reports Web deployment and production checks passed on Lightsail. Instance retained stopped. Infrastructure proof only.",
      "sources": [
        "docs/milestones/M3.5c-aws-oidc-pilot-preparation.md",
        "GeoPortal.Web/Pilot.cs",
        "deploy/pilot/geoportal.service",
        "tests/GeoPortal.IntegrationTests/PilotTests.cs"
      ]
    },
    {
      "id": "m4.1",
      "title": "GeoJSON → DXF job contract",
      "status": "In review",
      "objective": "Register genuine jobs safely before implementing conversion.",
      "completed": "M4.1 local contract for review.",
      "remaining": "The earlier authentication roadmap is deferred. Later implementation requires approval.",
      "decisions": [
        "ADR-010",
        "ADR-016",
        "ADR-017"
      ],
      "acceptance": "Genuine jobs remain Pending and cannot produce synthetic results.",
      "evidence": "See M4.1 for the local registration and migration checks.",
      "sources": [
        "docs/milestones/M4.1-dxf-job-contract.md",
        "GeoPortal.Infrastructure/Migrations/20261216230945_ConversionJobKind.cs",
        "tests/GeoPortal.IntegrationTests/DxfRegistrationTests.cs",
        "tests/GeoPortal.IntegrationTests/DxfIsolationTests.cs"
      ]
    }
  ],
  "decisions": [
    {
      "id": "ADR-001",
      "title": "WSL2 Ubuntu development environment",
      "status": "Accepted",
      "context": "GeoPortal moved from Windows development to a native Linux checkout.",
      "decision": "Use WSL2 with Ubuntu 24.04 for development.",
      "consequences": "Keep the checkout and generated data in the Linux filesystem and preserve the existing Windows copy.",
      "components": [
        "wsl"
      ],
      "sources": [
        "docs/decisions/ADR-001-development-environment.md"
      ]
    },
    {
      "id": "ADR-002",
      "title": ".NET 10 application framework",
      "status": "Accepted",
      "context": "All six existing projects target .NET 10.",
      "decision": "Use .NET 10 for GeoPortal.",
      "consequences": "Track security servicing and verify the SDK selection from the repository root.",
      "components": [
        "api",
        "worker"
      ],
      "sources": [
        "docs/decisions/ADR-002-application-framework.md"
      ]
    },
    {
      "id": "ADR-003",
      "title": "Clean Architecture and six projects",
      "status": "Accepted",
      "context": "The current solution separates Domain, Application, Infrastructure, API, Web and Worker.",
      "decision": "Retain Clean Architecture and the existing six application projects.",
      "consequences": "Keep provider and storage adapters in Infrastructure and runtime wiring in the hosts.",
      "components": [
        "api",
        "application",
        "domain",
        "infrastructure",
        "web"
      ],
      "sources": [
        "docs/decisions/ADR-003-clean-architecture.md"
      ]
    },
    {
      "id": "ADR-004",
      "title": "PostgreSQL 18 and PostGIS 3.7",
      "status": "Accepted",
      "context": "LocalDB is the current provider and the platform will eventually need spatial querying.",
      "decision": "Use PostgreSQL 18 with PostGIS 3.7.",
      "consequences": "Introduce a PostgreSQL schema and verify extension provisioning. The image digest is pending M0.2.",
      "components": [
        "postgres"
      ],
      "sources": [
        "docs/decisions/ADR-004-postgresql-postgis.md"
      ]
    },
    {
      "id": "ADR-005",
      "title": "EF Core 10, Npgsql and NetTopologySuite",
      "status": "Accepted",
      "context": "Persistence is implemented in EF Core and the target database needs spatial type mapping.",
      "decision": "Use EF Core 10 with Npgsql and NetTopologySuite for PostgreSQL spatial mapping.",
      "consequences": "Verify version compatibility, timestamp semantics, spatial type round-trips and the transitive dependency graph. Exact package versions and spatial schema are pending.",
      "components": [
        "ef",
        "postgres"
      ],
      "sources": [
        "docs/decisions/ADR-005-ef-core-npgsql-nettopologysuite.md"
      ]
    },
    {
      "id": "ADR-006",
      "title": "Fresh database and synthetic development data",
      "status": "Accepted",
      "context": "The previous database and uploaded files have separate Windows backups.",
      "decision": "Create a fresh PostgreSQL database with synthetic development data. Preserve the Windows database and backups.",
      "consequences": "Create repeatable synthetic fixtures and restrict resets to the GeoPortal development database. Fixture contents and seed mechanics are pending.",
      "components": [
        "postgres",
        "fixture"
      ],
      "sources": [
        "docs/decisions/ADR-006-synthetic-development-data.md"
      ]
    },
    {
      "id": "ADR-007",
      "title": "Shared configurable local file storage",
      "status": "Accepted",
      "context": "API writes to a relative local root and Worker has no storage registration.",
      "decision": "Use configurable local storage shared by API and Worker.",
      "consequences": "Define the root, permissions, storage key format and failure recovery in M0.3.",
      "components": [
        "storage"
      ],
      "sources": [
        "docs/decisions/ADR-007-shared-local-storage.md"
      ]
    },
    {
      "id": "ADR-008",
      "title": "Dedicated background Worker",
      "status": "Accepted",
      "context": "Geospatial operations can outlast an HTTP request and consume significant CPU or memory.",
      "decision": "Keep a dedicated Worker. Implement actual job processing in v0.4.",
      "consequences": "Define job claims, retries, recovery and idempotency before enabling processing.",
      "components": [
        "worker",
        "claim"
      ],
      "sources": [
        "docs/decisions/ADR-008-dedicated-worker.md"
      ]
    },
    {
      "id": "ADR-009",
      "title": "Docker Compose for the development database",
      "status": "Accepted",
      "context": "The development database needs repeatable provisioning alongside other local projects.",
      "decision": "Use Docker Compose for the GeoPortal development database.",
      "consequences": "Use GeoPortal-owned resources and verify the image digest, volume path and port binding. Service definition is pending.",
      "components": [
        "wsl",
        "postgres"
      ],
      "sources": [
        "docs/decisions/ADR-009-docker-compose.md"
      ]
    },
    {
      "id": "ADR-010",
      "title": "Loopback-only development exposure",
      "status": "Accepted",
      "context": "The API currently lacks authentication and customer ownership checks.",
      "decision": "Restrict development exposure to loopback until appropriate authentication and authorisation exist.",
      "consequences": "Check host publishing, launch profiles and forwarding. Exposure exceptions require approval.",
      "components": [
        "api",
        "postgres"
      ],
      "sources": [
        "docs/decisions/ADR-010-loopback-only.md"
      ]
    },
    {
      "id": "ADR-011",
      "title": "Unit and integration testing",
      "status": "Accepted",
      "context": "The baseline contains no automated test projects.",
      "decision": "Use unit and integration tests.",
      "consequences": "Use synthetic fixtures and isolated resources. Test framework and CI setup are pending.",
      "components": [
        "unit",
        "integration",
        "ci"
      ],
      "sources": [
        "docs/decisions/ADR-011-automated-testing.md"
      ]
    },
    {
      "id": "ADR-012",
      "title": "Codex-assisted branches and independent review",
      "status": "Accepted",
      "context": "The owner wants milestone-based changes with oversight.",
      "decision": "Use GitHub branches and pull requests with independent review for Codex-assisted development.",
      "consequences": "Require authorisation for commits, pushes, merges and releases.",
      "components": [
        "ci"
      ],
      "sources": [
        "docs/decisions/ADR-012-review-workflow.md"
      ]
    },
    {
      "id": "ADR-013",
      "title": "Environment variables and local secrets",
      "status": "Accepted",
      "context": "Future database settings introduce credentials and host-specific configuration.",
      "decision": "Use environment variables and local secrets. Keep credentials out of Git.",
      "consequences": "Publish placeholder templates and ignore local secret files. Runtime bindings and secret delivery details are pending.",
      "components": [
        "wsl",
        "api"
      ],
      "sources": [
        "docs/decisions/ADR-013-secure-configuration.md"
      ]
    },
    {
      "id": "ADR-014",
      "title": "Future AWS Linux deployment",
      "status": "Accepted",
      "context": "Development is moving to Linux and commercial services may require hosted infrastructure.",
      "decision": "Use AWS Linux as the future deployment target.",
      "consequences": "Deployment topology, AWS services, identity and cost controls require later decisions.",
      "components": [
        "target"
      ],
      "sources": [
        "docs/decisions/ADR-014-aws-linux-deployment.md"
      ]
    },
    {
      "id": "ADR-015",
      "title": "Future GDAL integration",
      "status": "Accepted",
      "context": "Future GIS workflows require reading, converting and transforming datasets across formats.",
      "decision": "Integrate GDAL in a later milestone.",
      "consequences": "Choose invocation, packaging, resource limits and format support during the GDAL milestone.",
      "components": [
        "gdal"
      ],
      "sources": [
        "docs/decisions/ADR-015-gdal-integration.md"
      ]
    },
    {
      "id": "ADR-016",
      "title": "PostgreSQL job claims, leases and recovery",
      "status": "Accepted",
      "context": "The API registers Pending jobs. Concurrent Workers need to acquire ownership without holding database transactions during file processing. A stopped or disconnected Worker can leave an incomplete attempt.",
      "decision": "Claim one due Pending job in a short PostgreSQL Read Committed transaction using a row lock with `FOR UPDATE SKIP LOCKED`. Record a unique claim token, an attempt count and a lease deadline from database time. Require committed and live ownership before work begins. Fence renewal, retry, completion and failure with the current token and live lease. Recover expired claims with bounded retries and classify permanent failures separately. Keep enum values 1–4. Use an additive migration and audit the backlog before activation.",
      "consequences": "Queue ordering is approximate under contention. Processing attempts can overlap after lease expiry, so the claim token must fence durable effects. Database leases allow at-least-once attempts and do not prevent duplicate registrations. Recovery must preserve terminal results. PostgreSQL-specific queries and migration behaviour need real database coverage.",
      "components": [
        "claim",
        "postgres",
        "worker"
      ],
      "sources": [
        "docs/decisions/ADR-016-postgresql-job-claims.md"
      ]
    },
    {
      "id": "ADR-017",
      "title": "Private attempt outputs and fenced publication",
      "status": "Accepted",
      "context": "PostgreSQL and local storage commit independently. A crash or stale Worker can leave bytes after ownership changes, and a lost commit acknowledgement can obscure whether the database refers to those bytes.",
      "decision": "Create private, exclusive staging and output paths scoped to the job ID and claim token. Promote on the same filesystem without overwrite, then publish a single relative result pointer through a guarded database transition. Reconcile ambiguous commit outcomes before cleanup. Revalidate input at the managed file-open boundary. Classify missing, inaccessible and indeterminate input using only available evidence. Keep physical paths and raw errors out of API responses.",
      "consequences": "Crashes can leave orphan bytes. Keep ambiguous output until reconciliation establishes ownership and references. Local filesystem trust and durability assumptions must be documented and tested. Start with operator-supervised reconciliation and add automatic cleanup only after a separate safety review.",
      "components": [
        "storage",
        "worker",
        "claim"
      ],
      "sources": [
        "docs/decisions/ADR-017-private-attempt-outputs.md"
      ]
    }
  ],
  "verification": {
    "title": "Testing and CI",
    "description": "Published v0.3.2 passed hosted master CI. Development-branch verification is recorded separately.",
    "topics": [
      [
        "Protected master",
        "Pull requests require the GitHub Actions verify check from app ID 15368 and an up-to-date branch. Zero mandatory approving reviews. Administrator enforcement applies. Bypass, force pushes and deletion are disabled."
      ],
      [
        "M2.2 local evidence",
        "43 unit and 30 PostgreSQL/PostGIS integration tests passed with zero failures or skips. Fresh migration, released-schema upgrade, isolated rollback, queue plans, concurrent ownership and commit reconciliation were verified. The dashboard counts refer to released v0.3.2."
      ],
      [
        "M2.3 local evidence",
        "43 unit and 47 integration tests passed. Isolated tests covered renewal, retries, two Workers, forced process termination, and database pause and restart. Released dashboard counts still refer to v0.3.2."
      ],
      [
        "M2.4 local evidence",
        "50 unit and 65 integration tests passed. Synthetic manifest digest, exact-pointer reconciliation, crash recovery and private orphan cleanup were verified. Published baseline counts are unchanged."
      ],
      [
        "M1.2 independent-review candidate",
        "Local standard build: eight projects, zero warnings and errors. Unit: 43 passed. Isolated PostgreSQL/PostGIS integration: 14 passed. Zero failures and skips. Enforced transitive audit passed. The isolated migration test found no pending EF Core model changes. The dashboard counts remain the hosted v0.3.1 baseline."
      ],
      [
        "Unit tests",
        "43 baseline tests using xUnit. Directly exercise upload rules, managed paths, interrupted copies and database exception classification. Docker is unnecessary."
      ],
      [
        "Integration tests",
        "14 released baseline tests. WebApplicationFactory uses real PostgreSQL/PostGIS via Testcontainers, an ephemeral port, synthetic records, a migrated database per case and a temporary storage root. Integration tests dispose roots and the container."
      ],
      [
        "Build and tests",
        "Run from the repository root. Build before standalone test modes. On a known restricted-environment build failure, record it before using the approved single-node fallback."
      ],
      [
        "Coverage",
        "TRX and Cobertura are written under ignored TestResults. Compare each suite separately because instrumented assemblies differ."
      ],
      [
        "Audit",
        "Full transitive restore fails on high and critical advisories (NU1903/NU1904) and unavailable audit data (NU1900). Advisory listing provides additional evidence."
      ],
      [
        "Hosted CI",
        "PR and master-push triggers run verify on GitHub. Pinned actions, read-only checkout, audited restore, build, both suites, result checks and evidence upload. Release verification is linked on the dashboard."
      ],
      [
        "Verification limits",
        "TestServer differs from Kestrel on wire-level limits. The post-commit interceptor exercises a known commit followed by an exception, not a live network ambiguity."
      ]
    ],
    "commands": "scripts/verify.sh build\nscripts/verify.sh unit\nscripts/verify.sh integration\nscripts/verify.sh coverage\nscripts/verify.sh audit\nscripts/verify.sh verify\n# Approved build fallback\ndotnet build --no-incremental -m:1 -p:UseSharedCompilation=false",
    "sources": [
      "scripts/verify.sh",
      ".github/workflows/verification.yml",
      "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs",
      "global.json",
      "docs/runbooks/automated-verification.md",
      "docs/runbooks/security-audit.md",
      "docs/publication/publication-readiness.md",
      "tests/GeoPortal.IntegrationTests/RequestCancellationTests.cs",
      "docs/milestones/M1.2-architecture-cleanup-implementation.md",
      "docs/runbooks/git-workflow.md",
      "tests/GeoPortal.IntegrationTests/JobClaimTests.cs",
      "tests/GeoPortal.IntegrationTests/JobQueueMigrationTests.cs",
      "docs/milestones/M2.2-queue-schema-and-atomic-claims.md",
      "tests/GeoPortal.IntegrationTests/QueueWorkerTests.cs",
      "tests/GeoPortal.IntegrationTests/JobLifecycleTests.cs",
      "docs/runbooks/worker-operations.md",
      "docs/milestones/M2.3-lease-renewal-retries-and-recovery.md",
      "docs/milestones/M2.4-managed-input-and-result-publication.md",
      "tests/GeoPortal.IntegrationTests/ManagedManifestTests.cs"
    ]
  },
  "learning": [
    {
      "id": "dotnet",
      "title": ".NET 10",
      "explanation": "The SDK builds C# projects and the runtime executes compiled code.",
      "use": "The repository pins the SDK policy for all eight projects.",
      "reference": "global.json",
      "example": "dotnet --version",
      "decision": "ADR-002",
      "test": "scripts/verify.sh",
      "exercise": "Compare the selected SDK with global.json."
    },
    {
      "id": "aspnet",
      "title": "ASP.NET Core",
      "explanation": "A web host dispatches requests to endpoints through middleware.",
      "use": "Api maps controllers and standard error handling.",
      "reference": "GeoPortal.Api/Program.cs",
      "example": "app.MapControllers();",
      "decision": "ADR-002",
      "test": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "exercise": "Trace one route from attribute to action."
    },
    {
      "id": "clean",
      "title": "Clean Architecture",
      "explanation": "Code depends towards stable rules and contracts.",
      "use": "Domain contains entities; adapters live in Infrastructure.",
      "reference": "GeoPortal.slnx",
      "example": "",
      "decision": "ADR-003",
      "test": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "exercise": "Explain why API can see Domain transitively."
    },
    {
      "id": "di",
      "title": "Dependency injection",
      "explanation": "The container constructs services from registered dependencies.",
      "use": "API injects interfaces into controllers and binds them to adapters.",
      "reference": "GeoPortal.Api/Program.cs",
      "example": "builder.Services.AddScoped<IProjectService, ProjectService>();",
      "decision": "ADR-003",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs",
      "exercise": "Trace how the fixture overrides database settings."
    },
    {
      "id": "dtos",
      "title": "DTOs and interfaces",
      "explanation": "A DTO carries data across a boundary and an interface defines available operations.",
      "use": "Customer reads and writes project the existing wire contract into a DTO with explicit empty navigation arrays.",
      "reference": "GeoPortal.Application/Dtos/Customers/CustomerResponseDto.cs",
      "example": "",
      "decision": "ADR-003",
      "test": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "exercise": "Compare the response contract test with the customer DTO and check how related rows stay out of the JSON."
    },
    {
      "id": "async",
      "title": "Async and cancellation",
      "explanation": "An await releases the caller while I/O completes; a token communicates cancellation.",
      "use": "Active API actions pass their request token through services to async EF calls. The upload path keeps its final pre-commit cancellation check and commits without the request token.",
      "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
      "example": "cancellationToken.ThrowIfCancellationRequested();",
      "decision": "ADR-003",
      "test": "tests/GeoPortal.IntegrationTests/RequestCancellationTests.cs",
      "exercise": "Find the commit call and explain why it uses CancellationToken.None."
    },
    {
      "id": "efcore",
      "title": "EF Core",
      "explanation": "The ORM tracks entities and translates queries to database operations.",
      "use": "DbContext maps application tables and relationships.",
      "reference": "GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs",
      "example": "context.UploadedFiles.Add(file);",
      "decision": "ADR-005",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
      "exercise": "Trace ProjectId from CLR model to migration."
    },
    {
      "id": "pg",
      "title": "PostgreSQL",
      "explanation": "A relational database enforces foreign keys and transactional writes.",
      "use": "GeoPortal persists customer, project, upload, job and licence records.",
      "reference": "GeoPortal.Infrastructure/Migrations/20261203120825_InitialPostgreSql.cs",
      "example": "SELECT count(*) FROM \"Projects\";",
      "decision": "ADR-004",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
      "exercise": "Read the FK cascade declarations in the migration."
    },
    {
      "id": "postgis",
      "title": "PostGIS",
      "explanation": "A PostgreSQL extension supplies spatial types and functions.",
      "use": "GeoPortal provisions the extension as a foundation.",
      "reference": "GeoPortal.Infrastructure/Data/GeoPortalDbContext.cs",
      "example": "modelBuilder.HasPostgresExtension(\"postgis\");",
      "decision": "ADR-004",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
      "exercise": "Check how the integration test verifies the extension."
    },
    {
      "id": "nts",
      "title": "NetTopologySuite",
      "explanation": "A .NET geometry library used by the Npgsql provider for spatial mapping.",
      "use": "Provider support is enabled for later work. No spatial columns exist.",
      "reference": "GeoPortal.Infrastructure/Data/DatabaseRegistration.cs",
      "example": "options.UseNetTopologySuite();",
      "decision": "ADR-005",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
      "exercise": "Compare provider registration with migration column types."
    },
    {
      "id": "file-storage-learning",
      "title": "File storage",
      "explanation": "A storage adapter places byte streams in a managed root.",
      "use": "A relative key lets metadata avoid an absolute host path.",
      "reference": "GeoPortal.Infrastructure/Storage/LocalFileStorageService.cs",
      "example": "await storage.SaveAsync(stream, extension, projectId, size, limit, token);",
      "decision": "ADR-007",
      "test": "tests/GeoPortal.UnitTests/LocalFileStorageTests.cs",
      "exercise": "Trace staging, byte checking, atomic placement and key validation."
    },
    {
      "id": "transactions",
      "title": "Transactions and compensation",
      "explanation": "A database transaction can roll back its own changes; compensation addresses external side effects.",
      "use": "UploadedFileService deletes a known unreferenced file and retains it when commit outcome is uncertain.",
      "reference": "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
      "example": "await transaction.CommitAsync(CancellationToken.None);",
      "decision": "ADR-007",
      "test": "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs",
      "exercise": "Contrast the pre-commit and post-commit fault cases."
    },
    {
      "id": "problem",
      "title": "ProblemDetails",
      "explanation": "A standard machine-readable body conveys an HTTP error.",
      "use": "The API returns safe details and classifies provider errors.",
      "reference": "GeoPortal.Api/Errors/ApiErrors.cs",
      "example": "return Problem(statusCode: 404, detail: \"Project not found.\");",
      "decision": "ADR-003",
      "test": "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
      "exercise": "Match 413 and 415 responses to validation exceptions."
    },
    {
      "id": "background",
      "title": "Background services",
      "explanation": "A hosted service runs independently of an HTTP request.",
      "use": "Worker currently emits heartbeat logs. Future claiming is separate.",
      "reference": "GeoPortal.Worker/Worker.cs",
      "example": "builder.Services.AddHostedService<Worker>();",
      "decision": "ADR-008",
      "test": "No Worker-specific automated test",
      "exercise": "Follow the cancellation token in ExecuteAsync."
    },
    {
      "id": "docker",
      "title": "Docker and WSL2",
      "explanation": "WSL2 runs the Linux developer environment; containers package repeatable services.",
      "use": "Compose runs the pinned database and exposes it locally.",
      "reference": "compose.yaml",
      "example": "docker compose ps",
      "decision": "ADR-009",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs",
      "exercise": "Compare the fixed development port with the ephemeral test port."
    },
    {
      "id": "xunit",
      "title": "xUnit",
      "explanation": "Facts cover fixed scenarios; theories run the same rule against multiple inputs.",
      "use": "Both suites use xUnit.",
      "reference": "tests/GeoPortal.UnitTests/UploadPolicyTests.cs",
      "example": "[Theory]\n[InlineData(\"example.geojson\")]",
      "decision": "ADR-011",
      "test": "tests/GeoPortal.UnitTests/UploadPolicyTests.cs",
      "exercise": "Identify a theory and trace each input to its assertion."
    },
    {
      "id": "containers",
      "title": "Testcontainers",
      "explanation": "Tests provision and dispose real services through Docker.",
      "use": "The integration fixture owns test PostgreSQL and checks isolation.",
      "reference": "tests/GeoPortal.IntegrationTests/DatabaseFixture.cs",
      "example": "await container.StartAsync();",
      "decision": "ADR-011",
      "test": "tests/GeoPortal.IntegrationTests/DatabaseIntegrationTests.cs",
      "exercise": "Trace setup and disposal without running a container."
    },
    {
      "id": "actions",
      "title": "GitHub Actions",
      "explanation": "Repository events trigger jobs on hosted runners.",
      "use": "The verify job checks both test suites and publishes evidence.",
      "reference": ".github/workflows/verification.yml",
      "example": "scripts/verify.sh audit",
      "decision": "ADR-011",
      "test": "scripts/verify.sh",
      "exercise": "Find the independent master push trigger and coverage gate."
    },
    {
      "id": "git",
      "title": "Git branching and release management",
      "explanation": "Branches isolate work, pull requests review it and tags identify releases.",
      "use": "GeoPortal records milestone approval and tags the verified merge.",
      "reference": "docs/runbooks/git-workflow.md",
      "example": "git rev-parse v0.3.1^{commit}",
      "decision": "ADR-012",
      "test": ".github/workflows/verification.yml",
      "exercise": "Compare the release tag with the hosted CI commit."
    }
  ],
  "debugging": [
    {
      "id": "debug-host",
      "title": "Host and dependency injection",
      "status": "Implemented",
      "detail": "Inspect API startup registrations and confirm scoped service resolution. Use a synthetic request on loopback. Avoid inspecting or copying secret configuration values.",
      "sources": [
        "GeoPortal.Api/Program.cs",
        "GeoPortal.Infrastructure/Data/DatabaseRegistration.cs",
        "GeoPortal.Infrastructure/Storage/StorageRegistration.cs"
      ]
    },
    {
      "id": "debug-api",
      "title": "API requests and error handling",
      "status": "Implemented",
      "detail": "Set breakpoints in CustomersController.Create, CustomerService.CreateAsync, UploadedFilesController.Upload and ApiErrors.InvalidModel / HandleAsync. Trace DTO validation, request cancellation and final ProblemDetails.",
      "sources": [
        "GeoPortal.Api/Controllers/CustomersController.cs",
        "GeoPortal.Api/Controllers/UploadedFilesController.cs",
        "GeoPortal.Api/Errors/ApiErrors.cs",
        "tests/GeoPortal.IntegrationTests/ApiContractTests.cs",
        "GeoPortal.Infrastructure/Services/CustomerService.cs"
      ]
    },
    {
      "id": "debug-persistence",
      "title": "Service, EF persistence and file storage",
      "status": "Implemented",
      "detail": "Break in ProjectService.CreateAsync, LocalFileStorageService.SaveAsync and UploadedFileService.UploadAsync before SaveChangesAsync and commit. Watch generated relative key, byte counts and commit flags. Use isolated test resources for failure cases.",
      "sources": [
        "GeoPortal.Infrastructure/Services/ProjectService.cs",
        "GeoPortal.Infrastructure/Storage/LocalFileStorageService.cs",
        "GeoPortal.Infrastructure/Services/UploadedFileService.cs",
        "tests/GeoPortal.IntegrationTests/UploadRecoveryTests.cs"
      ]
    },
    {
      "id": "debug-worker",
      "title": "Worker walkthrough",
      "status": "Implemented · scoped manual verification complete",
      "detail": "Start the isolated API, seed a Pending job and step through the Worker claim, managed read, private manifest and fenced completion. Inspect the synthetic database and try a second Worker.",
      "sources": [
        "docs/runbooks/background-processing-debugger-walkthrough.md",
        "GeoPortal.Worker/QueueWorker.cs",
        "docs/milestones/M2.5-end-to-end-verification-and-debugging.md"
      ]
    }
  ],
  "references": [
    "README.md",
    "PROJECT-CONTEXT.md",
    "CHANGELOG.md",
    "docs/architecture/overview.md",
    "docs/architecture/api-compatibility.md",
    "docs/milestones/README.md",
    "docs/publication/v0.3.1-draft.md",
    "docs/publication/v0.1-tag-verification.md",
    "docs/milestones/M1.1-architecture-review.md",
    "docs/milestones/M1.2-architecture-cleanup-plan.md",
    "docs/milestones/M1.2-architecture-cleanup-implementation.md",
    "docs/milestones/M1.3a-local-release-readiness.md",
    "docs/publication/v0.3.2-draft.md",
    "docs/milestones/M2.1-background-processing-architecture.md",
    "docs/milestones/M2-v0.4-implementation-plan.md",
    "docs/milestones/M2.2-queue-schema-and-atomic-claims.md",
    "docs/milestones/M2.3-lease-renewal-retries-and-recovery.md",
    "docs/milestones/M2.4-managed-input-and-result-publication.md",
    "docs/milestones/M2.5-end-to-end-verification-and-debugging.md",
    "docs/runbooks/background-processing-debugger-walkthrough.md",
    "docs/milestones/M2.6a-local-release-candidate.md",
    "docs/publication/v0.4-draft.md",
    "docs/architecture/geojson-geopackage-proposal.md",
    "docs/milestones/M3.1-geojson-processing-plan.md",
    "docs/milestones/M3.2-geojson-validation.md",
    "docs/runbooks/geojson-toolchain.md",
    "docs/milestones/M3.3a-native-toolchain-readiness.md"
  ]
};
