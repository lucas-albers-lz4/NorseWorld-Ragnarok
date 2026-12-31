"""Exercise the default 800x600 New Game flow in play_session's private display."""
from pathlib import Path
import re
import json
import subprocess

from net11 import test_command


def portrait(frame):
    # The Viking portrait replaces this piece of the static title artwork.
    # The generation progress box and the mouse cursor are outside the crop.
    return subprocess.check_output([
        "ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(frame),
        "-vf", "crop=64:68:176:218", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"
    ], timeout=10)


# Click centres of the six visible portraits in StaticData.dbSysCreatures.
# Required kit is the fixed part of RDatabase.xml. Extra random items vary.
HEROES = {
    "Viking": ((204, 250), ("Mace", "LeatherArmor"), {}),
    "Woodsman": ((400, 250), ("LongBow", "LeatherArmor", "Arrow"), {"longBow": 50, "crossBow": 30}),
    "Sage": ((590, 250), ("Sai", "GreyCloak", "Stylus", "Scroll_Identification"), {"writing": 1}),
    "Alchemist": ((204, 400), ("Sai", "LeatherArmor", "Potion_Speed"), {"alchemy": 1}),
    "Blacksmith": ((400, 400), ("SilverSword", "ScaleMail", "Ingot"), {"ironworking": 1}),
    "Conjurer": ((590, 400), ("Sai", "GreyCloak"), {"spellcasting": 1, "mpMax": 5}),
}


def read_player(slot, include_map=False):
    # Read with the game's own deserializer in a separate process.
    mode = "inspect-start" if include_map else "inspect-player"
    data = subprocess.check_output([*test_command(), mode, str(slot)],
                                   timeout=20, text=True)
    state = json.loads(data)
    Path(f"../player-{slot}.json").write_text(data)
    return state


def player(slot, hero, include_map=False):
    state = read_player(slot, include_map)
    if (state["class"] != hero or state["name"] in ("", "Unknown") or state["state"] != "Alive"
            or state["hp"] <= 0 or (state["layer"], state["fieldX"], state["fieldY"]) != (401, 2, 2)):
        raise RuntimeError(f"Expected a living {hero} in Midgard village in slot {slot}: {state}")
    return state


def check_kit(hero, state):
    _, kit, skills = HEROES[hero]
    expected = dict(skills, money=2000 if hero == "Blacksmith" else 1000, turn=0)
    for key, value in expected.items():
        if state[key] != value:
            raise RuntimeError(f"{hero} started with {key}={state[key]}, expected {value}")
    items = {i["sign"] for i in state["items"] if i["count"] > 0}
    missing = set(kit).union(("Coin", "FoodRation", "Ring_SoulTrapping", "Potion_Curing")) - items
    if missing:
        raise RuntimeError(f"{hero} missing starting items {sorted(missing)}")
    # Check only newly generated kits. Older saves may legitimately have empty wands.
    if hero in ("Sage", "Conjurer"):
        minimum, maximum = (3, 5) if hero == "Sage" else (2, 3)
        wands = [(i["sign"], i["bonus"]) for i in state["items"] if i["sign"].startswith("Wand_")]
        if not minimum <= len(wands) <= maximum or any(charges <= 0 for _, charges in wands):
            raise RuntimeError(f"Unexpected {hero} starting wands {wands}")
        print(f"OK  {hero} starting charges {wands}")


def pack_items(state):
    # InventoryWindow shows unequipped items in save order.
    return [item for item in state["items"] if not item["equipped"]]


def free_slot(hero):
    slot = next((n for n in range(8, 0, -1) if not any(Path("save").glob(f"rgame_{n}.*"))), None)
    if slot is None:
        raise RuntimeError(f"No free checkpoint slot for the {hero}")
    return slot


def inventory_checkpoint(command, hero):
    slot = free_slot(hero)
    command(f"save {slot}")
    return slot, player(slot, hero)


