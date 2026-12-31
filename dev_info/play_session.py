#!/usr/bin/env python3
"""Run a private copy of the C# game on the desktop or in a driven Xvfb session."""
import argparse
import configparser
import os
from pathlib import Path
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time

sys.dont_write_bytecode = True
import net11

DEV = Path(__file__).resolve().parent
ROOT = DEV.parent
PARTS = ("rgp", "rgt", "rgj")


LAUNCHER = "./play-cs.sh"


def stage_effects(source, destination):
    """Copy the supplied effects and notice, never a local link or import log."""
    if source.is_symlink() or not source.is_dir():
        return
    for folder, dirs, files in os.walk(source):
        root = Path(folder)
        dirs[:] = [d for d in dirs if root == source and d in
                   {"ambient", "creatures", "effects", "faith", "items"}]
        for name in files:
            path = root / name
            if path.suffix != ".ogg" and path != source / "README.md":
                continue
            if path.is_symlink() or not path.is_file():
                continue
            target = destination / path.relative_to(source)
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, target)


def prepare(args):
    session = Path(tempfile.mkdtemp(prefix="nwr-play-"))
    game = session / "game"
    if not os.environ.get("_NWR_NET11_BIN"):
        net11.enable(session)
    print(f"Session: {session}\nRelaunch on desktop: {game / LAUNCHER} --normal-play", flush=True)
    # The effects generator discovers UI sounds (including pack.ogg) in C#.
    # Retain its inputs so a saved session can rebuild the pack independently.
    for source in (ROOT / "project").rglob("*.cs"):
        relative = source.relative_to(ROOT)
        if "bin" in relative.parts or "obj" in relative.parts:
            continue
        target = game / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)
    for name in ("resources", "languages"):
        shutil.copytree(ROOT / name, game / name)
    for name in ("play-cs.sh", "dev_info/dotnet-env.sh",
                 "dev_info/verify-save.sh", "dev_info/generate-sfx-pack.sh",
                 "dev_info/sfx_pack.py", "dev_info/sfx-manifest.json"):
        (game / name).parent.mkdir(exist_ok=True)
        shutil.copy2(ROOT / name, game / name)
    shutil.copytree(DEV / "sfx-src", game / "dev_info/sfx-src")
    stage_effects(ROOT / "sfx", game / "sfx")
    net11.stage(game)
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
  load SLOT (startup menu)   reload SLOT (F3 in world)   save SLOT (in world)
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
        offset = len(self.read_log())
        with (self.folder / "console.log").open("a") as output:
            self.process = subprocess.Popen([LAUNCHER, "--normal-play"], stdin=subprocess.DEVNULL,
                                            stdout=output, stderr=subprocess.STDOUT)

        # SDL can destroy the first visible window during initialization. Only
        # search once this launch has logged that the startup menu is ready.
        self.wait_for(lambda: "NWMainWindow.AppCreate(): ready" in self.read_log()[offset:],
                      "startup menu", 60)

        def find_window():
            result = subprocess.run(["xdotool", "search", "--onlyvisible", "--pid",
                                     str(self.process.pid)], capture_output=True, text=True, timeout=10)
            if result.stdout:
                self.window = result.stdout.splitlines()[0]
                return True

        self.wait_for(find_window, "SDL window", 30)
        self.input("windowfocus", self.window)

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
        in_game = action == "reload"
        if in_game:
            action = "load"
        paths = [Path(f"save/rgame_{slot}.{ext}") for ext in PARTS]
        offset = len(self.read_log())

        def completed():
            recent = self.read_log()[offset:]
            if re.search(r"Load\(\): fail|Journal\.(load|save)\(\):|FilesWindow.prepareFile|"
                         r"NWGameSpace\.(loadGame|loadPlayer|saveGame)|Critical error", recent):
                raise RuntimeError(recent[-1200:])
            if action == "load":
                # Journal parsing precedes position restoration and ambient audio.
                return "FilesWindow: load complete" in recent and all(
                    part + "Load(): ok" in recent for part in ("player", "terrains", "journal"))
            # The journal is written last. A nonempty file can still be open.
            return "journalSave(): ok" in recent and all(p.is_file() and p.stat().st_size for p in paths)

        if action == "load":
            if not all(p.is_file() and p.stat().st_size for p in paths):
                raise ValueError(f"Missing save in slot {slot}")
            if in_game:
                self.input("key", "F3")
            else:
                self.click(400, 260)
        else:
            if any(p.exists() for p in paths):
                raise ValueError("Choose an empty slot for a new checkpoint")
            self.input("key", "F2")
        self.wait_for(lambda: f"FilesWindow: {action} ready" in self.read_log()[offset:],
                      f"{action} dialog")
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
        with (self.folder / "commands.txt").open("a") as trace:
            print(line, file=trace)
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
        elif name in ("save", "load", "reload") and len(args) == 1 and re.fullmatch("[0-9]", args[0]):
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


