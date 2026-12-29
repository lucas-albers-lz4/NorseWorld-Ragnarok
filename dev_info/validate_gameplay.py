#!/usr/bin/env python3
"""Run the C# and Java checks and isolated SDL sessions without touching local saves."""
import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
from new_game import HEROES
from play_session import DEV, ROOT, prepare


def run(label, command, directory, workdir):
    log = directory / (label + ".log")
    print(f"Starting {label}  {log}", flush=True)
    with log.open("w") as stream:
        result = subprocess.run(command, cwd=workdir, env=dict(os.environ, TMPDIR=str(directory)),
                                stdout=stream, stderr=subprocess.STDOUT)
    lines = log.read_text(errors="replace").splitlines()
    if result.returncode:
        # The runner continues after a failed test. Show the first failure
        # and its stack even if dozens of passing cases follow it.
        first = next((i for i, line in enumerate(lines) if line.startswith("FAIL ")), None)
        details = lines[first:first + 12] if first is not None else lines[-12:]
        print(f"FAIL {label}  {log}", *details, sep="\n", flush=True)
        return False
    print(f"OK  {label}  {log}", flush=True)
    return True


def headless(directory, fixtures):
    game = prepare(argparse.Namespace(fixture=None, checkpoint=None))
    for name in ("fixtures", "ab"):
        shutil.copytree(DEV / name, game / "dev_info" / name, ignore=shutil.ignore_patterns("*.class"))
    for name in ("run-tests.sh", "ab-java-constants.sh"):
        shutil.copy2(DEV / name, game / "dev_info")
    if fixtures:
        return run("headless", ["./dev_info/run-tests.sh", "--fixtures", *fixtures], directory, game)
    ref = "nwr-dist-v0.11.0-win"
    if not (ROOT / ref / "Ragnarok.jar").is_file():
        raise RuntimeError("Run ./dev_info/fetch-java-dist.sh first")
    (game / ref).symlink_to(ROOT / ref, target_is_directory=True)
    return run("headless", ["./dev_info/run-tests.sh"], directory, game)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--all-heroes", action="store_true", help="play each of the six classes instead of Viking alone")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--gui-only", action="store_true")
    group.add_argument("--headless-only", action="store_true")
    group.add_argument("--fixtures", nargs="+", metavar="CLASS", help="run only named Tier B classes, without Java or SDL")
    args = parser.parse_args()
    if (args.headless_only or args.fixtures) and args.all_heroes:
        parser.error("--all-heroes requires the GUI tests")
    directory = Path(tempfile.mkdtemp(prefix="nwr-validation-")).resolve()
    print(f"Validation directory: {directory}", flush=True)
    os.environ["TMPDIR"] = str(directory)
    tempfile.tempdir = str(directory)
    results = {}
    # Two independent displays plus one headless build. Never share live binaries.
    with ThreadPoolExecutor(max_workers=2) as gui, ThreadPoolExecutor(max_workers=1) as engine:
        jobs = {}
        if not args.gui_only:
            jobs[engine.submit(headless, directory, args.fixtures)] = "headless"
        if not (args.headless_only or args.fixtures):
            script = [sys.executable, str(DEV / "play_session.py")]
            cases = {"midgard": ["--midgard"], "oldman": ["--oldman"], "temple": ["--temple"]}
            for hero in HEROES if args.all_heroes else ["Viking"]:
                cases[hero] = ["--new-game", "--hero", hero]
            for label, flags in cases.items():
                jobs[gui.submit(run, label, script + flags, directory, ROOT)] = label
        for future in as_completed(jobs):
            label = jobs[future]
            try:
                results[label] = future.result()
            except Exception as exc:
                print(f"FAIL {label}  {exc}", file=sys.stderr)
                results[label] = False
    print(f"{sum(results.values())}/{len(results)} runs passed. Logs and sessions in {directory}")
    return int(not all(results.values()))


if __name__ == "__main__":
    sys.exit(main())
