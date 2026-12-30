#!/usr/bin/env python3
"""Compare independent Mono and .NET 11 save continuations in private games."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
import net11
from play_session import DEV, PARTS, prepare


def build(directory, modern):
    os.environ.pop("_NWR_NET11_BIN", None)
    if modern:
        net11.enable(directory)
    game = prepare(argparse.Namespace(fixture=None, checkpoint=None))
    shutil.copytree(DEV / "fixtures/save/slot8", game / "dev_info/fixtures/save/slot8")
    shutil.copy2(DEV / "run-tests.sh", game / "dev_info")
    subprocess.run(["./dev_info/run-tests.sh", "--build-only"], cwd=game, check=True)
    return game, net11.test_command()


def trial(game, command, directory, case, source=None):
    directory.mkdir()
    saves = game / "save"
    if source:
        shutil.copytree(source, saves)
    steps = ["resume", "reopen"] if source else ["capture", "resume", "reopen"]
    for step in steps:
        log = directory / (step + ".log")
        print(step, log, flush=True)
        with log.open("w") as out:
            subprocess.run([*command, "runtime-save", case, step], cwd=game, stdout=out,
                           stderr=subprocess.STDOUT, check=True, timeout=90)
        shutil.copy2(game / "harness.log", directory / (step + ".harness.log"))
        if step == "capture":
            shutil.copytree(saves, directory / "input")
        if step != "capture":
            for ext in PARTS:
                name = "rgame_8." + ext
                original = source or directory / "input"
                compare(original / name, saves / name)
    # Reopening must restore the end of the continuation even when both
    # runtimes would make the same mistake.
    continued = (directory / "resume.log").read_text().splitlines()
    reopened = (directory / "reopen.log").read_text().splitlines()
    if continued[-2] != reopened[-2]:
        raise ValueError(f"Reopened state changed in {directory}")
    if case == "roof":
        captured = (source.parent if source else directory) / "capture.log"
        if captured.read_text().splitlines()[0] != continued[0]:
            raise ValueError(f"Roof timers changed in {directory}")
    saves.rename(directory / "save")


def compare(a, b):
    x, y = a.read_bytes(), b.read_bytes()
    if x != y:
        offset = next((i for i, pair in enumerate(zip(x, y)) if pair[0] != pair[1]), min(len(x), len(y)))
        raise ValueError(f"{a} and {b} first differ at byte {offset}")


def check_trace(path):
    lines = path.read_text().splitlines()
    turns = [json.loads(line[7:])["turn"] for line in lines if line.startswith("action ")]
    draws = sum(line.startswith("draw ") for line in lines)
    if not turns or not draws or turns != list(range(1, turns[-1] + 1)):
        raise ValueError(f"Incomplete turn or random draw trace in {path}")
    print(f"Compared {len(turns)} turns and {draws} random draws")


def route(game, command, directory):
    directory.mkdir()
    with (directory / "route.log").open("w") as out:
        subprocess.run([*command, "runtime-save", "route", "capture"], cwd=game,
                       stdout=out, stderr=subprocess.STDOUT, check=True, timeout=120)
    (game / "save").rename(directory / "save")


def check_harness(directory):
    # Only stage the standalone project's output, never the desktop bundle.
    game = directory / "harness"
    shutil.copytree(directory / "artifacts/bin/NWR.Harness/release", game)
    for name in ("NWR.dll", "NVorbis.dll", "Jint.dll"):
        if (game / name).exists():
            raise RuntimeError(f"Desktop dependency in standalone output: {name}")
    for name in ("resources", "languages", "dev_info/fixtures"):
        shutil.copytree(DEV.parent / name, game / name)
    subprocess.run(["dotnet", "NWR.Harness.dll", "--all"], cwd=game, check=True, timeout=120)


def main():
    directory = Path(tempfile.mkdtemp(prefix="nwr-parity-")).resolve()
    print("Evidence", directory, flush=True)
    os.environ["TMPDIR"] = tempfile.tempdir = str(directory)
    mono = build(directory, False)
    modern = build(directory, True)
    check_harness(directory)
    for case in ("pack", "credit", "roof"):
        print("Checking", case, flush=True)
        control = directory / (case + "-mono")
        candidate = directory / (case + "-net11")
        upgrade = directory / (case + "-sample")
        trial(*mono, control, case)
        trial(*modern, candidate, case)
        trial(*modern, upgrade, case, source=control / "input")
        compare(control / "capture.log", candidate / "capture.log")
        for other in (candidate, upgrade):
            for step in ("resume", "reopen"):
                compare(control / (step + ".log"), other / (step + ".log"))
            for slot in (8, 9):
                for ext in PARTS:
                    name = f"save/rgame_{slot}.{ext}"
                    compare(control / name, other / name)
        print("OK", case, flush=True)
    control, candidate = directory / "route-mono", directory / "route-net11"
    route(*mono, control)
    route(*modern, candidate)
    compare(control / "route.log", candidate / "route.log")
    check_trace(control / "route.log")
    for slot in (10, 11, 12):
        for ext in PARTS:
            name = f"save/rgame_{slot}.{ext}"
            compare(control / name, candidate / name)
    print("OK shop and forest route")


if __name__ == "__main__":
    main()