def pixels(path, crop):
    return subprocess.check_output(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(path),
                                    "-vf", "crop=" + crop, "-f", "rawvideo",
                                    "-pix_fmt", "rgb24", "-"], timeout=10)


def combat_panel(path):
    # Compare only armor and damage in the default 800x600 HUD. World animations vary.
    return pixels(path, "154:32:640:302")


def smoke_test(driver, village, trade=False):
    def step(line):
        return driver.command(line, True)

    before = combat_panel(step("load 8"))
    step("save 9")
    step("relaunch")
    if combat_panel(step("load 9")) != before:
        raise RuntimeError("Armor/damage display changed across save and reload")
    print("OK  Armor and damage display matched across relaunch")
    if trade:
        # Equipping the mace advances turns. Talk while the guard is still beside us.
        guardsman_trade(driver)
    inventory = step("key i")
    # Only the original village fixture has this known inventory layout.
    if village:
        if combat_panel(step("drag 64 76 375 175")) == before:
            raise RuntimeError("Moving the mace to the pack did not change armor/damage")
        if combat_panel(step("drag 370 115 99 133")) != before:
            raise RuntimeError("Re-equipping the mace did not restore armor/damage")
        print("OK  Mace removal changed the display and re-equipping restored it")
    return inventory


def guardsman_trade(driver):
    def step(line):
        return driver.command(line, False)

    step("key space")
    step("click 351 353")
    step("move 170 380")
    dialogue = step("shot")
    step("click 482 97")  # Ask the guardsman to trade.
    step("move 170 380")
    response = step("shot")
    # Text appears in the previously blank first response row. The NPC title stays put.
    if (pixels(dialogue, "160:16:32:72") == pixels(response, "160:16:32:72") or
            pixels(dialogue, "300:22:35:32") != pixels(response, "300:22:35:32")):
        raise RuntimeError("No stable NPC dialogue with a response to Trade")
    print("OK  Guardsman responded to Trade")
    step("click 552 442")


def midgard_audio(driver, inventory):
    def step(line):
        return driver.command(line, False)

    step("click 552 442")
    step("save 7")
    mix = driver.folder / "mix.raw"
    title = pixels(inventory, "220:16:60:29")
    for volume, drag in ((0, "drag 578 219 197 219"), (255, "drag 220 219 600 219")):
        step("key o")
        step(drag)
        step("move 120 390")
        step("shot")
        step("click 570 459")
        # Let previously queued buffers drain before measuring the next action.
        step("wait 0.6")
        if not mix.exists():
            raise RuntimeError("No output from the SDL disk driver")
        start = mix.stat().st_size
        step("key i")
        frame = step("shot")
        driver.wait_for(lambda: mix.stat().st_size - start >= 65536, "SDL audio buffers", 4)
        with mix.open("rb") as raw:
            raw.seek(start)
            signal = any(raw.read())
        if pixels(frame, "220:16:60:29") != title:
            raise RuntimeError(f"Inventory failed to open at sound volume {volume}")
        if signal != bool(volume):
            raise RuntimeError(f"Unexpected mixer output at sound volume {volume}: signal={signal}")
        step("click 552 442")
        step("relaunch")
        options = configparser.ConfigParser(interpolation=None)
        options.read("Ragnarok.Options.xml")
        if options.getint("Common", "SoundsVolume") != volume or options.getint("Common", "SongsVolume") != 0:
            raise RuntimeError(f"Volume settings failed to persist at {volume}")
        step("load 7")
        print(f"OK  Sound volume {volume} persisted, SDL signal={signal}")
    step("shot")


def queued_waits(driver):
    from new_game import read_player

    # Hold only the private SDL child while X queues two distinct key presses.
    # Both arrive in one event poll, independent of the speed of the CI host.
    before = read_player(7)["turn"]
    driver.process.send_signal(signal.SIGSTOP)
    try:
        driver.input("key", "period", "period")
    finally:
        driver.process.send_signal(signal.SIGCONT)
    driver.command("shot", True)
    driver.command("save 6", False)
    after = read_player(6)["turn"]
    if after != before + 2:
        raise RuntimeError(f"Two queued waits advanced turn {before} to {after}")
    print("OK  Two queued SDL waits cost two turns")


