#!/usr/bin/env bash
# Build incrementally in a checkout. Private play sessions already have a staged runtime.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
source ./dev_info/dotnet-env.sh
if [[ -f dev_info/net11.py ]]; then
    python3 -B dev_info/net11.py --desktop
fi
# Reuse locally available assets.
if [[ -d "./nwr-dist-v0.11.0-win/sfx" && ! -e "./sfx" ]]; then
    ln -sf "./nwr-dist-v0.11.0-win/sfx" "./sfx"
fi
if [[ -d "./nwr-dist-v0.11.0-win/songs" && ! -e "./songs" ]]; then
    ln -sf "./nwr-dist-v0.11.0-win/songs" "./songs"
fi

if [[ ! -d sfx && -z "${NWR_SKIP_SFX_GENERATE:-}" ]]; then
    ./dev_info/generate-sfx-pack.sh
fi
exec dotnet NWR.dll "$@"
