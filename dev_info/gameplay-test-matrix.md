# Gameplay test matrix

The immediate goal is to catch broken mechanics before the UI changes. Run from the repository root on Linux with Mono 6.8, the pinned libraries, a JDK and the [virtual display dependencies](test-harness.txt).

```sh
./dev_info/fetch-java-dist.sh                 # once per checkout
python3 dev_info/validate_gameplay.py --all-heroes
```

Omit `--all-heroes` for faster feedback with Viking as the fresh start. Use `--headless-only` for the engine and Java checks or `--gui-only --all-heroes` for the eight SDL routes. Two private displays and one headless worker can run concurrently. Each has its own game, build outputs and saves. The printed directory holds per-route logs and temporary sessions. Preserve failed saves, screenshots, commands and logs before temporary storage expires.

## Starting characters

**2026-12-28 local run** on Mono 6.8.0.105. Each row used a newly generated world, the real 800×600 SDL menu, an F1 name and the indicated portrait. One successful world per class is a sample. Terrain, spawn positions and additional items vary.

| Class | Initial state checked in addition to shared checks | Start, move, reload | Next action to automate |
| --- | --- | --- | --- |
| Viking | Mace, leather armor | Pass | Win a melee fight from this start and keep XP after reload |
| Woodsman | Longbow, arrows, leather armor, longbow 50 and crossbow 30 | Pass | Shoot a target and account for ammunition |
| Sage | Sai, grey cloak, stylus, identification scroll, writing 1 | Pass | Identify an item and check knowledge after reload |
| Alchemist | Sai, leather armor, speed potion, alchemy 1 | Pass | Drink the potion and track its duration and expiry |
| Blacksmith | Silver sword, scale mail, ingot, ironworking 1 | Pass | Exercise smithing and account for materials and equipment changes |
| Conjurer | Sai, grey cloak, spellcasting 1, maximum MP 5 | Pass | Cast a spell and check target state, MP cost and recovery |

All six must be alive with positive HP and the chosen class at turn zero in Midgard village (layer 401, field 2,2). Require food, a curing potion, a soul-trapping ring and 1,000 coins (2,000 for Blacksmith). Try other keypad directions if blocked. Require one tile and one turn for the successful step. Save, quit, relaunch, load and save again. Compare decoded player data including name, position, turn, stats, selected skills and inventory. The comparison covers selected player fields. World state needs separate checks.

To repeat one row, run `python3 dev_info/play_session.py --new-game --hero Woodsman`. The executable expectations are in [new_game.py](new_game.py). The earlier generation hang occurred **before** class selection. A separate regression connects a three-tile corner room in an offset cave without breaching the enclosing wall.

## Other routes

All nine jobs passed locally on 2026-12-28. The headless job ran 78 Tier B tests and 19 Tier C scenarios. The eight SDL jobs comprised six new games, Midgard and Oldman.

| Route | Evidence from the local run | Scope |
| --- | --- | --- |
| Midgard SDL | Pass. Save, quit, load, remove and restore mace, request Trade from the guardsman | Fixture slot 8. Checks displayed stats and a response, no purchase |
| Basic audio | Pass. Inventory opens with silent output at volume 0 and a signal at 255. Settings survive restart | SDL disk output, music muted. No listening, sound identification or spell coverage |
| Village combat | Pass. Walk west, take damage, kill a rat in melee, earn XP, reload wounded and survive another turn | Seeded ambush in the fixture, debug invulnerability and fury off |
| Oldman and DemonBane | Pass. Jint runs the dialogue scripts. The Russian SDL conversation awards one sword. Reload hides the finished topic and preserves one sword | Existing Oldman moved near the player, hostile creatures cleared in setup |
| Main quest deliveries | All six pass independently. A living hero loses the item, the right recipient holds it, and completion survives a fresh engine load | Bring each deity nearby and supply the item. Hela uses a ring marked with Thokk and temporary protection during delivery |
| Java v0.11 | Seven matching creature turn-eligibility results. The 19 report entries also include language files, save headers and C# checks | Two known text differences. No Java world turns or quest comparison |
| Random sequences | 1,000 short sequences at master seed 15 and a separate 500 longer sequences at seed 69 | See [replay instructions](fixtures/fuzz/README.txt) for limits and controls |

The six [delivery tests](../project/NWR.Tests/Quests/QuestValidationTests.cs) cover Gjall → Heimdall, Mjollnir → Thor, DwarvenArm → Tyr, Mimming → Freyr, Gungnir → Odin and the soul-trapping ring containing Thokk → Hela. Each starts from the same saved village. No run has established victory or all six deliveries in one world.

## Next milestones

1. Leave the village from a fresh start. Save before crossing the field boundary, reload after crossing and check the return trip.
2. Find Oldman in the forest, verify the reward stays unavailable with hostiles present, clear the field through combat and collect DemonBane once. Keep checkpoints before combat and after reward.
3. Obtain and deliver one main quest artifact without moving the recipient or granting items or protection. Check ownership, survival, completion and persistence at each step.
4. Repeat the route with different classes using the actions above. Carry a single world through all six deliveries and test the victory condition. Keep the shorter tests to isolate regressions.
5. The [human Midgard checklist](playability-acceptance.txt) remains deferred. Audio quality, content and soundtrack review are also deferred.
