#!/usr/bin/env bash
# Compare the engine journeys with their shared Android/browser replays.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
source dev_info/dotnet-env.sh

routes=$(mktemp -d)
finish_routes() {
    local status=$?
    if ((status == 0)); then
        rm -rf -- "$routes"
    else
        printf 'Route checks failed. Generated saves and expected results retained in %s\n' "$routes" >&2
    fi
    exit "$status"
}
trap finish_routes EXIT
export MIDGARD_SEA_RESULT="$routes/sea-result.txt"
export MIDGARD_SEA_RETREAT_RESULT="$routes/retreat-result.txt"
export MIDGARD_SEA_START="$routes/sea.zip"
export MIDGARD_SEA_RETREAT_START="$routes/sea-retreat.zip"
export MIDGARD_WASTELAND_START="$routes/wasteland.zip"
export MIDGARD_WASTELAND_RESULT="$routes/wasteland.txt"
export MIDGARD_MUSPELHEIM_START="$routes/muspelheim.zip"
export MIDGARD_MUSPELHEIM_RESULT="$routes/expected.txt"
export MIDGARD_MUSPELHEIM_VILLAGE="$routes/village.zip"
export MIDGARD_CRYPT_START="$routes/deep.zip"
export MIDGARD_CRYPT_RESULT="$routes/crypt.txt"
export MIDGARD_EYES_START="$routes/eyes.zip"
export MIDGARD_EYES_RESULT="$routes/eyes.txt"
export MIDGARD_EYES_MIXED_START="$routes/mixed.zip"
export MIDGARD_EYES_MIXED_RESULT="$routes/mixed.txt"
export MIDGARD_EYES_TRANSPORT_START="$routes/transport.zip"
export MIDGARD_EYES_TRANSPORT_RESULT="$routes/transport.txt"
export MIDGARD_HAMMER_START="$routes/hammer.zip"
export MIDGARD_HAMMER_RESULT="$routes/hammer.txt"
export MIDGARD_LESSONS_START="$routes/lessons.zip"
export MIDGARD_LESSONS_RESULT="$routes/lessons.txt"
export MIDGARD_ENCHANT_START="$routes/anvil.zip"
python3 dev_info/validate_gameplay.py --compact --fixtures \
    ConjurerRouteTests EarnedHammerTests EyeAcquisitionTests SeaArtifactTests \
    WastelandAccessTests RiverLandingTests MuspelheimRouteTests ThokkRouteTests GeneratedSmithTests \
    | sed '/: warning [A-Z][A-Z]*[0-9]/d'

# Use a new process per journey to isolate global game state. Build Smoke once.
project=project/net11/Mobile/Smoke
dotnet build "$project" --disable-build-servers -c Release --verbosity quiet -clp:ErrorsOnly
replay() {
    dotnet run --project "$project" -c Release --no-build -- "$@"
}
replay --thokk-route
replay --enchant "$MIDGARD_ENCHANT_START"
replay --crypt "$MIDGARD_CRYPT_START"
replay --muspelheim "$MIDGARD_MUSPELHEIM_START"
replay --muspelheim-village "$MIDGARD_MUSPELHEIM_VILLAGE"
replay --sea "$MIDGARD_SEA_START"
replay --sea-retreat "$MIDGARD_SEA_RETREAT_START"
replay --wasteland "$MIDGARD_WASTELAND_START"
replay --river "$MIDGARD_WASTELAND_START"
replay --eyes "$MIDGARD_EYES_START"
replay --eyes-mixed "$MIDGARD_EYES_MIXED_START"
replay --eyes-transport "$MIDGARD_EYES_TRANSPORT_START"
replay --hammer "$MIDGARD_HAMMER_START"
replay --lessons "$MIDGARD_LESSONS_START"
