#!/usr/bin/env bash
# Build a fresh static tree. Publishing is a separate, explicit git push.
set -euo pipefail
destination="${1:?Usage: build-pages.sh NEW_DIRECTORY}"
mkdir -- "$destination"
destination=$(realpath "$destination")
cd "$(dirname "$0")/.."
revision=$(git rev-parse HEAD)
git diff --quiet HEAD || { echo "Commit tracked edits before building Pages." >&2; exit 1; }
./dev_info/ensure-sibling-libs.sh
build=$(mktemp -d)
trap 'rm -rf -- "$build"' EXIT
(
    cd project/net11/Mobile
    dotnet publish Browser/Browser.csproj -c Release --disable-build-servers -o "$build"
)
# Pages serves the original URLs. Keep the complete offline manifest intact.
rsync -a --exclude='*.br' --exclude='*.gz' "$build/wwwroot/" "$destination/"
# Older clients cache importScripts independently. Ship the matching asset
# list with the worker so an upgrade cannot reinstall a stale manifest.
worker="$destination/service-worker.js"
grep -Fxq 'importScripts("./service-worker-assets.js");' "$worker"
{
    cat "$destination/service-worker-assets.js"
    printf '\n'
    grep -Fxv 'importScripts("./service-worker-assets.js");' "$worker"
} > "$build/worker.js"
mv "$build/worker.js" "$worker"
touch "$destination/.nojekyll"
cp LICENSE "$destination/"
printf 'NorseWorld Midgard prototype\nSource and build instructions: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/tree/%s/project/net11/Mobile\n' "$revision" > "$destination/SOURCE.txt"
test -f "$destination/_framework/blazor.webassembly.js"
