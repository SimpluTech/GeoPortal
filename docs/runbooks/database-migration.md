# Initialise the development database

Run these commands from the GeoPortal checkout in WSL. Check that loopback port 5435 is free and that the `geoportal` Compose resources belong to this checkout. The pinned Linux amd64 image mounts the `geoportal_db-data` volume at `/var/lib/postgresql`. PostgreSQL 18 stores its cluster in the versioned directory beneath that mount.

## Configure and start

Create `.env` from [the template](../../.env.example) if the file does not exist. Restrict its permissions to the owner and set `POSTGRES_PASSWORD` to a unique, randomly generated secret, for example 64 hexadecimal characters. The file is ignored by Git. Keep the database and user values unless a separate local configuration is required. The image initialises them on the first start with an empty volume. Editing the file later does not rotate the existing database password.

```bash
docker compose --project-name geoportal --env-file .env config --quiet
docker compose --project-name geoportal --env-file .env up -d --wait db
docker compose --project-name geoportal --env-file .env ps db
docker compose --project-name geoportal --env-file .env port db 5432
docker compose --project-name geoportal --env-file .env exec -T db sh -c \
  'psql -X -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "SHOW server_version; SELECT postgis_lib_version();"'
```

The port command should return `127.0.0.1:5435`. Avoid logging the resolved Compose environment.

## Apply migrations explicitly

Supply `ConnectionStrings__DefaultConnection` to both the EF tooling and API. Compose reads `.env` automatically, while ASP.NET Core reads its own configuration providers. For a private Bash session with simple shell-safe values from the template and a hexadecimal password, use the following. Keep shell tracing disabled.

```bash
source ./.env
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5435;Database=${POSTGRES_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}"

dotnet tool restore
dotnet ef dbcontext info --project GeoPortal.Infrastructure --startup-project GeoPortal.Api
dotnet ef migrations list --project GeoPortal.Infrastructure --startup-project GeoPortal.Api
dotnet ef migrations script --idempotent --project GeoPortal.Infrastructure --startup-project GeoPortal.Api
dotnet ef database update --project GeoPortal.Infrastructure --startup-project GeoPortal.Api
dotnet ef migrations has-pending-model-changes --project GeoPortal.Infrastructure --startup-project GeoPortal.Api
```

The migration creates Customers, Projects, UploadedFiles, ConversionJobs, Licences and EF migration history. The model registers PostGIS and the provider maps NetTopologySuite types. The initial schema has no spatial business columns. Timestamps represent UTC instants using PostgreSQL `timestamp with time zone`. Clients supplying timestamps should use UTC. Startup does not apply migrations.

## Launch and stop

From the repository root, set the shared storage root before starting the API or Worker. See the [storage runbook](storage-and-uploads.md).

```bash
export Storage__UploadRootPath="$PWD/storage"
ASPNETCORE_ENVIRONMENT=Development dotnet run --project GeoPortal.Api --no-launch-profile -- --urls http://127.0.0.1:5090
```

Swagger UI is available at `http://127.0.0.1:5090/swagger/` in Development. Keep the unauthenticated API on loopback and use identifiable synthetic data. The HTTP smoke profile is local only. Stop the API with Ctrl-C, then unset `ConnectionStrings__DefaultConnection` and `POSTGRES_PASSWORD` when finished. Stop the database without deleting its volume:

```bash
docker compose --project-name geoportal --env-file .env stop db
```

A subsequent `up -d --wait db` reuses the volume. Keep development backups separate from Git. A database backup alone does not capture uploaded file bytes. See [recovery and backup](recovery-and-backup.md). The historical SQL Server source and migrations remain available through `git show v0.3-upload-pipeline:<path>` or a separate checkout of that tag. The Windows database and files are preserved independently.

## [M4.1 job classification](../milestones/M4.1-dxf-job-contract.md)

Stop old hosts before applying 20261216230945_ConversionJobKind. All previous jobs default to synthetic. Downgrade is blocked while any genuine job exists. Keep the upgraded schema and preserve the rows if this occurs.

## [M4.2 genuine job processing](../milestones/M4.2-safe-worker-execution.md)

Stop all old API and Worker binaries before applying `ConversionJobKindProcessing`. It replaces the Kind check so a genuine row may be Pending, Processing or Failed, must stay geojson to dxf and may never be Completed or have an output path. After it, an unfiltered pre-M4.1 claim query could lease a genuine row, so do not run mixed versions. Downgrade takes an exclusive lock and is refused while any genuine row has been leased, retried or finished. Apply it only to disposable synthetic databases in this milestone.
