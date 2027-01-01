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
fixtures = parser.add_mutually_exclusive_group()
fixtures.add_argument("--touch", type=Path, help="Run touch/hunger checks on a fresh TouchTest AVD")
fixtures.add_argument("--languages", action="store_true", help="Switch languages and restart on a fresh LanguageTest AVD")
fixtures.add_argument("--backfire", type=Path, help="Run risky banishment on a fresh OrbTest AVD")
fixtures.add_argument("--orb", type=Path, help="Run only orb targeting on a fresh OrbTest AVD")
fixtures.add_argument("--locus", type=Path, help="Run only Locus Mastery targeting on a fresh LocusTest AVD")
fixtures.add_argument("--terrain", type=Path, help="Run only mountain inspection using this checkpoint on a fresh Wave58Test AVD")
fixtures.add_argument("--death", type=Path, help="Run game-over checks using a dead checkpoint on a fresh DeathTest AVD")
fixtures.add_argument("--blessing", type=Path, help="Bless Traveling before reading it on a fresh TravelTest AVD")
fixtures.add_argument("--ocarina", type=Path, help="Play the glass ocarina and return to the Village on a fresh OcarinaTest AVD")
fixtures.add_argument("--vampire", type=Path, help="Cancel and attack visible undead on a fresh VampireTest AVD")
fixtures.add_argument("--melee", type=Path, help="Confirm a deliberate strike on a fresh ThokkTest AVD")
parser.add_argument("--thokk", type=Path, help="Check protected soul ring removal with --melee")
fixtures.add_argument("--enchant", type=Path, help="Enchant the Blacksmith's anvil on a fresh EnchantTest AVD")
fixtures.add_argument("--identify", type=Path, help="Identify a masked wand and make a wish on a fresh IdentifyTest AVD")
fixtures.add_argument("--recharge", type=Path, help="Recharge an empty wand on a fresh RechargeTest AVD")
fixtures.add_argument("--wish", type=Path, help="Cancel and submit a wish on a fresh WishTest AVD")
fixtures.add_argument("--travel", type=Path, help="Read blessed Traveling on a fresh TravelTest AVD")
parser.add_argument("--crossroads", type=Path, help="Also test the pressed disk and red exit with --travel")
fixtures.add_argument("--shop", type=Path, help="Buy, sell and settle shop credit on a fresh ShopTest AVD")
fixtures.add_argument("--sail", type=Path, help="Launch Skidbladnir and return to shore on a fresh SailTest AVD")
fixtures.add_argument("--dig", type=Path, help="Swing a pick and dig a shaft on a fresh DigTest AVD")
fixtures.add_argument("--outcomes", type=Path, nargs=2, metavar=("VICTORY", "DEFEAT"),
                      help="Resolve and restore both battles on a fresh OutcomeTest AVD")
fixtures.add_argument("--gjall", type=Path, help="Cancel and sound Gjall on a fresh GjallTest AVD")
fixtures.add_argument("--death-wand", type=Path, help="Cancel and fire the last charge on a fresh DeathWandTest AVD")
fixtures.add_argument("--gem", type=Path, help="Cancel and fire a black gem on a fresh GemTest AVD")
fixtures.add_argument("--scroll", type=Path, help="Cancel and read Recall on a fresh ScrollTest AVD")
fixtures.add_argument("--stairs", type=Path, help="Descend and return on a fresh StairsTest AVD")
fixtures.add_argument("--sleep", type=Path, help="Resume a turn-zero sleeping hero on a fresh SleepTest AVD")
parser.add_argument("--forced-landing", type=Path, help="Also check Locus Mastery during forced turns with --sleep")
parser.add_argument("--recovery", type=Path, help="Live Viking turn-2 manual save for --death")
args = parser.parse_args()
if bool(args.melee) != bool(args.thokk):
    parser.error("Supply --melee and --thokk together")
if args.crossroads and not args.travel:
    parser.error("--crossroads requires --travel")
if args.forced_landing and not args.sleep:
    parser.error("--forced-landing requires --sleep")
if bool(args.death) != bool(args.recovery):
    parser.error("Supply --death and --recovery together")
if not re.fullmatch(r"emulator-\d+", args.serial):
    parser.error("Use a disposable Android emulator")
args.evidence.mkdir(exist_ok=True, parents=True)
package = "org.norseworld.midgard.prototype"


def adb(*parts, data=None):
    return subprocess.check_output(["adb", "-s", args.serial, *parts], input=data, timeout=45)


def shell(*parts):
    return adb("shell", *parts).decode().strip()


def launch():
    component = shell("cmd", "package", "resolve-activity", "--brief", package).splitlines()[-1]
    if not component.startswith(package + "/"):
        raise RuntimeError("Install the x86-64 Midgard APK first")
    shell("am", "start", "-W", "-n", component)


def find(pattern, timeout=15, rotation=None, *, picker=False, return_label=False):
    deadline = time.monotonic() + timeout
    labels = []
    while time.monotonic() < deadline:
        shell("uiautomator", "dump", "/sdcard/midgard-test.xml")
        root = ET.fromstring(adb("exec-out", "cat", "/sdcard/midgard-test.xml"))
        if rotation is not None and root.get("rotation") != str(rotation):
            continue
        labels = []
        for node in root.iter("node"):
            if picker:
                if not node.get("package", "").endswith(".documentsui"):
                    continue
            elif node.get("package") != package:
                continue
            label = node.get("content-desc") or node.get("text") or node.get("hint") or ""
            labels.append(label)
            if re.fullmatch(pattern, re.sub(r"   (Food|Еда) -?\d+$", "", label), re.I | re.S) or re.fullmatch(pattern,label,re.I|re.S):
                if return_label:
                    return label
                return [int(n) for n in re.findall(r"\d+", node.get("bounds"))]
    screenshot("failure")
    raise AssertionError(f"Expected {pattern!r}, saw {labels!r}")


