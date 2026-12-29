#!/usr/bin/env bash
# Dump Java save constants and gameplay traces for ab-diff.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
JDIR="$ROOT/nwr-dist-v0.11.0-win"
SRC="$ROOT/dev_info/ab/DumpJavaConstants.java"

if [[ ! -f "$JDIR/Ragnarok.jar" || ! -f "$JDIR/Ragnarok.rfa" ]]; then
  echo "ERROR: missing Java dist. Run ./dev_info/fetch-java-dist.sh" >&2
  exit 1
fi

OUT="$(mktemp -d)"
trap 'rm -rf -- "$OUT"' EXIT
# v0.11 looks for a literal Windows backslash after the JAR's directory.
# Keep this Linux alias inside the private build, even for read-only references.
mkdir "$OUT/ref"
cp "$JDIR/Ragnarok.jar" "$OUT/ref/"
ln -s "$JDIR/Ragnarok.rfa" "$OUT/ref"'\Ragnarok.rfa'
for file in langs.xml en_db.xml en_texts.xml; do
  ln -s "$JDIR/languages/$file" "$OUT/ref"'\languages\'"$file"
done
CP="$OUT/ref/Ragnarok.jar:$JDIR/lib/JZRLib.jar"
javac -cp "$CP" -d "$OUT" "$SRC" "$ROOT/dev_info/ab/NWMainWindow.java"
if ! java -Djava.awt.headless=true -Dnwr.dbLog="$OUT/database.log" -cp "$OUT:$CP" DumpJavaConstants "$@"; then
  if [[ -f "$OUT/database.log" ]]; then
    tail -n 8 "$OUT/database.log" >&2
  fi
  exit 1
fi
