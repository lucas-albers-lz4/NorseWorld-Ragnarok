#!/usr/bin/env python3
"""Run the C# and Java checks and isolated SDL sessions without touching local saves."""
import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

sys.dont_write_bytecode = True
import net11
from new_game import HEROES
from play_session import DEV, PARTS, ROOT, prepare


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


def parallel_headless(directory, game):
    """Split whole Tier B fixtures and run Tier C separately on the same build."""
    names = subprocess.check_output([*net11.test_command(), "--list-fixtures"],
                                    cwd=game, text=True).splitlines()
    if not names or len(set(names)) != len(names):
        raise RuntimeError("Expected distinct fixture class names from NWR.Tests")

    # Clone before any worker mutates the saves, reports or Java scratch files.
    # Keep the read-only Java distribution symlink. run-tests.sh supplies a
    # private TMPDIR to each fixture group for fixed-name journal/ghost files.
    jobs = []
    groups = min(3, len(names))
    for i in range(groups):
        session = Path(tempfile.mkdtemp(prefix="nwr-play-", dir=directory))
        clone = shutil.copytree(game, session / "game", symlinks=True)
        jobs.append((f"tier-b-{i + 1}", ["./dev_info/run-tests.sh", "--fixtures", *names[i::groups]], clone))
    jobs.append(("tier-c", ["env", f"TMPDIR={game.parent}", *net11.test_command(), "--all"], game))

    with ThreadPoolExecutor(max_workers=len(jobs)) as pool:
        futures = [pool.submit(run, label, command, directory, cwd) for label, command, cwd in jobs]
    # Retain all diagnostics even when a different group fails.
    passed = all(future.result() for future in futures)
    with (directory / "headless.log").open("wb") as combined:
        for label, _, _ in jobs:
            if label == "tier-c":
                combined.write(b"Tier C: integration scenarios (--all) ...\n")
            with (directory / (label + ".log")).open("rb") as part:
                shutil.copyfileobj(part, combined)
            combined.write(b"\n")
        if passed:
            combined.write(b"All tests passed.\n")
    return passed


def headless(directory, fixtures, extra_seed=None, parallel=False):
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
    if parallel:
        passed = parallel_headless(directory, game)
    else:
        passed = run("headless", ["./dev_info/run-tests.sh"], directory, game)
    if not passed or extra_seed is None:
        return passed

    # The fuzzer always writes the same report and uses slot 8. Reuse the
    # finished build sequentially and keep both reports even on a failure.
    report = game / "dev_info/fixtures/fuzz/fuzz-report.json"
    baseline = directory / "fuzz-baseline.json"
    report.rename(baseline)
    label = f"fuzz-{extra_seed}"
    try:
        return run(label, ["env", f"NWR_FUZZ_SEED={extra_seed}", "NWR_FUZZ_N=100",
                           *net11.test_command(), "sequence-fuzz"], directory, game)
    finally:
        if report.exists():
            report.rename(directory / (label + ".json"))
        shutil.copy2(baseline, report)