def drive(mode, hero):
    driver = Driver()
    try:
        driver.start()
        driver.shot()
        if mode in ("new-game", "oldman", "temple", "shops"):
            import new_game
            if mode == "shops":
                new_game.shops(driver, DEV)
            elif mode == "temple":
                new_game.temple(driver, DEV, pixels)
            elif mode == "oldman":
                new_game.oldman(driver, DEV, pixels)
            else:
                new_game.run(driver, hero, pixels)
        elif mode in ("smoke", "village", "midgard"):
            inventory = smoke_test(driver, mode != "smoke", trade=mode == "midgard")
            if mode == "midgard":
                midgard_audio(driver, inventory)
                queued_waits(driver)
        else:
            print(HELP)
            for line in sys.stdin:
                line = line.strip()
                if not line or line.startswith("#"):
                    continue
                if line == "quit":
                    break
                driver.command(line, mode != "fast")
        if mode not in ("interactive", "fast"):
            errors = [line for line in driver.read_log().splitlines()
                      if re.search(r"Critical error|SDLSystem\.processEvents\(\):|NWMainWindow\.executeScript\(\):|SFX kernel not initialized|SoundEngine\.|"
                                   r"Mix_Play|OggChunkLoader\.|NWMainWindow\.Options|\(\): fail", line)]
            if errors:
                raise RuntimeError("\n".join(errors[-10:]))
    finally:
        driver.stop()


def main():
    from new_game import HEROES
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--virtual", action="store_true", help="read commands on stdin in a private X display")
    mode.add_argument("--smoke", action="store_true", help="load fixture, save, restart, reload and open inventory")
    mode.add_argument("--new-game", action="store_true", help="start a fresh game and exercise village controls")
    mode.add_argument("--midgard", action="store_true", help="test village save, equipment, dialogue and mixer output")
    mode.add_argument("--shops", action="store_true", help="trade and pay inside the Bazaar and village smithy")
    mode.add_argument("--temple", action="store_true", help="play both outcomes of the last captive decision")
    mode.add_argument("--oldman", action="store_true", help="collect DemonBane via the Russian dialogue and reload")
    parser.add_argument("--fast", action="store_true", help="with --virtual, only capture startup and explicit shot commands")
    parser.add_argument("--hero", choices=HEROES, help="starting class for --new-game (default Viking)")
    seed = parser.add_mutually_exclusive_group()
    seed.add_argument("--fixture", choices=["slot8", "container", "effects"])
    seed.add_argument("--checkpoint", type=Path, help="copy an existing .rgp and its siblings into slot 8")
    args = parser.parse_args()
    if args.hero and not args.new_game:
        parser.error("--hero requires --new-game")
    if args.fast and not args.virtual:
        parser.error("--fast requires --virtual")
    if (args.new_game or args.midgard or args.oldman or args.temple or args.shops) and (args.checkpoint or args.fixture):
        parser.error("This route requires its own starting state")
    if (args.smoke or args.midgard) and not args.checkpoint:
        args.fixture = args.fixture or "slot8"
    virtual = args.virtual or args.smoke or args.new_game or args.midgard or args.oldman or args.temple or args.shops
    if virtual:
        for tool in ("xvfb-run", "Xvfb", "xauth", "xdotool", "ffmpeg"):
            if not shutil.which(tool):
                parser.error(f"Install {tool} for virtual play")
    game = prepare(args)
    os.chdir(game)
    if not virtual:
        os.execl(LAUNCHER, LAUNCHER, "--normal-play")
    # Only the virtual display receives synthetic input. Keep the real desktop untouched.
    os.environ["SDL_AUDIODRIVER"] = "dummy"
    os.environ["SDL_VIDEODRIVER"] = "x11"
    mode = "fast" if args.fast else "interactive"
    if args.smoke:
        mode = "village" if args.fixture == "slot8" else "smoke"
    elif args.new_game:
        mode = "new-game"
    elif args.shops:
        mode = "shops"
    elif args.temple:
        mode = "temple"
    elif args.oldman:
        mode = "oldman"
        Path("Ragnarok.Options.xml").write_text("[Common]\nLanguage=Русский\nSongsVolume=0\n", encoding="utf-8")
    elif args.midgard:
        mode = "midgard"
        # Measure the mix independently of the desktop. Keep the music channel muted.
        Path("Ragnarok.Options.xml").write_text("[Common]\nSongsVolume=0\nSoundsVolume=255\n")
        os.environ["SDL_AUDIODRIVER"] = "disk"
        os.environ["SDL_DISKAUDIOFILE"] = str(game.parent / "mix.raw")
    os.execvp("xvfb-run", ["xvfb-run", "-a", "-s", "-screen 0 800x600x24 -nolisten tcp",
                           sys.executable, "-B", "-u", "-c",
                           "import sys; sys.path.insert(0, sys.argv[1]); import play_session; "
                           "play_session.drive(sys.argv[2], sys.argv[3])",
                           str(DEV), mode, args.hero or "Viking"])


if __name__ == "__main__":
    main()
