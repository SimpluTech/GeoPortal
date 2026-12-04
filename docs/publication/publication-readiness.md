# v0.3.1 publication readiness

## Public repository safety

The review covered the tracked release tree and 13 commits reachable from normal local branches, remote-tracking refs and milestone tags, including 259 distinct file blobs. Tool-internal refs, reflogs and unreachable objects were outside the publication scope. The scan examined filenames and common credential patterns without recording secret values. Its sole credential-assignment candidate was the required environment-variable interpolation in Compose. The path scan candidates were application source under Uploads and Storage. No checked-in environment secrets, private keys, database dumps, runtime uploads, generated build output or proprietary dataset files were identified by these checks. This is a targeted scan and rights review remains necessary.

Tracked contact-like strings matched reserved example addresses. Git commit metadata contains three distinct author or committer email values. Publishing the migration history exposes those values to readers. On 4 December 2026 the owner approved retaining and publishing both historical Streetwise and current SimpluTech Git attribution. Existing history is preserved and new commits use the configured SimpluTech identity. The review did not inspect external repository secrets, forks, issues, private files, or inaccessible remote objects.

Git ignores local environment files, storage, uploads, test results and review archives. Keep the review ZIP and raw local runner data out of the repository and public release assets.

## Licence and third-party notices

The owner confirmed that GeoPortal remains public and first-party code stays under default copyright. There is no general open-source licence grant for first-party code. Third-party components retain their respective licences. Future first-party licensing arrangements may be considered separately. The owner confirmed preservation of public visibility after the transfer to [SimpluTech/GeoPortal](https://github.com/SimpluTech/GeoPortal). The configured SSH remote was verified locally. Repository organisation and legal copyright ownership are separate matters. [GitHub licensing guidance](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/licensing-a-repository)

| Redistributed component | Verification and notice |
|---|---|
| Bootstrap 5.3.3 | All 44 vendored files match the official npm distribution byte for byte. Existing CSS and JavaScript headers identify the MIT licence. The full authentic notice is now included. |
| Popper 2.11.8 | The Bootstrap 5.3.3 upstream lockfile resolves this version. All 55 Popper modules embedded in the bundle source map match the official package. The full MIT notice is included for the bundled code. |
| Bootstrap Icons | The three inline navigation path definitions match the official 1.10.5 distribution and are present in Microsoft's Blazor template package. Matching source establishes the icon provenance. The original standalone icon version used by the template is not recorded in GeoPortal. The official matching MIT notice is included. |
| ASP.NET Core Blazor template assets | The favicon and five inline SVG assets match Microsoft.DotNet.Web.ProjectTemplates 10.0.15, including the Bootstrap Icons noted above. The ASP.NET Core MIT notice is included. |

No other separately vendored frontend library was found under the committed Web assets. These are redistribution notices for assets shipped in the repository. Ordinary NuGet dependencies resolve from package feeds and are outside this vendored asset inventory. Review their applicable terms separately if distributing built binaries or bundling dependencies. [Full third-party notices](../../THIRD-PARTY-NOTICES.md)

## Documentation readiness

The setup, storage, API compatibility, migrations and verification runbooks cover the development workflow. The clean-clone checks established that restore, the standard build, both test suites and explicit migration commands work from committed files. Fresh database verification used a temporary Compose override for a dynamic loopback port so the documented development port and resources stayed untouched. The README points readers to database configuration and migration before launching the API. The changelog remains Unreleased. Manual debugger walkthroughs are deferred by the owner to a later functional milestone.

## GitHub Actions readiness

| Area | Reviewed configuration and evidence |
|---|---|
| Triggers | All pull requests and pushes to `master`. Pre-transfer read-only discovery confirmed `master` as the default branch. The owner verified migrated references separately. A migration-branch push alone will not trigger this workflow. |
| Runner and tools | Ubuntu 24.04, a 20-minute job timeout, and SDK selection through `global.json`. Checkout, Setup .NET and Upload Artifact use verified immutable Node 24 release pins. |
| Access | Read-only repository permissions and checkout without persisted credentials. No repository secret inputs, privileged PR target trigger or deployment steps are configured. |
| Dependency gate | Full transitive restore fails for NU1903 and NU1904 and fails closed on audit data errors (NU1900). The separate listing reports findings. The same local gate passed across all eight projects. |
| Build and tests | Build, unit suite and isolated Docker/PostGIS suite are separate steps. The result gate demands executed tests and coverage for both. The local standard build and complete test suite passed in the clean clone. |
| Outputs | The workflow publishes scoped TRX and Cobertura artefacts, including available artefacts after failures. Review hosted logs and artefacts for unexpected values and confirm retention and visibility before expanding distribution. |
| Hosted verification | YAML, pins and local commands were checked. A GitHub runner has not executed the workflow. Runner Docker access, registry and NuGet connectivity, the exact CI build flags, artefact upload, check names and branch protection remain unverified on GitHub. |

After separate M0.5B authorisation, verify an actual pull-request run and both artefacts, and confirm the required check policy before merging or releasing. Local M0.5A approval is complete. Public release awaits separate M0.5B authorisation, hosted CI evidence and release approval. The [historical tag verification](v0.1-tag-verification.md) records the separate M0.5B restoration gate.
