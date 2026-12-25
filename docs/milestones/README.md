# Milestone register

[v0.4 — Background Processing](https://github.com/SimpluTech/GeoPortal/releases/tag/v0.4) is the latest published prerelease. v0.5 GeoJSON to GeoPackage has local synthetic orchestration. Native conversion remains pending.

| Stage | Scope | Status |
|---|---|---|
| M0.0 | Baseline review | Complete and accepted |
| [M0.1](M0.1-project-foundation.md) | Project foundation and governance | Complete and independently approved |
| [M0.2](M0.2-postgis-migration.md) | PostgreSQL/PostGIS database migration | Complete and independently approved |
| [M0.3](M0.3-storage-api.md) | Storage and API hardening | Complete and independently approved |
| [M0.4](M0.4-automated-verification.md) | Automated Testing and Development Tooling | Complete and independently approved |
| [M0.5A](M0.5a-local-release-readiness.md) | Local Release Readiness | Complete and approved for a local commit |
| M0.5B | Controlled publication and hosted verification | Complete |
| M0.5C | Final merge and v0.3.1 release | Complete |
| [M1.1](M1.1-architecture-review.md) | Architecture review | Accepted |
| [M1.2](M1.2-architecture-cleanup-implementation.md) | Architecture cleanup | Accepted |
| [M1.3A](M1.3a-local-release-readiness.md) | Local release readiness | Complete |
| M1.3B | Branch publication and hosted verification | Complete |
| M1.3C | Merge and v0.3.2 publication | Complete |
| Governance | Protected master and required GitHub Actions verification | Complete |
| [M2.1](M2.1-background-processing-architecture.md) | Background processing architecture | Accepted |
| [M2.2](M2.2-queue-schema-and-atomic-claims.md) | Queue schema and atomic claims | Accepted |
| [M2.3](M2.3-lease-renewal-retries-and-recovery.md) | Lease renewal, retries and recovery | Accepted |
| [M2.4](M2.4-managed-input-and-result-publication.md) | Managed input, manifest and fenced publication | Accepted |
| [M2.5](M2.5-end-to-end-verification-and-debugging.md) | End-to-end compatibility and debugger walkthrough | Accepted by the owner on 6 December 2026 |
| [M2.6A](M2.6a-local-release-candidate.md) | Local release candidate preparation | Accepted |
| M2.6B–C | Publication, protected merge and hosted CI | [v0.4 published](https://github.com/SimpluTech/GeoPortal/releases/tag/v0.4) |
| [M3.1](M3.1-geojson-processing-plan.md) | v0.5 architecture and implementation plan | Accepted |
| [M3.2](M3.2-geojson-validation.md) | Bounded GeoJSON validation and process foundation | Accepted |
| [M3.3A](M3.3a-native-toolchain-readiness.md) | GDAL pin, native isolation, topology and binary output design | Architecture and technical direction accepted |
| [M3.3B0](M3.3b0-toolchain-verification.md) | Pinned toolchain and isolation verification | Investigation complete and accepted. Conversion remains blocked |
| [M3.3B1](M3.3b1-rootless-feasibility.md) | Rootless runner feasibility and remediation plan | Feasibility and dedicated rootless Podman choice accepted |
| [M3.3B2](M3.3b2-podman-provisioning.md) | Package inventory and provisioning preparation | Preparation accepted |
| [M3.3B3](M3.3b3-package-installation.md) | Stage A package installation preflight | Preflight accepted. No packages installed |
| [M3.3B3R](M3.3b3r-package-remediation.md) | Package side effects, CVE review and revised Stage A | Remediation plan and disposable VM architecture accepted |
| [M3.3B4](M3.3b4-vm-preparation.md) | Hyper-V and Ubuntu VM qualification preparation | VM configuration accepted |
| [M3.3B5](M3.3b5-hyperv-preflight.md) | Hyper-V preflight and exact provisioning commands | Superseded by the AWS lab decision. Historical evidence retained |
| [M3.3C1](M3.3c1-aws-native-lab.md) | AWS lab discovery, architecture and cost | Design and cost baseline |
| [M3.3C2](M3.3c2-aws-lab-reconciliation.md) | Owner-provisioned AWS lab reconciliation | Historical account mismatch resolved in C3 |
| [M3.3C3](M3.3c3-aws-discovery-recovery.md) | Correct-account AWS discovery | Stopped lab verified. Security qualification pending |
| [M3.3C4](M3.3c4-rootless-runtime-security.md) | Rootless runtime security decision | Deferral recommended. Owner review pending |
| [M3.3C5](M3.3c5-iam-hardening-review.md) | Lab IAM hardening change review | Design baseline. Owner cutover recorded in C6 |
| [M3.3C6](M3.3c6-iam-cutover-evidence.md) | IAM cutover and SSM connectivity evidence | Cutover recorded. Lab stopped. Renewal and containment checks pending |
| [M3.3C7](M3.3c7-ec2-metadata-preflight.md) | EC2 metadata hop-limit preflight | Historical preflight and rollback |
| [M3.3C7 completion](M3.3c7-ec2-metadata-completion.md) | Metadata hardening and live connectivity evidence | Hop limit 1 applied. Lab stopped. Runner containment pending |
| [M3.4A](M3.4a-local-conversion-orchestration.md) | Local conversion orchestration with a synthetic executor | Accepted. Native conversion pending |
| [M3.4B](M3.4b-standalone-2d-topology-validation.md) | Standalone bounded XY topology validation | Accepted |
| [M3.4C](M3.4c-geopackage-verification-private-staging.md) | Bounded GeoPackage verification and private staging | Accepted |
| [M3.4D](M3.4d-synthetic-handoff-fidelity.md) | Synthetic handoff and input/output fidelity | Accepted |
| [M3.4E](M3.4e-closed-writer-transfer-design.md) | Closed-writer transfer and isolation design | Design accepted. No runtime execution |
| [M3.4F](M3.4f-closed-synthetic-transfer.md) | Standalone closed synthetic fixture transfer | Accepted |
| [M3.4G](M3.4g-minimal-synthetic-supervisor.md) | Minimal synthetic supervisor and proposed first validation release | Accepted |
| [M3.5A](M3.5a-geojson-validation-feature.md) | Check GeoJSON API, Web page and JSON download | Local development implementation for review |
| [M3.5B](M3.5b-restricted-client-pilot.md) | Restricted validation pilot | Implemented. External pilot pending |
| [M3.5C](M3.5c-aws-oidc-pilot-preparation.md) | AWS and OIDC pilot preparation | Owner reports Web infrastructure proof passed. Instance stopped |
| [M4.2](M4.2-safe-worker-execution.md) | Safe Worker execution lifecycle for genuine GeoJSON → DXF jobs | Local implementation for review. No DXF output |
| M3.3B and remaining stages through M3.6 | Native conversion through release | Pending separate authorisation |

## Future roadmap

Future milestones remain subject to review and approval.

| Version | Theme |
|---|---|
| v0.4 | Background job processing |
| v0.5 | GeoJSON processing |
| v0.6 | [M4.1](M4.1-dxf-job-contract.md) GeoJSON → DXF registration and [M4.2](M4.2-safe-worker-execution.md) safe Worker execution without conversion. Reorders the authentication and authorisation roadmap. Later work requires approval |
| v0.7 | GDAL integration |
| v0.8 | Spatial data platform |
| v0.9 | Web application and deployment |
| v1.0 | Functional MVP |
| v1.x | Commercial GIS and CAD services |
| v2.x | Multi-tenant SaaS platform |
