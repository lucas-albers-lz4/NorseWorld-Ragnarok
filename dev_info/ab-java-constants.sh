#!/usr/bin/env bash
# Dump Java save constants and optional turn eligibility cases for ab-diff.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
JDIR="$ROOT/nwr-dist-v0.11.0-win"
SRC="$ROOT/dev_info/ab/DumpJavaConstants.java"

if [[ ! -f "$JDIR/Ragnarok.jar" ]]; then
  echo "ERROR: missing Java dist. Run ./dev_info/fetch-java-dist.sh" >&2
  exit 1
fi

CP="$JDIR/Ragnarok.jar:$JDIR/lib/JZRLib.jar"
OUT="$(mktemp -d)"
trap 'rm -rf -- "$OUT"' EXIT
javac -cp "$CP" -d "$OUT" "$SRC"
java -Djava.awt.headless=true -cp "$OUT:$CP" DumpJavaConstants "$@"