def replay_starts(directory, sources, scenario):
    """Build once and run each saved start in a fresh process. Keep the inputs intact."""
    game = prepare(argparse.Namespace(fixture=None, checkpoint=None))
    shutil.copy2(DEV / "run-tests.sh", game / "dev_info")
    if not run("build", ["./dev_info/run-tests.sh", "--build-only"], directory, game):
        return 1
    passed = total = 0
    hero_filter = {"scout-odin-no-wish": ("Alchemist",),
                   "river-odin-no-wish": ("Alchemist",),
                   "discover-odin-no-wish": ("Alchemist", "Viking")}.get(scenario)
    for source in sources:
        source = source.resolve()
        starts = ([source / "player-0.json"] if (source / "player-0.json").is_file()
                  else sorted(source.glob("nwr-play-*/player-0.json")))
        if not starts:
            print(f"No turn-zero sessions in {source}", file=sys.stderr)
            return 1
        for metadata in starts:
            try:
                hero = json.loads(metadata.read_text())["class"]
                if hero not in HEROES:
                    raise ValueError(f"Unknown hero {hero!r}")
            except (OSError, ValueError, KeyError, TypeError) as exc:
                print(f"FAIL {metadata}: {exc}", file=sys.stderr)
                total += 1
                continue
            if hero_filter and hero not in hero_filter:
                continue
            total += 1
            case = directory / f"start-{total:03d}"
            case.mkdir()
            (case / "source.txt").write_text(str(metadata.parent) + "\n")
            saves = game / "save"
            saves.mkdir()
            try:
                for ext in PARTS:
                    shutil.copyfile(metadata.parent / "game/save" / f"rgame_0.{ext}", saves / f"rgame_0.{ext}")
                passed += run(hero, [*net11.test_command(), scenario, hero], case, game)
            except (OSError, ValueError, KeyError) as exc:
                print(f"FAIL {metadata}: {exc}", file=sys.stderr)
            finally:
                saves.rename(case / "save")
                if (game / "harness.log").exists():
                    (game / "harness.log").rename(case / "harness.log")
    if not total:
        print(f"No {' or '.join(hero_filter or HEROES)} turn-zero sessions in the supplied directories", file=sys.stderr)
        return 1
    print(f"{passed}/{total} starts passed. Checkpoints and logs in {directory}")
    return int(passed != total)


