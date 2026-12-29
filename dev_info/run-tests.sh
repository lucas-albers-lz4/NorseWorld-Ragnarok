#!/usr/bin/env bash
# Build and run Tier B (NUnit) + Tier C (headless integration scenarios).
# No SDL, no sound — safe for CI on Linux/Mono.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PROJECT="$ROOT/project"
BUILD="$PROJECT/bin/Release"
TESTS="$PROJECT/NWR.Tests/bin/Release"

require_cmd() {
    if ! command -v "$1" >/dev/null 2>&1; then
        echo "Missing required command: $1" >&2
        exit 1
    fi
}

stage_runtime() {
    cp -f "$BUILD/NWR.exe" "$BUILD/BSLib.dll" "$BUILD/ZRLib.dll" "$ROOT/"
    cp -f "$TESTS/NWR.Tests.exe" "$TESTS/Jint.dll" "$TESTS/nunit.framework.dll" "$ROOT/"
    if [[ -f "$PROJECT/NWR.Harness/bin/Release/NWR.Harness.exe" ]]; then
        cp -f "$PROJECT/NWR.Harness/bin/Release/NWR.Harness.exe" "$ROOT/"
    fi
}

main() {
    require_cmd mono
    require_cmd xbuild
    "$ROOT/dev_info/ensure-sibling-libs.sh"

    # Journal and ghost tests use fixed filenames in Path.GetTempPath().
    nwr_test_tmp="$(mktemp -d)"
    trap 'rm -rf -- "$nwr_test_tmp"' EXIT
    export TMPDIR="$nwr_test_tmp"

    echo "Building Release ..."
    (cd "$PROJECT" && xbuild NWR.sln /p:Configuration=Release /verbosity:quiet)

    stage_runtime
    cd "$ROOT"
    if [[ "${1:-}" == "--build-only" ]]; then
        return
    fi

    echo "Tier B: NWR.Tests (engine and serialization tests) ..."
    if [[ "${1:-}" == "--fixtures" ]]; then
        mono NWR.Tests.exe "$@"
        return
    fi
    mono NWR.Tests.exe
    echo

    echo "Tier C: integration scenarios (--all) ..."
    mono NWR.Tests.exe --all

    echo
    echo "All tests passed."
}

main "$@"
