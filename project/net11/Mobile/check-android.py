"""Touch smoke test for a disposable emulator with a fresh Midgard installation."""
import argparse
from pathlib import Path
import re
import subprocess
import time
import xml.etree.ElementTree as ET

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("serial", help="emulator serial from adb devices")
parser.add_argument("evidence", type=Path)
args = parser.parse_args()
if not re.fullmatch(r"emulator-\d+", args.serial):
    parser.error("Use a disposable Android emulator")
args.evidence.mkdir(exist_ok=True, parents=True)
package = "org.norseworld.midgard.prototype"


def adb(*parts):
    return subprocess.check_output(["adb", "-s", args.serial, *parts], timeout=45)


def shell(*parts):
    return adb("shell", *parts).decode().strip()


def launch():
    component = shell("cmd", "package", "resolve-activity", "--brief", package).splitlines()[-1]
    if not component.startswith(package + "/"):
        raise RuntimeError("Install the x86-64 Midgard APK first")
    shell("am", "start", "-W", "-n", component)


def find(pattern, timeout=15):
    deadline = time.monotonic() + timeout
    labels = []
    while time.monotonic() < deadline:
        shell("uiautomator", "dump", "/sdcard/midgard-test.xml")
        root = ET.fromstring(adb("exec-out", "cat", "/sdcard/midgard-test.xml"))
        labels = []
        for node in root.iter("node"):
            if node.get("package") != package:
                continue
            label = node.get("content-desc") or node.get("text") or node.get("hint") or ""
            labels.append(label)
            if re.fullmatch(pattern, label, re.I | re.S):
                return [int(n) for n in re.findall(r"\d+", node.get("bounds"))]
    screenshot("failure")
    raise AssertionError(f"Expected {pattern!r}, saw {labels!r}")


def tap(*patterns):
    for pattern in patterns:
        x1, y1, x2, y2 = find(pattern)
        shell("input", "tap", str((x1+x2)//2), str((y1+y2)//2))
        print("Tapped", pattern, flush=True)
        time.sleep(.3)


def screenshot(name):
    (args.evidence / (name + ".png")).write_bytes(adb("exec-out", "screencap", "-p"))


# Never clear, uninstall or overwrite a tester's saved progress.
if "files" in shell("run-as", package, "ls").splitlines() and ".zip" in shell("run-as", package, "ls", "files"):
    parser.error("This installation already has a checkpoint. Use a fresh emulator.")
launch()
find("Quick start · Viking")
screenshot("heroes")
tap("Quick start · Viking", "Actions", "Talk", ".*34, 11", "Greetings")
find(".*Greetings, .*")
screenshot("talk")
tap("Close", "Actions", "Shoot", "Close", "Spells", "Close")
find("MIDGARD.*Turn 0")
tap("Wait", "West")
find("MIDGARD.*Turn 2")
find("HP 30/30.*32, 11")
checkpoint = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
tap("Menu", "Diagnostics", "Close")
find("MIDGARD.*Turn 2")
tap("Menu", "Diagnostics", "Export report")
time.sleep(2)
if "documentsui" not in shell("dumpsys", "activity", "top"):
    raise AssertionError("Document picker did not appear")
shell("input", "keyevent", "BACK")
find("MIDGARD.*Turn 2")
if not checkpoint or checkpoint != adb("exec-out", "run-as", package, "cat", "files/viking.zip"):
    raise AssertionError("Canceling export changed the checkpoint")
print("OK  Android picker cancellation preserved autosave")
tap("Menu", "Save game", "Menu", "New game", "Conjurer", "Hero name")
shell("input", "text", "Astrid")
if "mInputShown=true" in shell("dumpsys", "input_method"):
    shell("input", "keyevent", "BACK")
tap("Start new game")
find("New game · Astrid", 150)
tap("Spells", ".*1 MP", "Cast")
find("MIDGARD.*Turn 1")
find("HP .*MP 4/5.*")
shell("am", "force-stop", package)
launch()
find("MIDGARD.*Turn 1")
tap("Character")
find("Astrid · conjurer")
screenshot("character")
tap("Close", "Menu", "Load game", "Load saved game")
find("MIDGARD.*Turn 2")
find("HP 30/30.*32, 11")
print("OK  Android dialogue, cancellation, hero creation, casting and save recovery")
