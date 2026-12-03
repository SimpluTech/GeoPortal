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

The current API requires SQL Server configuration to use its database endpoints. The Worker is a heartbeat and Web serves a template. When a milestone authorises launching those hosts, use `dotnet run --project GeoPortal.Api`, `dotnet run --project GeoPortal.Worker` or `dotnet run --project GeoPortal.Web` as appropriate. Use loopback, and verify HTTPS certificate trust in the relevant client when using an HTTPS profile.

## Pending M0.2 and later

The [environment template](../../.env.example) documents proposed settings and is not loaded by the current application. Use a private ignored file or local secret store when the runtime configuration exists. Before starting a service, verify that the proposed bindings are free, including WSL, Windows and Docker forwarding, and verify the image digest. PostgreSQL 18 uses a volume at `/var/lib/postgresql`. GeoPortal will own its own Compose project, network, volume and shared storage root. Use synthetic data and GeoPortal-only names. The PostgreSQL bootstrap, EF CLI and reset commands will be documented when their configuration exists.
