#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
command -v dotnet >/dev/null || { echo ".NET SDK is required." >&2; exit 1; }

run_tests() {
    dotnet test "$1" --no-build --no-restore "${@:2}"
}

audit_restore() {
    dotnet restore GeoPortal.slnx -m:1 -p:NuGetAuditMode=all -warnaserror:NU1900,NU1903,NU1904
}

audit() {
    audit_restore
    dotnet list package --vulnerable --include-transitive
}

case "${1:-verify}" in
    build) dotnet build --no-incremental ;;
    unit) run_tests tests/GeoPortal.UnitTests "${@:2}" ;;
    integration) run_tests tests/GeoPortal.IntegrationTests "${@:2}" ;;
    all) run_tests GeoPortal.slnx "${@:2}" ;;
    coverage) run_tests GeoPortal.slnx --collect 'XPlat Code Coverage' --results-directory TestResults/coverage --logger trx "${@:2}" ;;
    restore) audit_restore ;;
    audit) audit ;;
    verify)
        audit
        dotnet build --no-incremental --no-restore
        run_tests GeoPortal.slnx --logger trx --results-directory TestResults/verification
        ;;
    *)
        echo "Usage: $0 {build|unit|integration|all|coverage|restore|audit|verify}" >&2
        exit 2
        ;;
esac
