# Automated verification

Run the following from the repository root. The wrapper resolves the repository root if invoked by path. .NET SDK selection comes from `global.json`. The commands do not install global tools, read the development `.env` or connect to the development database.

```bash
scripts/verify.sh build
scripts/verify.sh unit
scripts/verify.sh integration
scripts/verify.sh all
scripts/verify.sh coverage
scripts/verify.sh audit
scripts/verify.sh verify
```

Build before using the standalone test commands. The tests consume the built Debug configuration and accept additional `dotnet test` arguments. If the standard build exits without diagnostics in a restricted environment, record that result and use `dotnet build --no-incremental -m:1 -p:UseSharedCompilation=false` before running tests. Coverage writes TRX and per-suite Cobertura XML under ignored `TestResults/coverage`.

## Database isolation

Integration tests require a working Docker daemon and access to the pinned Linux amd64 PostGIS image when it is not cached. Docker unavailability fails the integration suite. Use the unit command for Docker-independent work. Testcontainers generates a container identity and host port. The fixture uses a random test password, an isolated database per case, explicit migration application and an isolated storage root. It checks the resolved API database and storage settings before making requests. The test fixture rejects the development database port 5435 and never loads the development connection string.

The database cases share one test container in one xUnit collection and run sequentially. The recovery test pauses and resumes only that container. This keeps the randomly mapped port stable while PostgreSQL is unavailable. Each case uses a distinct database and storage root. Temporary roots are removed on host disposal and the test databases disappear with the container. Testcontainers also manages its resource reaper. Never use global Docker cleanup for failing tests.

## CI and dependency policy

The workflow runs for pull requests and pushes to `master`, the default branch verified against remote HEAD. It uses the SDK pin, read-only repository permissions and checkout without credential persistence. It runs both suites and requires executed test results and coverage from both. TRX and Cobertura outputs are published separately. M0.5 owns remote execution verification.

Action releases were checked against their public Git refs. The workflow pins Checkout v5.0.0, Setup .NET v5.0.0 and Upload Artifact v6.0.0. Each verified manifest uses Node 24. No deployment steps or repository secrets are used.

`scripts/verify.sh audit` restores with full transitive auditing, promotes NU1903 and NU1904 to errors, and treats NU1900 as a failure to obtain audit evidence. It then lists vulnerability findings. The list command reports advisories and is not itself a vulnerability gate. The CI restore enforces the same policy.

## Test dependencies

Both test projects reference stable xUnit 2.9.3, Visual Studio runner 3.1.5, Microsoft.NET.Test.Sdk 18.0.1 and Coverlet collector 6.0.4. The unit project references Infrastructure and the installed ASP.NET Core shared framework for in-memory configuration. The integration project references API and adds Microsoft.AspNetCore.Mvc.Testing 10.0.15 and Testcontainers.PostgreSql 4.11.0. A direct test-only SSH.NET 2026.0.0 reference overrides the vulnerable Testcontainers transitive version. No application project gained test dependencies.

## Verification limits

The application’s global body limit and multipart buffering remain as designed in M0.3. Tests verify a small configured file limit and request-body limit. TestServer verifies the response for a known oversized request and does not reproduce every Kestrel wire-level or chunked-request behaviour. Large multipart requests can spool to disk. Revisit per-route limits, load and buffering before wider exposure.

The file checks cover size and path validation. They do not establish same-size content integrity in production. The post-commit interceptor simulates an error observed by the caller after a known successful database commit and verifies file retention. It does not reproduce a real network-level ambiguous commit, host crash or power loss. Review proxy-based fault injection and manual reconciliation procedures before designing automation.
