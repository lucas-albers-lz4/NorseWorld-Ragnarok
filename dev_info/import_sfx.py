#!/usr/bin/env python3
"""Preview local Ogg Vorbis effects. Use --apply to install them beside NWR.dll."""

import argparse
from collections import Counter, defaultdict
import hashlib
import json
import os
from pathlib import Path
import shutil
import sys
import tempfile

sys.dont_write_bytecode = True
import sfx_pack

NOTICE = ("Local use only. The remake pack's original sources and licenses could "
          "not be verified. Keep the source notice. Do not redistribute recordings.")
NOTICE_URL = "https://github.com/Serg-Norseman/NorseWorld-Ragnarok/blob/f46ec658bdbf41f5d6ece4b6371a051ac83abfb2/sfx/README.md"


def digest(path):
    result = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(65536), b""):
            result.update(block)
    return result.hexdigest()


def vorbis_header(path):
    # Only screen the identification packet. Playback requires SDL2_mixer with Ogg Vorbis support.
    with path.open("rb") as stream:
        header = stream.read(58)
    return (len(header) == 58 and header.startswith(b"OggS\x00\x02")
            and header[26:35] == b"\x01\x1e\x01vorbis")


def scan(source, targets, report):
    names = defaultdict(list)
    for folder, dirs, files in os.walk(source, onerror=raise_error):
        for name in sorted(dirs + files):
            path = Path(folder) / name
            rel = path.relative_to(source).as_posix()
            if path.is_symlink() or (name in files and not path.is_file()):
                report("skipped", rel, "link or special file")
            elif name in files:
                names[rel.casefold()].append(rel)

    canonical = {name.casefold(): name for name in targets}
    matches = {}
    for key, paths in sorted(names.items()):
        for rel in paths:
            if key not in canonical:
                report("skipped", rel, "outside effect list")
            elif len(paths) > 1:
                report("conflict", rel, "ambiguous case")
            elif rel != canonical[key]:
                report("skipped", rel, "expected " + canonical[key])
            elif not vorbis_header(source / rel):
                report("skipped", rel, "no Vorbis identification header")
            else:
                matches[rel] = digest(source / rel)
                report("exact", rel)
    return matches


def raise_error(error):
    raise error


def check_directory(path):
    if path.is_symlink() or (path.exists() and not path.is_dir()):
        raise ValueError(f"Expected a real directory at {path}")


def install(source, output, copies, links):
    output.mkdir(exist_ok=True)
    # Record the plan before the first copy, including on interrupted installs.
    if copies:
        readme = source / "README.md"
        record = {"source": str(source), "notice": NOTICE, "notice_url": NOTICE_URL,
                  "planned_sha256": copies}
        if not readme.is_symlink() and readme.is_file():
            record["README.md"] = readme.read_text(encoding="utf-8", errors="replace")
        with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=output,
                                         prefix=".import-", suffix=".json", delete=False) as log:
            json.dump(record, log, indent=2, ensure_ascii=False)
            print("Local import record", log.name)

    for rel, expected in copies.items():
        dest = output / rel
        dest.parent.mkdir(exist_ok=True)
        # Never write through a generated link into the shared master clip.
        with tempfile.TemporaryDirectory(dir=dest.parent) as scratch:
            temp = Path(scratch) / "clip"
            shutil.copyfile(source / rel, temp)
            if digest(temp) != expected:
                raise ValueError(f"Source changed during import: {rel}")
            if dest.is_symlink() and dest.readlink() == links[rel]:
                temp.replace(dest)
            else:
                os.link(temp, dest)  # Exclusive creation, even for a broken link.
    for rel, master in links.items():
        if rel not in copies:
            dest = output / rel
            dest.parent.mkdir(exist_ok=True)
            dest.symlink_to(master)


def run(root, source, apply=False):
    root = root.resolve()
    output = root / "sfx"
    check_directory(output)
    check_directory(source)
    source = source.resolve(strict=True)
    if source == output or output in source.parents or source in output.parents:
        raise ValueError("Source and sfx/ must be separate, non-overlapping directories")

    manifest = sfx_pack.load_manifest()
    targets = {}
    for rel in sorted(sfx_pack.enumerate_targets(root)):
        if rel.startswith("songs/"):
            continue
        master = sfx_pack.resolve_master(rel, manifest)
        if not master:
            raise ValueError(f"Invalid effect target: {rel}")
        targets[rel] = sfx_pack.master_abs_path(manifest, master, sfx_pack.dev_info_dir())
        check_directory((output / rel).parent)

    counts = Counter()

    def report(category, path, reason=""):
        counts[category] += 1
        print(f"{category:9} {path!r} {reason}".rstrip())

    print(NOTICE)
    print(f"Source {source}\nDestination {output}")
    matches = scan(source, targets, report)
    copies, links = {}, {}
    for rel, master in targets.items():
        dest = output / rel
        if rel not in matches:
            report("missing", rel)
        if dest.is_symlink() and dest.readlink() == master:
            if rel not in matches:
                if not master.is_file():
                    raise ValueError(f"Missing placeholder: {master}")
                continue
        elif dest.is_symlink() or dest.exists():
            if (rel in matches and not dest.is_symlink() and dest.is_file()
                    and digest(dest) == matches[rel]):
                report("unchanged", rel)
            else:
                report("conflict", rel, "preserve existing destination")
            continue
        links[rel] = master
        if rel in matches:
            copies[rel] = matches[rel]
        elif not master.is_file():
            raise ValueError(f"Missing placeholder: {master}")

    print(" ".join(f"{key}={counts[key]}" for key in
                   ("exact", "missing", "skipped", "conflict", "unchanged")))
    print(f"Install {len(copies)} local effects and {len(links) - len(copies)} fallback links")
    if apply:
        install(source, output, copies, links)
    else:
        print("Preview only. Use --apply to install.")


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("source", type=Path, help="authorized local sfx directory")
    parser.add_argument("--apply", action="store_true", help="install the previewed effects")
    args = parser.parse_args()
    try:
        run(sfx_pack.repo_root(), args.source, args.apply)
    except (OSError, ValueError) as error:
        parser.exit(1, f"Import failed: {error}\n")


if __name__ == "__main__":
    main()
