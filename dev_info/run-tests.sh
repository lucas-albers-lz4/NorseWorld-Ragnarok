#!/usr/bin/env bash
# Run Tier B and Tier C with the .NET 11 SDK.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
source ./dev_info/dotnet-env.sh

main() {
    # Journal and ghost tests use fixed filenames in Path.GetTempPath().
    nwr_test_tmp="$(mktemp -d)"
    trap 'rm -rf -- "$nwr_test_tmp"' EXIT
    export TMPDIR="$nwr_test_tmp"

    if [[ -f dev_info/net11.py ]]; then
        python3 -B dev_info/net11.py
    fi
    if [[ "${1:-}" == "--build-only" ]]; then
        return
    fi

    echo "Tier B: NWR.Tests (engine and serialization tests) ..."
    if [[ "${1:-}" == "--fixtures" ]]; then
        dotnet NWR.Tests.dll "$@"
        return
    fi
    dotnet NWR.Tests.dll
    echo

    echo "Tier C: integration scenarios (--all) ..."
    dotnet NWR.Tests.dll --all

    echo
    echo "All tests passed."
}

main "$@"
