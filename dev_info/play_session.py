#!/usr/bin/env python3
"""Run a private copy of the C# game on the desktop or in a driven Xvfb session."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time

DEV = Path(__file__).resolve().parent
ROOT = DEV.parent
PARTS = ("rgp", "rgt", "rgj")


def prepare(args):
    subprocess.run([DEV / "ensure-sibling-libs.sh"], check=True)
    session = Path(tempfile.mkdtemp(prefix="nwr-play-"))
    game = session / "game"
    print(f"Session: {session}\nRelaunch on desktop: {game}/play-cs.sh", flush=True)
    # The launcher builds beside the sources. Give this session its own outputs.
    exclude = shutil.ignore_patterns(".git", "bin", "obj", "__pycache__")
    for name in ("BSLib", "ZRLib"):
        shutil.copytree(ROOT.parent / name, session / name, ignore=exclude)
    for name in ("project", "resources", "languages"):
        shutil.copytree(ROOT / name, game / name, ignore=exclude)
    for name in ("play-cs.sh", "ZRLib.dll.config", "dev_info/ensure-sibling-libs.sh",
                 "dev_info/verify-save.sh", "dev_info/generate-sfx-pack.sh",
                 "dev_info/sfx_pack.py", "dev_info/sfx-manifest.json"):
        (game / name).parent.mkdir(exist_ok=True)
        shutil.copy2(ROOT / name, game / name)
    shutil.copytree(DEV / "sfx-src", game / "dev_info/sfx-src")
    if args.fixture or args.checkpoint:
        src = args.checkpoint or DEV / "fixtures/save" / args.fixture / "rgame_8.rgp"
        (game / "save").mkdir()
        (session / "seed").mkdir()
        for ext in PARTS:
            seed = session / "seed" / f"rgame_8.{ext}"
            shutil.copyfile(src.with_suffix("." + ext), seed)
            shutil.copyfile(seed, game / "save" / seed.name)
    return game


HELP = """Commands (one per line):
  click X Y   right X Y   move X Y   drag X Y X2 Y2
  key KEY [KEY ...]   wait SECONDS   shot   log
  load SLOT (startup menu)   save SLOT (in world)
  relaunch (Q and Exit from world)   restart (force)   quit
