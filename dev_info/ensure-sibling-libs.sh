#!/usr/bin/env bash
# The solution resolves BSLib and ZRLib beside the game checkout.
set -euo pipefail

libs_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"

ensure_library() (
    local name="$1" revision="$2"
    local target="$libs_dir/$name" project="$name/$name.csproj"
    local staging current

    if [[ ! -e "$target" && ! -L "$target" ]]; then
        # Publish only complete checkouts. A failed fetch can be retried.
        staging="$(mktemp -d "$libs_dir/.nwr-$name.XXXXXXXX")"
        trap 'rm -rf -- "$staging"' EXIT
        echo "Fetching $name at $revision ..."
        git init -q "$staging"
        git -C "$staging" remote add origin "https://github.com/Serg-Norseman/$name.git"
        git -C "$staging" fetch --depth 1 origin "$revision"
        git -C "$staging" checkout --detach "$revision"
        [[ -f "$staging/$project" ]]
        mv -nT -- "$staging" "$target"
    fi

    if [[ ! -f "$target/$project" ]]; then
        echo "Missing $target/$project. Leaving the existing path untouched." >&2
        exit 1
    fi
    current="$(git -C "$target" rev-parse --verify HEAD 2>/dev/null || echo unknown)"
    if [[ "$current" != "$revision" ]]; then
        echo "Using existing $target at $current. Tested revision is $revision." >&2
    fi
)

ensure_library BSLib 30a4d1f241de0bf2d5192c67d2afcf09d443c87d
ensure_library ZRLib ea2d16d88a9312a9f9b14c9ea723017643ef8002