def scale_for(width, height):
    density = int(shell("wm","density").split()[-1]) / 160
    cols = min(61,max(7,round(width / (41*density)) | 1))
    rows = min(39,max(5,round(height / (41*density)*32/30) | 1))
    return min(width / (32*cols), height / (30*rows))


def map_tile(dx, dy, hold=False):
    left, top, right, bottom = find("Map · Tap to move, hold to inspect|Карта · Нажмите для движения, удерживайте для осмотра")
    scale = scale_for(right-left,bottom-top)
    x = str(round((left+right)/2 + dx*scale*32))
    y = str(round((top+bottom)/2 + dy*scale*30))
    if hold:
        shell("input", "swipe", x, y, x, y, "550")
    else:
        shell("input", "tap", x, y)


def tap(*patterns):
    for pattern in patterns:
        steps = {"West":(-1,0),"East":(1,0),"Northwest":(-1,-1),"Запад":(-1,0)}
        if pattern in steps:
            map_tile(*steps[pattern])
            continue
        x1, y1, x2, y2 = find(pattern)
        shell("input", "tap", str((x1+x2)//2), str((y1+y2)//2))
        print("Tapped", pattern, flush=True)
        time.sleep(.3)


def enter_text(text):
    # Android's input command uses %s for a literal space.
    shell("input", "text", text.replace(" ", "%s"))
    if "mInputShown=true" in shell("dumpsys", "input_method"):
        shell("input", "keyevent", "BACK")
    find(re.escape(text))


def screenshot(name):
    (args.evidence / (name + ".png")).write_bytes(adb("exec-out", "screencap", "-p"))


def reject_visible(pattern):
    # Inspect the complete UI dump that satisfied the preceding find().
    root = ET.fromstring(adb("exec-out", "cat", "/sdcard/midgard-test.xml"))
    for node in root.iter("node"):
        label = node.get("content-desc") or node.get("text") or ""
        if node.get("package") == package and re.fullmatch(pattern, label, re.I | re.S):
            raise AssertionError(f"Unexpected control or status {label!r}")


def restart_at(turn):
    find(f"MIDGARD.*Turn {turn}", timeout=30)
    saved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    shell("am", "force-stop", package)
    launch()
    find(f"MIDGARD.*Turn {turn}", timeout=55)
    verify_file("viking.zip", saved)
    return saved


def require_fixture_device(name):
    if adb("emu", "avd", "name").decode().splitlines()[0] != name:
        parser.error(f"Use a disposable {name} emulator for this fixture")


def verify_file(name, expected):
    if adb("exec-out", "run-as", package, "cat", "files/" + name) != expected:
        raise AssertionError(f"Unexpected contents of {name}")

def seed(name, data):
    adb("shell", "-T", "run-as", package, "dd", "of=files/" + name, "bs=65536", data=data)
    verify_file(name, data)


if args.touch:
    require_fixture_device("TouchTest")
if args.languages:
    require_fixture_device("LanguageTest")
if args.ocarina:
    require_fixture_device("OcarinaTest")
if args.vampire:
    require_fixture_device("VampireTest")
if args.melee:
    require_fixture_device("ThokkTest")
if args.enchant:
    require_fixture_device("EnchantTest")
if args.identify:
    require_fixture_device("IdentifyTest")
if args.recharge:
    require_fixture_device("RechargeTest")
if args.wish:
    require_fixture_device("WishTest")
if args.travel or args.blessing:
    require_fixture_device("TravelTest")
if args.shop:
    require_fixture_device("ShopTest")
if args.sail:
    require_fixture_device("SailTest")
if args.dig:
    require_fixture_device("DigTest")
if args.outcomes:
    require_fixture_device("OutcomeTest")
if args.gjall:
    require_fixture_device("GjallTest")
if args.death_wand:
    require_fixture_device("DeathWandTest")
if args.gem:
    require_fixture_device("GemTest")
if args.scroll:
    require_fixture_device("ScrollTest")
if args.stairs:
    require_fixture_device("StairsTest")
if args.death:
    require_fixture_device("DeathTest")
if args.sleep:
    require_fixture_device("SleepTest")

# Never clear, uninstall or overwrite a tester's saved progress.
if "files" in shell("run-as", package, "ls").splitlines() and ".zip" in shell("run-as", package, "ls", "files"):
    parser.error("This installation already has a checkpoint. Use a fresh emulator.")

if args.touch:
    fixture = args.touch.read_bytes()
    shell("run-as",package,"mkdir","-p","files")
    seed("viking.zip",fixture)
    launch()
    find(".*Hungry!.*",timeout=55)
    screenshot("hungry")
    map_tile(0,1,hold=True)
    find("Terrain · 33, 13")
    tap("Close","Inventory","Aim wand")
    find("Cancel")
    screenshot("aim")
    map_tile(1,2)
    find("Cancel")
    tap("Cancel")
    verify_file("viking.zip",fixture)
    tap(".*Hungry!.*","Eat")
    find("MIDGARD.*Turn 2")
    reject_visible(".*Hungry!.*")
    tap("Inventory","Aim wand")
    map_tile(0,2)
    find("MIDGARD.*Turn 3")
    screenshot("fired")
    print("OK Android hunger, inspection, aim, cancellation and eating")
    raise SystemExit(0)

if args.languages:
    launch()
    find("Quick start · Viking", timeout=55)
    tap("Русский")
    find("Выберите героя.*", timeout=45)
    screenshot("russian-heroes")
    tap("Быстрый старт · Викинг")
    find("МИДГАРД.*Ход 0")
    find("Карта · Нажмите для движения, удерживайте для осмотра")
    tap("Вещи")
    find("Вещи.*Вес .*")
    screenshot("russian-inventory")
    tap("Закрыть", "Ждать")
    find("МИДГАРД.*Ход 1")
    tap("Меню", "Сохранить игру")
    find("Ручное сохранение · Ход 1")
    manual = adb("exec-out", "run-as", package, "cat", "files/viking.zip.manual")
    tap("Запад")
    find("МИДГАРД.*Ход 2")
    saved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not manual or not saved or saved == manual:
        raise AssertionError("Expected distinct saves at turns one and two")

    shell("am", "force-stop", package)
    launch()
    find("МИДГАРД.*Ход 2", timeout=55)
    find(r"ОЗ 30/30\s+ОМ 0/0\s+32, 11")
    screenshot("russian-resumed")
    verify_file("viking.zip", saved)
    verify_file("viking.zip.manual", manual)
    tap("Меню", "English")
    find("MIDGARD.*Turn 2", timeout=45)
    find(r"HP 30/30\s+MP 0/0\s+32, 11")
    verify_file("viking.zip", saved)
    verify_file("viking.zip.manual", manual)
    restart_at(2)
    tap("Menu", "Load game", "Load saved game")
    find("MIDGARD.*Turn 1", timeout=45)
    find("HP 30/30.*33, 11")
    verify_file("viking.zip.manual", manual)
    screenshot("english-loaded")
    print("OK  Android English/Russian switch, Cyrillic controls, cold restarts and both saves")
    raise SystemExit(0)

if args.vampire:
    fixture = args.vampire.read_bytes()
    if not fixture:
        parser.error("Empty Vampire fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    initial = find(r"HP 30/30\s+MP 0/0\s+33, 11", return_label=True)
    target = ("Actions", "Melee attack", r"→\s+vampire · 34, 11")
    tap(*target)
    find(".*Attacking costs one turn and can hurt allies.*")
    find("Attack vampire")
    screenshot("vampire-confirm")
    tap("Close")
    find("MIDGARD.*Turn 0")
    find(re.escape(initial))
    verify_file("viking.zip", fixture)

    tap(*target, "Attack vampire")
    find("MIDGARD.*Turn 1", timeout=30)
    stats = find(r"HP \d+/\d+\s+MP \d+/\d+\s+33, 11", return_label=True)
    tap("Actions", "Recent messages")
    # Check the player's attack regardless of the hit and retaliation rolls.
    find(r"(?:.*\n)?Erik attacks? vampire\.(?:\n.*)?")
    screenshot("vampire-attack")
    tap("Close")
    saved = restart_at(1)
    if not saved or saved == fixture:
        raise AssertionError("Melee attack did not update the checkpoint")
    find(re.escape(stats))
    print("OK  Android visible Vampire, canceled melee, confirmed attack and restored turn after restart")
    raise SystemExit(0)

if args.melee:
    before, captured = args.melee.read_bytes(), args.thokk.read_bytes()
    if not before or not captured:
        parser.error("Empty melee or Thokk checkpoint")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", before)
    launch()
    find("MIDGARD.*Turn 186", timeout=55)
    target = ("Actions", "Melee attack", r".*Thokk · \d+, \d+")
    tap(*target)
    find(".*Attacking costs one turn and can hurt allies.*")
    find("Attack Thokk")
    screenshot("melee-confirm")
    tap("Close")
    find("MIDGARD.*Turn 186")
    verify_file("viking.zip", before)
    tap(*target, "Attack Thokk")
    restart_at(187)
    screenshot("melee-restored")
    print("OK  Android melee cancellation and one committed attack after restart", flush=True)

    # The later capture is a separate checkpoint from the seeded shared route.
    shell("am", "force-stop", package)
    seed("viking.zip", captured)
    launch()
    find("MIDGARD.*Turn 194", timeout=55)
    prompt = ".*Thokk's soul is in your ring.*"
    ring = r"ring of soul trapping \(Thokk\)"
    find(prompt)
    screenshot("thokk-prompt")
    tap("Inventory", "Equipped · " + ring, "Close")
    find("MIDGARD.*Turn 194")
    find(prompt)
    verify_file("viking.zip", captured)
    tap("Inventory", "Equipped · " + ring, "Remove")
    restart_at(195)
    reject_visible(prompt)
    tap("Inventory")
    find(ring)
    reject_visible("Equipped · " + ring)
    screenshot("thokk-packed")
    print("OK  Android protected removal and packed soul ring after restart")
    raise SystemExit(0)

if args.enchant:
    fixture = args.enchant.read_bytes()
    if not fixture:
        parser.error("Empty Deep Caves fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    title = find(r"MIDGARD.*Turn \d+", timeout=55, return_label=True)
    turn = int(title.split()[-1])
    find(r"HP .*67, 0")
    # The Blacksmith picked up one scroll. Its unidentified appearance varies.
    scroll = r"(?:.+ scroll|scroll of enchantment)"
    aim = ("Inventory", scroll, "Read")
    tap(*aim)
    find("anvil")
    reject_visible("platinum anvil")
    screenshot("enchant-targets")
    tap("Close")
    find(re.escape(title))
    verify_file("viking.zip", fixture)

    tap(*aim, "anvil")
    find(f"MIDGARD.*Turn {turn + 1}", timeout=30)
    stats = find(r"HP .*67, 0", return_label=True)
    saved = restart_at(turn + 1)
    if not saved or saved == fixture:
        raise AssertionError("Enchantment did not update the checkpoint")
    find(re.escape(stats))
    tap("Inventory")
    find("platinum anvil")
    reject_visible("anvil|" + scroll)
    screenshot("enchant-restored")
    tap("Close")
    find(f"MIDGARD.*Turn {turn + 1}")
    verify_file("viking.zip", saved)
    print(f"OK  Android Enchantment cancellation and Platinum Anvil on turn {turn + 1} after restart")
    raise SystemExit(0)

if args.identify:
    fixture = args.identify.read_bytes()
    if not fixture:
        parser.error("Empty Identification fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    source = r"scroll\s+of identification"
    aim = ("Inventory", source, "Read")
    tap(*aim)
    # Unidentified appearances vary between worlds. Select the same visible name.
    masked = find(r".+ wand", return_label=True)
    reject_visible(".*(wishing|phasing).*")
    screenshot("identify-targets")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)

    tap(*aim, re.escape(masked))
    saved = restart_at(1)
    if not saved or saved == fixture:
        raise AssertionError("Identification did not update the checkpoint")
    tap("Inventory")
    charged = r"wand of wishing \(2\)"
    find(charged)
    reject_visible(source + "|" + re.escape(masked) + "|.*phasing.*")
    screenshot("identify-restored")
    tap(charged, "Make a wish", "Item name")
    enter_text("ring of invisibility")
    tap("Wish")
    restart_at(2)
    tap("Inventory")
    find(r"wand of wishing \(1\)")
    find("ring of invisibility.*")
    reject_visible(source + "|" + charged)
    screenshot("identify-wish")
    print("OK  Android Identification cancellation, masked targets, revealed wand and charged wish after restart")
    raise SystemExit(0)

if args.recharge:
    fixture = args.recharge.read_bytes()
    if not fixture:
        parser.error("Empty Recharging fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    source = r"scroll\s+of recharging"
    empty = r"wand of wishing \(0\)"
    aim = ("Inventory", source, "Read")
    tap(*aim)
    find(empty)
    reject_visible(source)
    screenshot("recharge-targets")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)
    tap(*aim, empty)
    restart_at(1)
    tap("Inventory")
    find(r"wand of wishing \(1\)")
    reject_visible(source)
    reject_visible(empty)
    screenshot("recharge-restored")
    print("OK  Android Recharging cancellation and one charge after restart")
    raise SystemExit(0)

if args.wish:
    fixture = args.wish.read_bytes()
    if not fixture:
        parser.error("Empty wishing fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    wish = ("Inventory", r"wand of wishing \(2\)", "Make a wish")
    tap(*wish, "Item name")
    enter_text("glass ocarina")
    screenshot("wish-input")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)

    tap(*wish)
    # The hint is visible again only if the canceled text was discarded.
    tap("Item name")
    enter_text("glass ocarina")
    tap("Wish")
    find("MIDGARD.*Turn 1", timeout=30)
    saved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 1", timeout=55)
    verify_file("viking.zip", saved)
    tap("Inventory")
    find(r"wand of wishing \(1\)")
    find("glass ocarina")
    screenshot("wish-restored")
    print("OK  Android wish cancellation, input reset, charge and item after restart", flush=True)

    # Hero creation uses the same Android text dialog as Wishing.
    tap("Close", "Menu", "New game", "Conjurer", "Hero name")
    enter_text("Astrid")
    tap("Start new game")
    find("New game · Astrid", 150)
    tap("Character")
    find("Astrid · conjurer")
    screenshot("wish-new-hero")
    print("OK  Android hero name after wishing")
    raise SystemExit(0)

if args.travel or args.blessing or args.ocarina:
    def check_layer(turn, layers, land=None):
        # On a fresh emulator the system document picker defaults to Downloads.
        name = "Midgard-report.txt"
        if name in shell("ls", "/sdcard/Download").splitlines():
            parser.error("Use a fresh emulator without an existing report")
        tap("Menu", "Diagnostics", "Export report")
        x1, y1, x2, y2 = find("Save", picker=True)
        shell("input", "tap", str((x1+x2)//2), str((y1+y2)//2))
        find(f"MIDGARD.*Turn {turn}")
        path = "/sdcard/Download/" + name
        report = shell("cat", path).splitlines()
        if f"Turn: {turn}" not in report or not any(f"Layer: {layer}" in report for layer in layers):
            raise AssertionError(f"Expected layer in {layers} on turn {turn}, saw {report[:8]}")
        if land is not None and f"Land: {land}" not in report:
            raise AssertionError(f"Expected land {land} on turn {turn}, saw {report[:8]}")
        print(next(line for line in report if line.startswith("Layer: ")), flush=True)
        shell("mv", "-n", path, f"/sdcard/Download/Midgard-turn-{turn}.txt")

if args.ocarina:
    fixture = args.ocarina.read_bytes()
    if not fixture:
        parser.error("Empty ocarina fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 1", timeout=55)
    tap("Character")
    find(r".*Active effects\n.*Time stop\n.*Abilities\n.*Skills\n.*")
    reject_visible(r".*Musical acuity \(\d+\).*")
    tap("Close")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", fixture)

    play = ("Inventory", "glass ocarina", "Play ocarina")
    tap(*play)
    find("Play anyway")
    reject_visible("Village")
    screenshot("ocarina-untrained")
    tap("Close")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", fixture)

    tap(*play, "Play anyway")
    away = restart_at(2)
    check_layer(2, (411,), land=392)  # Muspelheim
    previous = shell("wm", "user-rotation").split()
    try:
        for rotation, orientation in [(0, "portrait"), (1, "landscape")]:
            shell("wm", "user-rotation", "lock", str(rotation))
            find("MIDGARD.*Turn 2", timeout=45, rotation=rotation)
            tap("Character")
            left, top, right, bottom = find(
                r".*Active effects\n.*Time stop\n.*Abilities\n.*Musical acuity \(1\)\n.*Skills\n.*")
            screenshot("character-" + orientation)
            # Android exposes the entire text in one node, even when clipped.
            # Exercise the actual dialog scroller on smaller displays.
            root = ET.fromstring(adb("exec-out", "cat", "/sdcard/midgard-test.xml"))
            if any(n.get("package") == package and n.get("scrollable") == "true" for n in root.iter("node")):
                x = str((left + right) // 2)
                for _ in range(3):
                    shell("input", "swipe", x, str(bottom - 20), x, str(top + 20), "200")
                find("Close")
                screenshot("character-" + orientation + "-end")
            tap("Close")
            find("MIDGARD.*Turn 2")
            verify_file("viking.zip", away)
    finally:
        shell("wm", "user-rotation", *previous)
    print("OK  Android Character effects, new ability and skills across rotation and restart", flush=True)

    tap(*play)
    find("Village")
    reject_visible("Play anyway")
    screenshot("ocarina-trained")
    tap("Close")
    find("MIDGARD.*Turn 2")
    verify_file("viking.zip", away)

    tap(*play, "Village")
    restart_at(3)
    check_layer(3, (401,), land=371)  # Village in Midgard
    screenshot("ocarina-village")
    tap("Inventory")
    find("glass ocarina")
    print("OK  Android ocarina cancellations, Muspelheim and trained Village return after restart")
    raise SystemExit(0)

if args.travel or args.blessing:
    fixture = (args.travel or args.blessing).read_bytes()
    if not fixture:
        parser.error("Empty Traveling fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    travel = r"scroll\s+of traveling"
    blessed = travel + r" \(b\)"
    if args.blessing:
        source = r"scroll\s+of blessing"
        aim = ("Inventory", source, "Read")
        tap(*aim)
        find("Equipped · mace")
        find(travel)
        reject_visible(source)
        screenshot("blessing-targets")
        tap("Close")
    else:
        tap("Inventory", blessed, "Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)

    if args.blessing:
        tap(*aim, travel)
        restart_at(1)
        tap("Inventory")
        find(blessed)
        reject_visible(source + ".*")
        screenshot("blessing-restored")
        tap("Close")
        print("OK  Android Blessing cancellation and target after restart", flush=True)

    arrival = 2 if args.blessing else 1
    tap("Inventory", blessed, "Read")
    restart_at(arrival)
    screenshot("crossroads-arrival")
    tap("Inventory")
    find("Inventory.*Weight .*")
    reject_visible(travel + ".*")
    tap("Close")
    check_layer(arrival, (409,))
    print("OK  Android Traveling consumption and Crossroads arrival", flush=True)

    if args.crossroads:
        disks = args.crossroads.read_bytes()
        if not disks:
            parser.error("Empty Crossroads fixture")
        shell("am", "force-stop", package)
        seed("viking.zip", disks)
        launch()
        find("MIDGARD.*Turn 25", timeout=55)
        find("HP .*37, 7")
        tap("Northwest")
        restart_at(26)
        find("HP .*36, 6")
        screenshot("crossroads-disk")
        tap("Northwest")
        restart_at(27)
        screenshot("crossroads-exit")
        check_layer(27, (411, 412))
        print("OK  Android pressed disk restart and red exit")
    raise SystemExit(0)

if args.shop:
    fixture = args.shop.read_bytes()
    if not fixture:
        parser.error("Empty shop fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP .*37, 10")
    tap("Actions", "Shop")
    find(r"Shop · .*\n2000 gold · Debt 0\n.*")
    reject_visible("Pick up · leather armor")
    tap("Buy on credit · 96 gold · leather armor")
    find("MIDGARD.*Turn 0")
    tap("Actions", "Shop")
    find(r"Shop · .*\n2000 gold · Debt 96\n.*")
    screenshot("shop-credit")
    tap("Close", "Inventory", "leather armor", "Sell for 40 gold")
    find("MIDGARD.*Turn 0")
    tap("Actions", "Shop")
    find(r"Shop · .*\n2000 gold · Debt 56\n.*")
    screenshot("shop-resale")
    tap("Pay 56 gold")
    find("MIDGARD.*Turn 0")
    settled = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not settled or settled == fixture:
        raise AssertionError("Same-turn trade did not update the checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP .*37, 10")
    verify_file("viking.zip", settled)
    tap("Actions", "Shop")
    find(r"Shop · .*\n1944 gold · Debt 0\n.*")
    reject_visible("Pay .* gold")
    screenshot("shop-settled")
    print("OK  Android shop credit, resale and payment after same-turn restart")
    raise SystemExit(0)

if args.sail:
    fixture = args.sail.read_bytes()
    if not fixture:
        parser.error("Empty sailing fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 1", timeout=55)
    find("HP .*26, 6")
    aim = ("Inventory", "Skidbladnir", "Launch ship")
    southeast = r"↘\s+Southeast"
    tap(*aim)
    find(southeast)
    screenshot("ship-aim")
    tap("Close")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", fixture)

    tap(*aim, southeast)
    find("MIDGARD.*Turn 2", timeout=30)
    find("HP .*27, 7")
    tap("East")
    find("MIDGARD.*Turn 3")
    find("HP .*28, 7")
    tap("Actions", "Pick up", "Pick up · Knowledge helm")
    find("MIDGARD.*Turn 4")
    afloat = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not afloat or afloat == fixture:
        raise AssertionError("No sailing checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 4", timeout=55)
    find("HP .*28, 7")
    verify_file("viking.zip", afloat)
    tap("Inventory")
    find("Knowledge helm")
    tap("Skidbladnir")
    find(r".*Sailing\. Move onto land to disembark\.")
    reject_visible("Drop|Launch ship")
    screenshot("ship-afloat")
    tap("Close", "West")
    find("MIDGARD.*Turn 5")
    find("HP .*27, 7")
    tap("Northwest")
    find("MIDGARD.*Turn 6")
    find("HP .*26, 6")
    tap("Inventory")
    find("Knowledge helm")
    tap("Skidbladnir")
    find("Launch ship")
    screenshot("ship-ashore")
    print("OK  Android ship cancellation, launch, cargo after restart and landing")
    raise SystemExit(0)

if args.dig:
    fixture = args.dig.read_bytes()
    if not fixture:
        parser.error("Empty digging fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP .*36, 2")
    # A westward move fails until the adjacent tree is removed.
    tap("West")
    find("MIDGARD.*Turn 1", timeout=30)
    find("HP .*36, 2")
    screenshot("pick-blocked")
    shell("am", "force-stop", package)
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    aim = ("Inventory", "pick axe", "Swing pickaxe")
    west = r"←\s+West"
    tap(*aim)
    find(west)
    screenshot("pick-aim")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)

    tap(*aim, west)
    find("MIDGARD.*Turn 1", timeout=30)
    find("HP .*36, 2")
    felled = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not felled or felled == fixture:
        raise AssertionError("Pick swing did not update the checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 1", timeout=55)
    find("HP .*36, 2")
    verify_file("viking.zip", felled)
    tap("West")
    find("MIDGARD.*Turn 2", timeout=30)
    find("HP .*35, 2")
    screenshot("pick-walk")
    print("OK  Android pick cancellation, tree felling and movement after restart", flush=True)

    # Start the wand route from the same untouched site.
    shell("am", "force-stop", package)
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP .*36, 2")
    wand = r"wand of tunneling \(2\)"
    tap("Inventory", wand)
    find("Dig down")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)

    tap("Inventory", wand, "Dig down")
    find("Passage opened below · Saved", timeout=30)
    find("MIDGARD.*Turn 1")
    find("HP .*36, 2")
    screenshot("shaft-opened")
    opened = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not opened or opened == fixture:
        raise AssertionError("Digging did not update the checkpoint")
    tap("Inventory", r"wand of tunneling \(1\)", "Close")
    tap("Actions", "Go down")
    find(r"Go down\?.*cannot climb back up.*")
    screenshot("shaft-warning")
    tap("Close")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", opened)

    tap("Actions", "Go down", "Descend anyway")
    find("MIDGARD.*Turn 2", timeout=30)
    find("HP .*36, 2")
    descended = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not descended or descended == opened:
        raise AssertionError("Descent did not update the checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 2", timeout=55)
    find("HP .*36, 2")
    tap("Actions", "Go up")
    find(r"No Lazlul's rope\.")
    screenshot("shaft-no-rope")
    tap("Close")
    find("MIDGARD.*Turn 2")
    verify_file("viking.zip", descended)
    print("OK  Android wand digging, canceled descent and no-rope climb refusal after restart")
    raise SystemExit(0)

if args.outcomes:
    victory, defeat = [path.read_bytes() for path in args.outcomes]
    if not victory or not defeat:
        parser.error("Empty outcome fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    for fixture, result in ((victory, "Victory"), (defeat, "Defeat")):
        seed("viking.zip", fixture)
        launch()
        title = find(r"MIDGARD.*Turn \d+", timeout=55, return_label=True)
        turn = int(title.split()[-1])
        reject_visible(r"(Victory|Defeat) · .*")
        tap("Wait")
        find(f"MIDGARD.*Turn {turn + 1}", timeout=30)
        recorded = find(result + r" · Ragnarok.+", return_label=True)
        saved = restart_at(turn + 1)
        if not saved or saved == fixture:
            raise AssertionError(f"{result} did not update the checkpoint")
        find(re.escape(recorded))
        tap("Character")
        find(re.escape(recorded) + r"\n.*")
        screenshot("ragnarok-" + result.lower())
        tap("Close")
        find(f"MIDGARD.*Turn {turn + 1}")
        verify_file("viking.zip", saved)
        print(f"OK  Android Ragnarok {result} on turn {turn + 1} in status and Character after restart", flush=True)
        shell("am", "force-stop", package)
    raise SystemExit(0)

if args.gjall:
    fixture = args.gjall.read_bytes()
    if not fixture:
        parser.error("Empty Gjall fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    prompt = ("Inventory", "Gjall", "Sound Gjall")
    tap(*prompt)
    find(".*starts the final battle immediately.*")
    find("Start Ragnarök")
    screenshot("gjall-confirm")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)
    tap(*prompt, "Start Ragnarök")
    saved = restart_at(1)
    if not saved or saved == fixture:
        raise AssertionError("Sounding Gjall did not update the checkpoint")
    tap("Inventory", "Gjall")
    find("Drop")
    reject_visible("Sound Gjall|Start Ragnarök")
    screenshot("gjall-restored")
    tap("Close")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", saved)
    print("OK  Android Gjall cancellation, confirmed battle and retained horn after restart")
    raise SystemExit(0)

if args.death_wand:
    fixture = args.death_wand.read_bytes()
    if not fixture:
        parser.error("Empty Death wand fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    initial = find(r"HP 30/30\s+MP 0/0\s+33, 11", return_label=True)
    aim = ("Inventory", r"wand of death \(1\)", "Aim wand")
    west = r"←\s+West"
    tap(*aim)
    find(".*Rays may reflect.*")
    find("Cancel")
    screenshot("death-wand-aim")
    tap("Cancel")
    find("MIDGARD.*Turn 0")
    find(re.escape(initial))
    verify_file("viking.zip", fixture)

    tap(*aim)
    map_tile(-1,0)
    find("MIDGARD.*Turn 1", timeout=30)
    # A kill can raise level and health. Compare against this shot's actual result.
    stats = find(r"HP \d+/\d+\s+MP \d+/\d+\s+33, 11", return_label=True)
    tap("Character")
    sheet = find(r"HP .*Level \d+\s+·\s+Experience \d+.*", return_label=True)
    tap("Close")
    saved = restart_at(1)
    if not saved or saved == fixture:
        raise AssertionError("Death wand did not update the checkpoint")
    find(re.escape(stats))
    tap("Character")
    find(re.escape(sheet))
    tap("Close", "Inventory", r"wand of death \(0\)")
    find("Drop")
    reject_visible("Aim wand")
    screenshot("death-wand-empty")
    tap("Close")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", saved)
    print("OK  Android Death wand cancellation, final shot and empty wand after restart", stats, sheet.splitlines()[1])
    raise SystemExit(0)

if args.gem:
    fixture = args.gem.read_bytes()
    if not fixture:
        parser.error("Empty gem fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP 10/30.*33, 11")
    aim = ("Inventory", "black gem", "Aim ray")
    west = r"←\s+West"
    tap(*aim)
    find("Cancel")
    screenshot("gem-aim")
    tap("Cancel")
    find("MIDGARD.*Turn 0")
    find("HP 10/30.*33, 11")
    verify_file("viking.zip", fixture)
    tap(*aim)
    map_tile(-1,0)
    find("MIDGARD.*Turn 1", timeout=30)
    find("HP 30/30.*33, 11")
    screenshot("gem-fired")
    saved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not saved or saved == fixture:
        raise AssertionError("Gem shot did not update the checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 1", timeout=55)
    find("HP 30/30.*33, 11")
    tap(*aim)
    find("Cancel")
    screenshot("gem-restored")
    tap("Cancel")
    find("MIDGARD.*Turn 1")
    verify_file("viking.zip", saved)
    print("OK  Android gem cancellation, one westward ray, healing and retained gem after restart")
    raise SystemExit(0)

if args.scroll:
    fixture = args.scroll.read_bytes()
    if not fixture:
        parser.error("Empty scroll fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP .*33, 11")
    tap("West")
    find("MIDGARD.*Turn 1", timeout=30)
    find("HP .*32, 11")
    moved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    recall = ".*scroll of recall.*"
    tap("Inventory", recall)
    find("Read")
    screenshot("recall")
    tap("Close")
    find("MIDGARD.*Turn 1")
    find("HP .*32, 11")
    verify_file("viking.zip", moved)
    tap("Inventory", recall, "Read")
    find("MIDGARD.*Turn 2", timeout=30)
    find("HP .*33, 11")
    saved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not saved or saved == moved:
        raise AssertionError("Recall did not update the checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 2", timeout=55)
    find("HP .*33, 11")
    verify_file("viking.zip", saved)
    screenshot("recall-restored")
    tap("Inventory")
    # Cartography immediately follows Recall in the supplied inventory.
    find(".*scroll of cartography.*")
    reject_visible(recall)
    screenshot("recall-consumed")
    print("OK  Android Recall cancellation, return, consumption and restart")
    raise SystemExit(0)

if args.stairs:
    stairs = args.stairs.read_bytes()
    if not stairs:
        parser.error("Empty stairs fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", stairs)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    find("HP .*37, 2")
    tap("Actions", "Go down")
    find("MIDGARD.*Turn 1", timeout=30)
    find("HP .*15, 13")
    screenshot("caves")
    tap("Actions", "Go up")
    find("MIDGARD.*Turn 2", timeout=30)
    find("HP .*37, 2")
    checkpoint = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not checkpoint or checkpoint == stairs:
        raise AssertionError("Stair travel did not update the checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 2", timeout=55)
    find("HP .*37, 2")
    verify_file("viking.zip", checkpoint)
    screenshot("forest-restored")
    tap("Actions")
    find("Go down")
    print("OK  Android forest and cave stairs, two turns and restart")
    raise SystemExit(0)

if args.sleep:
    sleep = args.sleep.read_bytes()
    landing = args.forced_landing.read_bytes() if args.forced_landing else None
    if not sleep or landing == b"":
        parser.error("Empty forced-turn fixture")
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", sleep)
    seed("viking.zip.manual", sleep)
    launch()
    find("MIDGARD.*Turn 4", timeout=55)
    find("HP 30/30.*33, 11")
    screenshot("awake")
    wake = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if not wake or wake == sleep:
        raise AssertionError("Waking did not replace the sleeping checkpoint")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 4", timeout=55)
    verify_file("viking.zip", wake)
    tap("Wait")
    find("MIDGARD.*Turn 5")
    tap("Menu", "Load game", "Load saved game")
    find("MIDGARD.*Turn 4", timeout=45)
    find("HP 30/30.*33, 11")
    verify_file("viking.zip.manual", sleep)
    print("OK  Android Sleep, automatic wake-up, restart, Wait and manual load")

    if landing:
        shell("am", "force-stop", package)
        seed("viking.zip", landing)
        launch()
        find("Locus Mastery.*", timeout=55)
        find("MIDGARD.*Turn 5")
        find("HP .*11, 9")
        screenshot("forced-landing")
        left, top, right, bottom = find("Map · Tap to move, hold to inspect")
        scale = scale_for(right-left,bottom-top)
        x = round((left + right) / 2 + 32 * scale)
        y = round((top + bottom) / 2)
        shell("input", "tap", str(x), str(y))
        find("Land at 12, 9")
        verify_file("viking.zip", landing)
        tap("Land at 12, 9")
        find("MIDGARD.*Turn 8", timeout=30)
        find("HP .*12, 9")
        screenshot("forced-landed")
        shell("am", "force-stop", package)
        launch()
        find("MIDGARD.*Turn 8", timeout=55)
        find("HP .*12, 9")
        verify_file("viking.zip.manual", sleep)
        print("OK  Android forced turn paused for landing, resumed and persisted at 12, 9")
    raise SystemExit(0)

if args.death:
    dead = args.death.read_bytes()
    live = args.recovery.read_bytes()
    if not dead or not live or dead == live:
        parser.error("Supply distinct nonempty dead and live checkpoints")

    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", dead)
    seed("viking.zip.manual", live)
    launch()
    find("Game over", timeout=55)
    find("You have died.*Open Menu to load a save or start a new game.*")
    reject_visible(".*Turn -[0-9]+.*|HP .*|Map · Tap to move, hold to inspect|North|Northeast|East|Southeast|"
                   "South|Southwest|West|Northwest|Wait|Inventory|Actions|Spells|Character")
    screenshot("game-over")
    tap("Menu")
    find("Load game")
    find("New game")
    reject_visible("Save game|Resume|.*Turn -[0-9]+.*")
    screenshot("game-over-menu")
    tap("New game", "Conjurer")
    find("Start new game")
    tap("Close")
    find("Game over")
    tap("Menu", "Load game", "Close")
    find("Game over")
    verify_file("viking.zip", dead)
    verify_file("viking.zip.manual", live)
    tap("Menu", "New game", "Conjurer", "Start new game")
    find("MIDGARD.*Turn 0", timeout=150)
    find("Map · Tap to move, hold to inspect")
    screenshot("new-hero")
    shell("am", "force-stop", package)
    verify_file("viking.zip.manual", live)

    # Repeat from the same terminal fixture to exercise the other recovery path.
    seed("viking.zip", dead)
    launch()
    find("Game over", timeout=55)
    tap("Menu", "Load game", "Load saved game")
    find("MIDGARD.*Turn 2", timeout=45)
    find("HP 30/30.*32, 11")
    find("Map · Tap to move, hold to inspect")
    screenshot("recovered")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 2", timeout=55)
    tap("Wait")
    find("MIDGARD.*Turn 3")
    verify_file("viking.zip.manual", live)
    print("OK  Android terminal checkpoint, cancellation, new hero, manual recovery and resume")
    raise SystemExit(0)

if args.backfire:
    require_fixture_device("OrbTest")
    fixture = args.backfire.read_bytes()
    shell("run-as", package, "mkdir", "-p", "files")
    seed("viking.zip", fixture)
    launch()
    find("MIDGARD.*Turn 0", timeout=55)
    aim = ("Inventory", ".*orb of imprisoning.*", "Use orb", ".*34, 11")
    tap(*aim)
    find(".*low morality.*Vanaheim.*destroy this orb.*")
    screenshot("warning")
    tap("Close")
    find("MIDGARD.*Turn 0")
    verify_file("viking.zip", fixture)
    tap(*aim, "Use anyway")
    find("MIDGARD.*Turn 1")
    find(".*orb sucks you into its confines.*")
    saved = adb("exec-out", "run-as", package, "cat", "files/viking.zip")
    if saved == fixture:
        raise AssertionError("Backfire did not update the checkpoint")
    screenshot("backfire")
    shell("am", "force-stop", package)
    launch()
    find("MIDGARD.*Turn 1", timeout=45)
    find(".*Vanaheim.*")
    verify_file("viking.zip", saved)
    screenshot("restored")
    print("OK  Orb backfire cancellation, confirmation and restart")
    raise SystemExit(0)

if args.terrain or args.locus or args.orb:
    require_fixture_device("OrbTest" if args.orb else "LocusTest" if args.locus else "Wave58Test")
    fixture = (args.orb or args.locus or args.terrain).read_bytes()
    shell("run-as", package, "mkdir", "-p", "files")
    adb("shell", "-T", "run-as", package, "dd", "of=files/viking.zip", "bs=65536", data=fixture)
    launch()
    if args.orb:
        find("MIDGARD.*Turn 0", timeout=55)
        aim = ("Inventory", ".*orb of imprisoning.*", "Use orb")
        tap(*aim, "Yourself", "Close")
        if adb("exec-out", "run-as", package, "cat", "files/viking.zip") != fixture:
            raise AssertionError("Orb preview changed the checkpoint")
        tap(*aim, ".*34, 11")
        find("MIDGARD.*Turn 1")
        tap(*aim, "Yourself", "Enter Vanaheim")
        find("MIDGARD.*Turn 2")
        screenshot("entered")
        shell("am", "force-stop", package)
        launch()
        find("MIDGARD.*Turn 2", timeout=45)
        screenshot("restored")
        print("OK  Orb cancellation, banishment, self-entry and process restart")
        raise SystemExit(0)
    if args.locus:
        find("MIDGARD.*Turn 3", timeout=55)
        tap("Wait")
        find("Locus Mastery.*", timeout=20)
        screenshot("prompt")
        if adb("exec-out", "run-as", package, "cat", "files/viking.zip") != fixture:
            raise AssertionError("Unresolved relocation replaced the autosave")
        left, top, right, bottom = find("Map · Tap to move, hold to inspect")
        scale = scale_for(right-left,bottom-top)
        x = round((left + right) / 2 + 32 * scale)
        y = round((top + bottom) / 2 - 30 * scale)
        shell("input", "tap", str(x), str(y))
        find("Land at 11, 9")
        screenshot("choice")
        tap("Land at 11, 9")
        find("HP .*11, 9")
        find("MIDGARD.*Turn 4")
        screenshot("landed")
        shell("am", "force-stop", package)
        launch()
        find("HP .*11, 9", timeout=30)
        find("MIDGARD.*Turn 4")
        print("OK  Locus Mastery restored at 11, 9 on turn 4")
        raise SystemExit(0)
    previous = shell("wm", "user-rotation").split()
    try:
        for rotation, orientation in [(0, "portrait"), (1, "landscape")]:
            shell("wm", "user-rotation", "lock", str(rotation))
            left, top, right, bottom = find("Map · Tap to move, hold to inspect", timeout=45, rotation=rotation)
            find("HP .*10, 10")
            screenshot(orientation)
            # The adaptive bitmap is centered inside the map view.
            for offset, subject in [(0, "halcyon"), (-1, "mountain")]:
                map_tile(offset, -1, hold=True)
                find(f"Terrain · {10 + offset}, 9")
                find(".*halcyon.*mountain.*" if offset == 0 else "mountain.*")
                screenshot(orientation + "-" + subject)
                tap("Close")
                find("Map · Tap to move, hold to inspect")
            find("MIDGARD.*Turn 0")
            if adb("exec-out", "run-as", package, "cat", "files/viking.zip") != fixture:
                raise AssertionError("Inspecting terrain changed the checkpoint")
            print("OK  Android occupied and empty mountains in", orientation)
    finally:
        shell("wm", "user-rotation", *previous)
    raise SystemExit(0)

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
enter_text("Astrid")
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