def identify_item(command, before):
    pack = pack_items(before)
    scroll = next((i for i, item in enumerate(pack)
                   if item["sign"] == "Scroll_Identification" and item["identified"]), None)
    # Opening inventory identifies every item whose sign is already known.
    # Prefer new knowledge. Very rarely the whole random kit is known.
    candidates = [i for i, item in enumerate(pack)
                  if not item["identified"] and item["sign"] != "Scroll_Identification"]
    if scroll is None or not candidates:
        raise RuntimeError("Expected an identification scroll and an unidentified item")
    target = min(candidates, key=lambda i: pack[i]["known"])
    command("key i")
    command(f"right 384 {56 + 20 * scroll}")
    # UseItem consumes the scroll before the target inventory receives its click.
    row = target - int(scroll < target)
    command(f"right 384 {56 + 20 * row}")
    slot, after = inventory_checkpoint(command, "Sage")
    saved = pack_items(after)
    expected = pack[:scroll] + pack[scroll + 1:]
    if (after["turn"] != before["turn"] + 1 or
            [(i["sign"], i["count"]) for i in saved] != [(i["sign"], i["count"]) for i in expected]):
        raise RuntimeError("Expected one turn and only the identification scroll consumed")
    sign = saved[row]["sign"]
    if not saved[row]["identified"] or not saved[row]["known"]:
        raise RuntimeError(f"Expected {sign} identified and remembered in slot {slot}")
    for old, new in zip(expected, saved):
        if old["sign"] != sign and not old["known"] and (new["known"] or new["identified"]):
            raise RuntimeError(f"Unexpected knowledge of {old['sign']} from identifying {sign}")
    if pack[target]["known"]:
        print(f"OK  SDL Sage spent a scroll on already known {sign} in slot {slot}. No new knowledge tested")
    else:
        print(f"OK  SDL Sage identified and remembered {sign} in slot {slot}")


def use_speed_potion(command, before):
    pack = pack_items(before)
    row = next((i for i, item in enumerate(pack) if item["sign"] == "Potion_Speed"), None)
    if row is None or before["speedupDuration"]:
        raise RuntimeError("Expected a speed potion and no active speed effect")
    command("key i")
    command(f"right 384 {56 + 20 * row}")
    slot, after = inventory_checkpoint(command, "Alchemist")

    def count(state, sign):
        return sum(item["count"] for item in state["items"] if item["sign"] == sign)

    if (after["turn"] != before["turn"] + 1 or
            count(after, "Potion_Speed") != count(before, "Potion_Speed") - 1 or
            count(after, "Vial") != count(before, "Vial") + 1):
        raise RuntimeError("Expected one turn, one speed potion consumed and one empty vial")
    if (after["speedupDuration"] <= 0 or after["speedupMagnitude"] <= 0 or
            after["speed"] != before["speed"] + after["speedupMagnitude"]):
        raise RuntimeError("Saved speed did not reflect the potion's active effect")
    print(f"OK  SDL Alchemist drank a speed potion. Speed {before['speed']} to "
          f"{after['speed']}, {after['speedupDuration']} turns left in slot {slot}")


SPELL_ROW = "70:22:66:34"  # First spell's label, left of the cursor.


def spells(command, pixels, capture=True):
    command("key s", False)
    frame = command("right 145 44", capture)  # Spellcasting
    if not capture:
        return None
    # A map redraw can still be on screen even after the log prompts for a spell.
    # Wait for the menu frame independently of the row, which is empty at zero MP.
    for attempt in range(6):
        if attempt:
            frame = command("shot")
        if pixels(frame, "4:2:100:17")[:12] == bytes.fromhex("988b5d877e54786f49988b5d"):
            return frame
    raise RuntimeError("Spell menu border never appeared")