Use X key names e.g. i, Escape, KP_6, ctrl+KP_6. EOF stops the session."""


class Driver:
    def __init__(self):
        self.folder = Path.cwd().parent
        self.log = Path("Ragnarok.log")
        self.frame = 0
        self.process = None

    def live(self):
        code = self.process.poll()
        if code is not None:
            raise RuntimeError(f"Game exited ({code}). See {self.folder}/console.log")

    def wait_for(self, predicate, description, timeout=12):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            self.live()
            if predicate():
                return
            time.sleep(.1)
        raise RuntimeError(f"Timed out waiting for {description}. See {self.folder}")

    def start(self):
        with (self.folder / "console.log").open("a") as output:
            self.process = subprocess.Popen(["./play-cs.sh"], stdin=subprocess.DEVNULL,
                                            stdout=output, stderr=subprocess.STDOUT)

        def find_window():
            result = subprocess.run(["xdotool", "search", "--onlyvisible", "--pid",
                                     str(self.process.pid)], capture_output=True, text=True)
            if result.stdout:
                self.window = result.stdout.splitlines()[0]
                return True

        self.wait_for(find_window, "SDL window", 60)
        self.input("windowfocus", self.window)
        time.sleep(.5)

    def stop(self):
        if self.process and self.process.poll() is None:
            self.process.terminate()
            try:
                self.process.wait(4)
            except subprocess.TimeoutExpired:
                self.process.kill()
                self.process.wait()

    def input(self, *parts):
        self.live()
        subprocess.run(["xdotool", *map(str, parts)], check=True, timeout=10)

    def click(self, x, y, button=1):
        self.input("mousemove", "--window", self.window, x, y, "click", button)

    def shot(self):
        self.live()
        self.frame += 1
        path = self.folder / f"{self.frame:03d}.png"
        time.sleep(.2)
        subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-f", "x11grab",
                        "-video_size", "800x600", "-i", os.environ["DISPLAY"],
                        "-frames:v", "1", str(path)], check=True, timeout=10)
        self.live()
        print(path)
        return path

    def read_log(self):
        return self.log.read_text(errors="replace") if self.log.exists() else ""

    def slot(self, action, slot):
        paths = [Path(f"save/rgame_{slot}.{ext}") for ext in PARTS]
        offset = len(self.read_log())

        def completed():
            recent = self.read_log()[offset:]
            if re.search(r"Load\(\): fail|Journal\.(load|save)\(\):|FilesWindow.prepareFile|"
                         r"NWGameSpace\.(loadGame|loadPlayer|saveGame)|Critical error", recent):
                raise RuntimeError(recent[-1200:])
            if action == "load":
                return all(part + "Load(): ok" in recent for part in ("player", "terrains", "journal"))
            # The journal is written last. A nonempty file can still be open.
            return "journalSave(): ok" in recent and all(p.is_file() and p.stat().st_size for p in paths)

        if action == "load":
            if not all(p.is_file() and p.stat().st_size for p in paths):
                raise ValueError(f"Missing save in slot {slot}")
            self.click(400, 260)
        else:
            if any(p.exists() for p in paths):
                raise ValueError("Choose an empty slot for a new checkpoint")
            self.input("key", "F2")
        time.sleep(.4)
        self.click(170, 181 + 24 * int(slot))
        self.wait_for(completed, f"{action} slot {slot}")
        time.sleep(.3)
        self.live()
        if completed() and action == "save":
            # Extreme mode can delete the live slot when the player dies.
            checkpoint = Path(tempfile.mkdtemp(prefix="checkpoint-", dir=self.folder))
            for path in paths:
                shutil.copyfile(path, checkpoint / path.name)
            print(f"Checkpoint: {checkpoint / paths[0].name}")

    def command(self, line, auto_shot):
        name, *args = line.split()
        if name == "restart" and not args:
            self.stop()
            self.start()
        elif name == "relaunch" and not args:
            self.input("key", "q")
            time.sleep(.3)
            self.click(400, 455)
            if self.process.wait(timeout=10) != 0:
                raise RuntimeError("Game failed on exit")
            self.start()
        elif name in ("save", "load") and len(args) == 1 and re.fullmatch("[0-9]", args[0]):
            self.slot(name, args[0])
        elif name == "key" and args and all(re.fullmatch(r"[a-zA-Z0-9_+]+", k) for k in args):
            for key in args:
                self.input("key", key)
                time.sleep(.1)
        elif name in ("click", "right", "move", "drag") and len(args) == (4 if name == "drag" else 2):
            coords = list(map(int, args))
            if any(not 0 <= v < limit for v, limit in zip(coords, (800, 600, 800, 600))):
                raise ValueError("Coordinates outside the 800x600 window")
            if name in ("click", "right"):
                self.click(*coords, button=3 if name == "right" else 1)
            else:
                self.input("mousemove", *coords[:2])
                if name == "drag":
                    self.input("mousedown", 1, "sleep", .1, "mousemove", *coords[2:],
                               "sleep", .15, "mouseup", 1)
        elif name == "wait" and len(args) == 1:
            time.sleep(float(args[0]))
        elif name == "log" and not args:
            print(self.read_log()[-1500:])
            return
        elif line != "shot":
            raise ValueError(HELP)
        if auto_shot or line == "shot":
            return self.shot()


def combat_panel(path):
    # Compare only armor and damage in the default 800x600 HUD. World animations vary.
    return subprocess.check_output(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(path),
                                    "-vf", "crop=154:32:640:302", "-f", "rawvideo",
                                    "-pix_fmt", "rgb24", "-"], timeout=10)


def drive(mode):
    driver = Driver()
    smoke = mode in ("smoke", "village")
    remove_mace = "drag 64 76 375 175"
    equip_mace = "drag 370 115 99 133"
    try:
        driver.start()
        driver.shot()
        if smoke:
            commands = ["load 8", "save 9", "relaunch", "load 9", "key i"]
            # Only the original village fixture has this known inventory layout.
            if mode == "village":
                commands.extend([remove_mace, equip_mace])
        else:
            print(HELP)
            commands = sys.stdin
        with (driver.folder / "commands.txt").open("w") as trace:
            for line in commands:
                line = line.strip()
                if not line or line.startswith("#"):
                    continue
                if line == "quit":
                    break
                print(line, file=trace, flush=True)
                frame = driver.command(line, mode != "fast")
                if smoke and line == "load 8":
                    before = combat_panel(frame)
                if smoke and line == "load 9":
                    if combat_panel(frame) != before:
                        raise RuntimeError("Armor/damage display changed across save and reload")
                    print("OK  Armor and damage display matched across relaunch")
                if mode == "village" and line == remove_mace and combat_panel(frame) == before:
                    raise RuntimeError("Moving the mace to the pack did not change armor/damage")
                if mode == "village" and line == equip_mace:
                    if combat_panel(frame) != before:
                        raise RuntimeError("Re-equipping the mace did not restore armor/damage")
                    print("OK  Mace removal changed the display and re-equipping restored it")
    finally:
        driver.stop()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--virtual", action="store_true", help="read commands on stdin in a private X display")
    mode.add_argument("--smoke", action="store_true", help="load fixture, save, restart, reload and open inventory")
    parser.add_argument("--fast", action="store_true", help="with --virtual, only capture startup and explicit shot commands")
    seed = parser.add_mutually_exclusive_group()
    seed.add_argument("--fixture", choices=["slot8", "container", "effects"])
    seed.add_argument("--checkpoint", type=Path, help="copy an existing .rgp and its siblings into slot 8")
    args = parser.parse_args()
    if args.fast and not args.virtual:
        parser.error("--fast requires --virtual")
    if args.smoke and not args.checkpoint:
        args.fixture = args.fixture or "slot8"
    if args.virtual or args.smoke:
        for tool in ("xvfb-run", "Xvfb", "xauth", "xdotool", "ffmpeg"):
            if not shutil.which(tool):
                parser.error(f"Install {tool} for virtual play")
    game = prepare(args)
    os.chdir(game)
    if not (args.virtual or args.smoke):
        os.execl("./play-cs.sh", "./play-cs.sh")
    # Only the virtual display receives synthetic input. Keep the real desktop untouched.
    os.environ["SDL_AUDIODRIVER"] = "dummy"
    os.environ["SDL_VIDEODRIVER"] = "x11"
    mode = "fast" if args.fast else "interactive"
    if args.smoke:
        mode = "village" if args.fixture == "slot8" else "smoke"
    os.execvp("xvfb-run", ["xvfb-run", "-a", "-s", "-screen 0 800x600x24 -nolisten tcp",
                           sys.executable, "-B", "-u", "-c",
                           "import sys; sys.path.insert(0, sys.argv[1]); import play_session; "
                           "play_session.drive(sys.argv[2])",
                           str(DEV), mode])


if __name__ == "__main__":
    main()
