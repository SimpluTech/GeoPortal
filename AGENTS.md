# GeoPortal agent instructions

GeoPortal is SimpluTech's geospatial platform for GIS file processing, spatial extraction, CRS transformations, GIS and CAD conversion, and eventual commercial services. Deliver it incrementally.

## Before working

Read [project context](PROJECT-CONTEXT.md), the [relevant ADRs](docs/decisions/README.md) and the [authorised milestone](docs/milestones/README.md). Verify the baseline and worktree, preserve user changes and report unexpected differences. Do not change accepted ADRs without owner approval or implement work outside the authorised milestone. Treat proposals and future roadmap entries as pending.

## Architecture and environment

Develop on WSL2 Ubuntu 24.04 with the repository's .NET 10 SDK policy. Keep the six existing application projects. Domain owns entities and rules. Application owns use-case contracts and DTOs and depends on Domain. Infrastructure depends inward and owns EF Core and storage adapters. API and Worker compose those services. Keep HTTP and UI concerns in their hosts. See the [architecture overview](docs/architecture/overview.md).

The approved destination is PostgreSQL 18/PostGIS 3.7 through development Compose, EF Core 10 with Npgsql/NTS, shared configurable local storage and synthetic data. The dedicated Worker starts real processing in v0.4. AWS Linux and GDAL are future work. Preserve the Windows installation and backups. Keep GeoPortal resources separate from other projects.

## Implementation

Follow existing naming, nullable annotations and formatting. Use DTOs at boundaries, validate inputs, and keep side effects and provider details out of Domain. Prefer small changes and reuse existing contracts where they preserve behaviour. Preserve existing functionality unless a change is explicitly approved. Propagate cancellation through I/O and account for partial failure and retries. Return consistent client-safe errors and use structured logs with useful identifiers. Keep credentials, private paths and raw client data out of diagnostics.

Use environment variables and local secrets. Do not expose unauthenticated services publicly. Do not commit secrets, customer data or proprietary datasets. Do not introduce Streetwise Maps proprietary source code, configuration or licensed data. Use synthetic test data and isolated resources.

## Verification and documentation

Run relevant builds and approved tests. Cover changed rules with unit tests and database, file and host boundaries with integration tests when those suites are available or in scope. Check negative and failure paths. Review direct and transitive dependencies for changes and audit affected projects using the [security runbook](docs/runbooks/security-audit.md). Do not suppress security warnings. Report baseline warnings separately from regressions.

Write documentation in plain British English. Update affected architecture, runbooks, milestone status, README and changelog where appropriate. Label current functionality, accepted target architecture and pending implementation distinctly. Document commands and verify links and examples.

Update the [interactive knowledge base](docs/interactive/README.md) during future milestones when architecture, endpoints, entities or schema, execution flows, tests, accepted or superseded ADRs, milestone completion or published releases change. Keep source code and Markdown authoritative, preserve stable interactive IDs, and regenerate and validate the offline data to prevent drift.

## Review and definition of done

Use the authorised branch, review the full diff and prepare milestone evidence for independent review. Follow the [Git workflow](docs/runbooks/git-workflow.md). GeoPortal uses the public SimpluTech/GeoPortal repository. Use the dedicated SimpluTech identity and authentication for authorised GitHub work. Do not commit, push, merge or release without authorisation. Use an approved feature branch and pull request into protected master. The PR must be up to date and pass the GitHub Actions `verify` check from app ID 15368. GitHub requires zero approving reviews. Owner approval still applies. Administrator enforcement is enabled and bypass, force pushes and deletion are disabled.

A milestone is ready for review when its acceptance criteria have been checked, existing functionality is preserved within approved changes, builds and tests have recorded results, security effects are reviewed, docs match implementation, and the worktree contains only expected changes and ignored local artefacts.

Report baseline and branch, scope, files and decisions, verification commands and results, build and audit findings, acceptance status, assumptions, limitations, blockers and deviations. Include any authorised review artefact and identify the next approval boundary.