def restore_mana(command, before, spell_row, pixels):
    # Branch from the exhausted SDL save. The random Conjurer kit has no potions
    # other than Curing, so supply one normal Restore Magic for this branch.
    slot = free_slot("Conjurer")
    subprocess.run([*test_command(), "prepare-mana", str(slot)], check=True, timeout=30)
    staged = player(slot, "Conjurer")
    row = next(i for i, item in enumerate(pack_items(staged)) if item["sign"] == "Potion_RestoreMagic")
    command("relaunch")
    command(f"load {slot}")
    command("key i")
    command(f"right 384 {56 + 20 * row}")
    _, restored = inventory_checkpoint(command, "Conjurer")
    if (restored["mp"] != 5 or restored["mpMax"] != 5 or restored["turn"] != before["turn"] + 1 or
            restored.get("recall") != before["recall"] or
            sum(i["count"] for i in restored["items"] if i["sign"] == "Vial") != 1 or
            any(item["sign"] == "Potion_RestoreMagic" for item in restored["items"])):
        raise RuntimeError("Expected Restore Magic consumed in one turn with full MP and no marker change")

    if pixels(spells(command, pixels), SPELL_ROW) != spell_row:
        raise RuntimeError("Set Recall did not reappear after Restore Magic")
    command("right 145 44")
    _, cast = inventory_checkpoint(command, "Conjurer")
    marker = {key: before[key] for key in ("layer", "fieldX", "fieldY", "x", "y")}
    if cast.get("recall") != marker or cast["mp"] != 4 or cast["turn"] != restored["turn"] + 1:
        raise RuntimeError(f"Expected Set Recall at {marker} for one MP")
    print("OK  SDL Conjurer drank a supplied Restore Magic and replaced the marker for one MP")


