#!/usr/bin/env bash
# Run from a staged private play_session.py directory.
set -euo pipefail
cd "$(dirname "$0")/../.."
if [[ ! -d sfx && -z "${NWR_SKIP_SFX_GENERATE:-}" ]]; then
    ./dev_info/generate-sfx-pack.sh
fi
exec dotnet NWR.dll "$@"
