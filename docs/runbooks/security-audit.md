# Dependency security audit

Review package changes and direct and transitive dependencies. Keep NuGet audit enabled and preserve all vulnerability warnings. For an authorised dependency review with a restored solution and reachable audit source, use:

```bash
dotnet list package --vulnerable --include-transitive
dotnet nuget why GeoPortal.Api/GeoPortal.Api.csproj System.Security.Cryptography.Pkcs
```

Use the same check across affected projects. Record SDK, commit, resolved versions, advisories, severity and any feed or cache limitation. Treat existing assets as previous restore evidence. After provider replacement, verify the API, Infrastructure and Worker graphs no longer resolve the SQL Server provider or SqlClient. Check whether Pkcs is still resolved by another chain and record the audit outcome. The [project context](../../PROJECT-CONTEXT.md#security-baseline) identifies current findings and affected projects.

Review Git status and staged candidates for secret, private data and proprietary content exposure. Use redacted findings and never print credential values. Confirm loopback bindings for hosts and published database ports. Wider exposure requires approved authentication and authorisation.