def run(driver, hero, pixels):
    def command(line, capture=True):
        frame = driver.command(line, capture)
        error = re.search(r"Critical error.*|NWGameSpace\.(?:genWorld|InitBegin|InitEnd|"
                          r"doGameTurn|processGameStep)\(\):.*", driver.read_log())
        if error:
            raise RuntimeError(error.group())
        return frame

    title = portrait(command("shot"))
    command("click 400 220")  # New Game
    driver.wait_for(lambda: portrait(command("shot")) != title, "hero selection", timeout=60)
    command("key F1")         # Random name
    x, y = HEROES[hero][0]
    command(f"click {x} {y}")
    command("key Escape")     # Skip introduction
    command("click 492 386")  # Close village description
    command("key Escape")     # Leave village splash
    start_frame = command("save 0")
    initial = player(0, hero, include_map=True)
    check_kit(hero, initial)
    origin = initial["x"], initial["y"]
    turn = initial["turn"]
    print(f"OK  New {hero} with starting kit in Midgard village at {origin}, turn 0")

    # Mark the starting tile so the saved destination differs from the player
    # position after moving. Each of these two menus has one row at level 1.
    if hero == "Conjurer":
        if "recall" in initial or initial["mp"] != 5:
            raise RuntimeError("Expected an unmarked Conjurer with full mana")
        # SDL can accept another menu action before processing the pending
        # game step. Observe each turn on the HUD before sending more input.
        turn_crop = "20:14:774:192"
        previous = pixels(start_frame, turn_crop)
        for remaining in range(initial["mp"], 0, -1):
            menu = spells(command, pixels, capture=remaining == 1)
            command("right 145 44", False)  # Set Recall
            turn += 1
            for _ in range(6):
                counter = pixels(command("shot"), turn_crop)
                if counter != previous:
                    previous = counter
                    break
            else:
                raise RuntimeError(f"Turn counter did not advance after Set Recall {turn}")
        spell_row = pixels(menu, SPELL_ROW)
        if not any(spell_row):
            raise RuntimeError("Expected Set Recall with one MP left")

    # The village and spawn vary. Try other directions only if still blocked.
    # Teleport traps can legally move the hero farther than one tile.
    # Exclude them before sending input, keeping the position assertion strict.
    directions = (k for k in (6, 4, 2, 8, 3, 1, 9, 7) if str(k) not in initial["trapKeys"])
    for slot, key in enumerate(directions, 1):
        command(f"key KP_{key}")
        command(f"save {slot}")
        moved = player(slot, hero)
        position = moved["x"], moved["y"]
        current = moved["turn"]
        if moved["name"] != initial["name"]:
            raise RuntimeError("Player name changed during movement")
        if position == origin:
            # Keep blocked attempts outside the ten slots needed for later checks.
            blocked = driver.folder / f"blocked-{slot}"
            blocked.mkdir()
            for path in Path("save").glob(f"rgame_{slot}.*"):
                path.rename(blocked / path.name)
            (driver.folder / f"player-{slot}.json").rename(blocked / f"player-{slot}.json")
            turn = current
            continue
        expected = (origin[0] + (key - 1) % 3 - 1, origin[1] + 1 - (key - 1) // 3)
        if position != expected or current != turn + 1:
            raise RuntimeError(f"KP_{key}: expected {expected} turn {turn + 1}, got {position} turn {current}")
        print(f"OK  KP_{key} moved to {position} on turn {current}")
        break
    else:
        raise RuntimeError(f"No keypad direction moved the {hero} from {origin}")

    if hero == "Conjurer":
        marker = {key: initial[key] for key in ("layer", "fieldX", "fieldY", "x", "y")}
        if moved.get("recall") != marker or moved["mp"] != 0:
            raise RuntimeError(f"Expected Set Recall at {marker} with no MP left, got {moved}")
        print(f"OK  Five casts spent five MP and marked {origin} before moving")

    command("relaunch")
    command(f"load {slot}")
    if hero == "Conjurer":
        if any(pixels(spells(command, pixels), SPELL_ROW)):
            raise RuntimeError("Expected an empty spell row at zero MP")
        command("right 145 44")  # Attempt the old row, then dismiss the empty menu.
        command("key Escape")
    command("save 9")
    reloaded = player(9, hero)
    if reloaded != moved:
        changed = {key: (moved.get(key), reloaded.get(key))
                   for key in sorted(moved.keys() | reloaded.keys())
                   if moved.get(key) != reloaded.get(key)}
        raise RuntimeError(f"{hero} changed across relaunch (before, after): {changed}")
    print("OK  Reload preserved position, turn, name, combat stats and inventory")
    if hero == "Conjurer":
        print("OK  Empty spell menu at zero MP. Attempted selection and Escape preserved the marker and turn")
    subprocess.run([*test_command(), "starter-action", hero], check=True, timeout=30)
    if hero == "Alchemist":
        use_speed_potion(command, moved)
    elif hero == "Sage":
        identify_item(command, moved)
    elif hero == "Conjurer":
        restore_mana(command, reloaded, spell_row, pixels)


def oldman(driver, dev, pixels):
    import shutil
    shutil.copytree(dev / "fixtures/save/slot8", Path("dev_info/fixtures/save/slot8"))
    result = subprocess.run([*test_command(), "prepare-oldman"], check=True,
                            stdout=subprocess.PIPE, text=True, timeout=30)
    print(result.stdout, end="")
    offset = next(line for line in result.stdout.splitlines() if line.startswith("Oldman offset "))
    dx, dy = map(int, offset.split()[2:])
    if max(abs(dx), abs(dy)) != 1:
        raise RuntimeError(f"Oldman is out of dialogue range at offset {dx}, {dy}")
    shutil.copytree("save", driver.folder / "seed")

    def step(line):
        return driver.command(line, False)

    def visit(slot):
        step(f"load {slot}")
        step("key space")
        step(f"click {320 + dx * 32} {352 + dy * 32}")
        step("move 160 380")
        return step("shot")

    def swords(slot):
        return sum(item["count"] for item in read_player(slot)["items"] if item["sign"] == "DemonBane")

    before = visit(8)
    step("click 485 252")  # Russian quest topic
    step("shot")
    step("click 141 179")  # Report that the field is clear.
    step("shot")
    step("click 556 444")
    step("save 9")
    if swords(8) != 0 or swords(9) != 1:
        raise RuntimeError("Expected one new DemonBane from Oldman")
    step("relaunch")
    after = visit(9)
    # Same speaker, same first four options, no longer a fifth quest row.
    if (pixels(before, "300:22:35:32") != pixels(after, "300:22:35:32") or
            pixels(before, "140:80:450:162") != pixels(after, "140:80:450:162") or
            pixels(before, "140:18:450:244") == pixels(after, "140:18:450:244")):
        raise RuntimeError("Expected the completed Oldman quest to disappear after reload")
    step("click 556 444")
    step("save 7")
    if swords(7) != 1:
        raise RuntimeError("Unexpected reward count after reload")
    print("OK  Oldman dialogue awarded one DemonBane and hid the finished quest after reload")


def temple(driver, dev, pixels):
    import shutil
    shutil.copytree(dev / "fixtures/save/slot8", Path("dev_info/fixtures/save/slot8"))
    subprocess.run([*test_command(), "prepare-temple"], check=True, timeout=30)
    shutil.copytree("save", driver.folder / "seed")

    def step(line):
        return driver.command(line, False)

    for slot, y in ((9, 159), (7, 139)):  # Free Agnar, then replay and sacrifice him.
        if slot == 7:
            step("relaunch")
        step("load 8")
        step("key space")
        step("click 288 384")
        step("click 485 172")
        step("move 170 380")
        before = step("shot")
        step(f"click 98 {y}")
        step("click 485 172")  # A resolved choice must no longer reopen the old topic.
        step("move 170 380")
        after = step("shot")
        row = "140:18:450:164"
        if pixels(before, row) == pixels(after, row):
            raise RuntimeError("Agnar's conversation remained selectable")
        step("click 556 444")
        step(f"save {slot}")
    subprocess.run([*test_command(), "verify-temple"], check=True, timeout=30)
    print("OK  Releasing Agnar summoned Vidur. Sacrificing him instead dropped Gungnir.")


def shops(driver, dev):
    import shutil
    shutil.copytree(dev / "fixtures/save/slot8", Path("dev_info/fixtures/save/slot8"))
    subprocess.run([*test_command(), "prepare-shops"], check=True, timeout=45)
    shutil.copytree("save", driver.folder / "seed")

    def step(line):
        return driver.command(line, False)

    def checkpoint(slot):
        step("shot")
        step("click 552 442")
        step(f"save {slot}")

    def pay(slot, paid):
        step("relaunch")
        step(f"load {slot}")
        step("key i")
        step("shot")
        step("click 445 441")
        checkpoint(paid)

    step("load 8")
    step("key i")
    step("right 430 136")  # Open the red bag in the equipment pane.
    step("drag 130 256 120 150")  # Eye costs more than the initial purse.
    step("shot")
    step("right 430 196")  # Close the bag. Worn gear had joined the pack rows.
    checkpoint(6)
    step("key i")
    step("drag 439 76 142 333")  # Sell the fortress scroll.
    step("right 430 116")
    step("shot")
    step("drag 130 256 120 150")  # Buy directly into the bag.
    checkpoint(9)

    # Load in the same window with the bag still selected. This Viking has
    # no bag, so the shield must go into the equipment slot on credit.
    step("reload 5")
    step("key i")
    step("drag 130 316 120 150")
    checkpoint(0)

    pay(9, 7)
    step("key i")
    step("right 430 116")
    step("shot")
    step("drag 120 56 463 176")  # Unpack the paid Eye.
    checkpoint(1)

    step("relaunch")
    # Buy to the pack from the same pre-purchase checkpoint.
    step("load 5")
    step("key i")
    step("drag 130 316 463 176")  # Iron shield at the village smithy.
    checkpoint(4)
    pay(4, 3)
    step("key i")
    step("drag 432 56 120 150")  # Equip the purchased shield after the paid save.
    checkpoint(2)
    before, after = read_player(3), read_player(2)
    if (after["armor"] != before["armor"] + 4 or after["turn"] != before["turn"] + 1 or
            not any(i["sign"] == "IronShield" and i["equipped"] for i in after["items"])):
        raise RuntimeError("Expected one turn to equip the paid shield for four armor")
    subprocess.run([*test_command(), "verify-shops"], check=True, timeout=45)
    print("OK  Bazaar bag purchase and smithy equipment after F3, debt on reload, both purses and smithy exits")
