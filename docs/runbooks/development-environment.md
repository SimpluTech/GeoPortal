# Development environment

Use Ubuntu 24.04 on WSL2 with the checkout on the Linux filesystem. Open the checkout through VS Code Remote WSL where applicable. Confirm the SDK and repository before building.

```bash
pwd
git status --short --branch
dotnet --list-sdks
dotnet --version
dotnet build --no-incremental
```

The repository requests SDK 10.0.115. The `latestPatch` policy permits installed servicing patches in the same 10.0.1xx feature band at or above the pin. Stable SDK selection excludes prereleases and does not automatically advance the feature band, minor or major version.

The API requires PostgreSQL configuration. Follow the [database migration runbook](database-migration.md) to start the loopback database, restore the local EF Core tool, apply migrations and run the API. Use the ignored local configuration and synthetic data.

The Worker emits a heartbeat and Web serves template pages. Keep their development listeners on loopback. Verify HTTPS certificate trust for HTTPS profiles. Export the same absolute `Storage__UploadRootPath` for API and Worker. See the [storage runbook](storage-and-uploads.md) for configuration and local integrity checks. Expanded launch tooling is a subsequent milestone.

Run the [automated verification commands](automated-verification.md) for local build, isolated tests, coverage and audit.