def compact_sessions(directory):
    """Discard rebuildable copies only inside this successful validation run."""
    for session in directory.glob("nwr-play-*"):
        game = session / "game"
        if session.is_symlink() or game.is_symlink():
            continue
        try:
            for path in (game / "project", game / "resources", game / "languages", game / "sfx"):
                if path.is_dir() and not path.is_symlink():
                    shutil.rmtree(path)
            for pattern in ("*.dll", "*.pdb", "*.deps.json", "*.runtimeconfig.json"):
                for path in game.glob(pattern):
                    path.unlink()
            (session / "mix.raw").unlink(missing_ok=True)
        except OSError as exc:
            print(f"Warning: could not finish compacting {session}: {exc}", file=sys.stderr)
    for name in ("artifacts", "net11"):
        path = directory / name
        if path.is_dir() and not path.is_symlink():
            shutil.rmtree(path)
    print("Passing sessions may no longer be relaunched in place. Saves and logs retained.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--parallel-headless", action="store_true",
                        help="run the full engine suite in three isolated fixture groups plus Tier C")
    parser.add_argument("--compact", action="store_true",
                        help="discard private builds, assets and raw audio only if every job passes")
    parser.add_argument("--all-heroes", action="store_true", help="play each of the six classes instead of Viking alone")
    parser.add_argument("--extra-fuzz-seed", type=int, metavar="SEED",
                        help="run 100 more sequences on the same build after the full engine suite")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--replay-starts", nargs="+", type=Path, metavar="DIR",
                       help="retest saved starts from validation or new-game session directories without SDL")
    group.add_argument("--forest-starts", nargs="+", type=Path, metavar="DIR",
                       help="attempt Oldman's reward on saved turn-zero starts without supplying gear or travel")
    group.add_argument("--shop-forest-starts", nargs="+", type=Path, metavar="DIR",
                       help="buy and equip village stock before attempting Oldman's reward")
    group.add_argument("--scout-caves", nargs="+", type=Path, metavar="DIR",
                       help="search for the cave stairs and collect visible loot from saved turn-zero starts")
    group.add_argument("--scout-temple", nargs="+", type=Path, metavar="DIR",
                       help="buy armor, earn DemonBane and scout for Gungnir and a way back to Deep Caves")
    group.add_argument("--scout-odin", nargs="+", type=Path, metavar="DIR",
                       help="track cave loot, recover Gungnir and attempt delivery via the Bazaar")
    group.add_argument("--scout-odin-no-wish", nargs="+", type=Path, metavar="DIR",
                       help="attempt Gungnir delivery on saved Alchemist starts using purchased supplies")
    group.add_argument("--river-odin-no-wish", nargs="+", type=Path, metavar="DIR",
                       help="try carried Phasing, early Speed and a blue Crossroads exit on Alchemist starts")
    group.add_argument("--discover-odin-no-wish", nargs="+", type=Path, metavar="DIR",
                       help="attempt a no-wish Alchemist or Viking delivery using observed captives and known cave gates")
    group.add_argument("--discover-odin", nargs="+", type=Path, metavar="DIR",
                       help="try unknown wands and explore for both cave gates before delivering via the Bazaar")
    group.add_argument("--gui-only", action="store_true")
    group.add_argument("--headless-only", action="store_true")
    group.add_argument("--fixtures", nargs="+", metavar="CLASS", help="run only named Tier B classes, without Java or SDL")
    args = parser.parse_args()
    sources = (args.replay_starts or args.forest_starts or args.shop_forest_starts or
               args.scout_caves or args.scout_temple or args.scout_odin or
               args.scout_odin_no_wish or args.river_odin_no_wish or args.discover_odin_no_wish or args.discover_odin)
    if (args.headless_only or args.fixtures or sources) and args.all_heroes:
        parser.error("--all-heroes requires the GUI tests")
    if args.parallel_headless and (args.gui_only or args.fixtures or sources):
        parser.error("--parallel-headless requires the full engine suite")
    if args.extra_fuzz_seed is not None:
        if args.gui_only or args.fixtures or sources:
            parser.error("--extra-fuzz-seed requires the full engine suite")
        if os.environ.get("NWR_FUZZ_REPLAY_SEED"):
            parser.error("--extra-fuzz-seed cannot be used with NWR_FUZZ_REPLAY_SEED")
        try:
            baseline = int(os.getenv("NWR_FUZZ_SEED") or "15")
        except ValueError:
            parser.error("invalid NWR_FUZZ_SEED")
        if not -2147483648 <= baseline <= 2147483647:
            parser.error("NWR_FUZZ_SEED must fit a signed 32-bit integer")
        # System.Random seeds with opposite signs generate identical draws.
        if not 0 < args.extra_fuzz_seed <= 2147483647 or args.extra_fuzz_seed == min(abs(baseline), 2147483647):
            parser.error("choose a positive 32-bit seed different from the baseline")
    directory = Path(tempfile.mkdtemp(prefix="nwr-validation-")).resolve()
    print(f"Validation directory: {directory}", flush=True)
    os.environ["TMPDIR"] = str(directory)
    tempfile.tempdir = str(directory)
    net11.enable(directory)
    if sources:
        scenario = "forest-route" if args.forest_starts else "starter-action"
        if args.shop_forest_starts:
            scenario = "shop-forest-route"
        elif args.scout_caves:
            scenario = "scout-caves"
        elif args.scout_temple:
            scenario = "scout-temple"
        elif args.scout_odin:
            scenario = "scout-odin"
        elif args.scout_odin_no_wish:
            scenario = "scout-odin-no-wish"
        elif args.river_odin_no_wish:
            scenario = "river-odin-no-wish"
        elif args.discover_odin_no_wish:
            scenario = "discover-odin-no-wish"
        elif args.discover_odin:
            scenario = "discover-odin"
        status = replay_starts(directory, sources, scenario)
        if args.compact and not status:
            compact_sessions(directory)
        return status
    results = {}
    # Two independent displays plus one headless build. Never share live binaries.
    with ThreadPoolExecutor(max_workers=2) as gui, ThreadPoolExecutor(max_workers=1) as engine:
        jobs = {}
        if not args.gui_only:
            jobs[engine.submit(headless, directory, args.fixtures, args.extra_fuzz_seed, args.parallel_headless)] = "headless"
        if not (args.headless_only or args.fixtures):
            script = [sys.executable, str(DEV / "play_session.py")]
            cases = {"midgard": ["--midgard"], "oldman": ["--oldman"], "temple": ["--temple"], "shops": ["--shops"]}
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
    if args.compact and all(results.values()):
        compact_sessions(directory)
    print(f"{sum(results.values())}/{len(results)} runs passed. Logs and sessions in {directory}")
    return int(not all(results.values()))


if __name__ == "__main__":
    sys.exit(main())
