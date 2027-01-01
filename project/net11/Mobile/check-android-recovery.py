"""Exercise map taps and failed startup on an empty, disposable RecoveryTest AVD."""
import argparse
import io
from pathlib import Path
import re
import subprocess
import time
import xml.etree.ElementTree as ET
import zipfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("serial", choices=["emulator-5556"])
parser.add_argument("fixture", type=Path, help="Viking turn 2 at 32, 11 (manual checkpoint ZIP)")
parser.add_argument("evidence", type=Path, help="Directory for screenshots")
args = parser.parse_args()
package = "org.norseworld.midgard.prototype"
auto = "files/viking.zip"
manual = auto + ".manual"
recover = "Recover from manual save"


def adb(*parts, data=None):
    return subprocess.check_output(["adb", "-s", args.serial, *parts], input=data, timeout=90)


def shell(*parts):
    return adb("shell", *parts).decode().strip()


def require_test_device():
    if adb("emu", "avd", "name").decode().splitlines()[0] != "RecoveryTest":
        parser.error("Use the disposable RecoveryTest emulator only")


def require_empty():
    require_test_device()
    if "files" in shell("run-as", package, "ls").splitlines():
        if "viking.zip" in shell("run-as", package, "ls", "-a", "files"):
            parser.error("Found a checkpoint. Install on a fresh emulator.")


def screenshot(name):
    (args.evidence / (name + ".png")).write_bytes(adb("exec-out", "screencap", "-p"))


def find(*patterns, rotation=None):
    deadline = time.monotonic() + 75
    labels = {}
    while time.monotonic() < deadline:
        # Rotation and startup can temporarily leave the accessibility tree unavailable.
        time.sleep(.4)
        path = "/sdcard/midgard-recovery.xml"
        try:
            if "dumped to" not in shell("uiautomator", "dump", path):
                continue
            tree = ET.fromstring(adb("exec-out", "cat", path))
        except (ET.ParseError, subprocess.CalledProcessError):
            continue
        if rotation is not None and tree.get("rotation") != str(rotation):
            continue
        labels = {node.get("content-desc") or node.get("text") or "": node.get("bounds")
                  for node in tree.iter("node") if node.get("package") == package}
        matches = [next((bounds for label, bounds in labels.items()
                         if re.fullmatch(pattern, re.sub(r"   (Food|Еда) -?\d+$","",label), re.I | re.S)), None) for pattern in patterns]
        if all(matches):
            return tuple(map(int, re.findall(r"\d+", matches[0])))
    raise AssertionError(f"Expected {patterns!r} at rotation {rotation}, saw {list(labels)!r}")


def tap(*patterns):
    for pattern in patterns:
        left, top, right, bottom = find(pattern)
        shell("input", "tap", str((left + right) // 2), str((top + bottom) // 2))


def check_map(rotation):
    shell("wm", "user-rotation", "lock", str(rotation))
    left, top, right, bottom = find("Map · Tap to move, hold to inspect", "MIDGARD.*Turn 0", rotation=rotation)
    density = int(shell("wm", "density").split()[-1]) / 160
    width = min(61,max(7,round((right-left) / (41*density)) | 1)) * 32
    height = min(39,max(5,round((bottom-top) / (41*density)*32/30) | 1)) * 30
    scale = min((right - left) / width, (bottom - top) / height)
    x, y = (left + right) // 2, (top + bottom) // 2
    # A tap in the margin must not open an inspection panel.
    if right - left > scale * width + 16:
        shell("input", "tap", str(left + 5), str(y))
    elif bottom - top > scale * height + 16:
        shell("input", "tap", str(x), str(top + 5))
    find("Map · Tap to move, hold to inspect")
    guard = str(x + round(scale * 32))
    shell("input", "swipe", guard, str(y), guard, str(y), "550")
    find("Terrain · 34, 11", r".*guard.*34, 11\n.+")
    screenshot("guard-landscape" if rotation else "guard-portrait")
    tap("Close")
    find("MIDGARD.*Turn 0", "HP 30/30.*33, 11")
    print("OK  Guard inspection at rotation", rotation, flush=True)


def verify_slots(autosave, saved):
    for path, expected in ((auto, autosave), (manual, saved)):
        if adb("exec-out", "run-as", package, "cat", path) != expected:
            raise AssertionError(f"Unexpected checkpoint bytes in {path}")


def seed(autosave, saved):
    require_test_device()
    shell("am", "force-stop", package)
    for path, data in ((auto, autosave), (manual, saved)):
        adb("shell", "-T", "run-as", package, "dd", "of=" + path, "bs=65536", data=data)
    verify_slots(autosave, saved)
    launch()
    find("Could not resume the autosave.*", recover)


def launch():
    shell("am", "start", "-W", "-n", component)


require_empty()
component = shell("cmd", "package", "resolve-activity", "--brief", package).splitlines()[-1]
if not component.startswith(package + "/"):
    parser.error("Install the Midgard APK first")
with zipfile.ZipFile(args.fixture) as archive:
    if not all("rgame_9." + ext in archive.namelist() for ext in ("rgp", "rgt", "rgj")) or archive.testzip():
        parser.error("Expected a complete manual checkpoint")
fixture = args.fixture.read_bytes()
args.evidence.mkdir(parents=True, exist_ok=True)
rotation = shell("wm", "user-rotation")
if not re.fullmatch(r"free|lock [0-3]", rotation):
    parser.error(f"Unexpected wm user-rotation response: {rotation!r}")
try:
    shell("wm", "user-rotation", "lock", "0")
    launch()
    tap("Quick start · Viking")
    check_map(0)
    check_map(1)
    shell("wm", "user-rotation", "lock", "0")
    find("MIDGARD.*Turn 0", rotation=0)
    require_empty()

    broken = b"broken autosave"
    seed(broken, fixture)
    tap(recover, "Cancel")
    find(recover)
    verify_slots(broken, fixture)
    print("OK  Cancel preserved both slots", flush=True)

    # Keep the outer archive, player and terrain valid to exercise journal failures.
    buffer = io.BytesIO()
    with zipfile.ZipFile(args.fixture) as src, zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as dst:
        for name in src.namelist():
            part = src.read(name)
            dst.writestr(name, part[:-1] if name == "rgame_9.rgj" else part)
    damaged = buffer.getvalue()
    seed(broken, damaged)
    tap(recover, "Replace autosave")
    find("Recovery failed.*", "Export report")
    verify_slots(broken, damaged)
    screenshot("recovery-failed")
    print("OK  Failed recovery preserved both slots", flush=True)

    seed(broken, fixture)
    tap(recover, "Replace autosave")
    find("Recovered manual save", "MIDGARD.*Turn 2", "HP 30/30.*32, 11")
    verify_slots(fixture, fixture)
    screenshot("recovered")
    shell("am", "force-stop", package)
    launch()
    find("Resumed on this device", "MIDGARD.*Turn 2", "HP 30/30.*32, 11")
    verify_slots(fixture, fixture)
    print("OK  Recovered exact manual checkpoint and relaunched")
except Exception:
    screenshot("failure")
    raise
finally:
    shell("wm", "user-rotation", *rotation.split())
