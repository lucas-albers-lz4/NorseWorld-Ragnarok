# Gameplay test matrix

The immediate goal is to catch broken mechanics before the UI changes. See [tests from the strategy guide](strategy-guide-tests.md) for quest steps, remedies and differences to investigate. Run from the repository root on Linux with Mono 6.8, the pinned libraries, a JDK and the [virtual display dependencies](test-harness.txt).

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
| Conjurer | Sai, grey cloak, spellcasting 1, maximum MP 5 | Pass | Test the spell menu and MP recovery after Set Recall |

All six must be alive with positive HP and the chosen class at turn zero in Midgard village (layer 401, field 2,2). Require food, a curing potion, a soul-trapping ring and 1,000 coins (2,000 for Blacksmith). Try other keypad directions if blocked. Require one tile and one turn for the successful step. Save, quit, relaunch, load and save again. Compare decoded player data including name, position, turn, stats, selected skills and inventory. The comparison covers selected player fields. World state needs separate checks.

To repeat one row, run `python3 dev_info/play_session.py --new-game --hero Woodsman`. The executable expectations are in [new_game.py](new_game.py). The earlier generation hang occurred **before** class selection. A separate regression connects a three-tile corner room in an offset cave without breaching the enclosing wall.

## Other routes

All nine jobs passed locally on 2026-12-28. The final combined run covered 85 Tier B tests, 19 Tier C scenarios and eight SDL routes. After adding two last-turn remedy cases and the recall test, a separate Tier B run passed all 88 tests. The known NPC save failure below is outside these totals.

| Route | Evidence from the local run | Scope |
| --- | --- | --- |
| Midgard SDL | Pass. Save, quit, load, remove and restore mace, request Trade from the guardsman | Fixture slot 8. Checks displayed stats and a response, no purchase |
| Basic audio | Pass. Inventory opens with silent output at volume 0 and a signal at 255. Settings survive restart | SDL disk output, music muted. No listening, sound identification or spell coverage |
| Village combat | Pass. Walk west, take damage, kill a rat in melee, earn XP, reload wounded and survive another turn | Seeded ambush in the fixture, debug invulnerability and fury off |
| Oldman and DemonBane | Pass. Jint runs the dialogue scripts. The Russian SDL conversation awards one sword. Reload hides the finished topic and preserves one sword | Existing Oldman moved near the player, hostile creatures cleared in setup |
| Quest acquisition | Pass. Capture Thokk and free Balder. Solve the five-pit puzzle and deliver Mjollnir to Thor | Separate [controlled encounters](strategy-guide-tests.md) using real rewards, with travel bypassed |
| Remedies | Six tests pass. Normal and blessed curing, lethal final ticks, petrification and phase trap escape | Conditions and items supplied. Engine controls only |
| Set Recall | Pass. Spend the last MP, reject a second cast, reload and read a scroll to return to the marker | [Fixture test](../project/NWR.Tests/Effects/RecallTests.cs) plus a separate engine check on one fresh SDL Conjurer save |
| Forced turns | Pass. Reload a hero affected by both paralysis and sleep. Paralysis ends first and sleep ends on the next tick | Tests automatic turns through recovery and return of control |
| Main quest deliveries | All six pass independently. A living hero loses the item, the right recipient holds it, and completion survives a fresh engine load | Bring each deity nearby and supply the item. Hela uses a ring marked with Thokk and temporary protection during delivery |
| Java v0.11 | Seven matching creature turn-eligibility results. The 19 report entries also include language files, save headers and C# checks | Two known text differences. No Java world turns or quest comparison |
| Random sequences | 1,000 short sequences at master seed 15 and a separate 500 longer sequences at seed 69 | See [replay instructions](fixtures/fuzz/README.txt) for limits and controls |

The six [delivery tests](../project/NWR.Tests/Quests/QuestValidationTests.cs) cover Gjall → Heimdall, Mjollnir → Thor, DwarvenArm → Tyr, Mimming → Freyr, Gungnir → Odin and the soul-trapping ring containing Thokk → Hela. Each starts from the same saved village. No run has established victory or all six deliveries in one world.

## Open failure outside the passing suite

A forced transformation of Thokk into a werewolf followed by a save and fresh load loses her original form. She remains a werewolf when the effect expires. This can make the authentic soul capture route impossible in that world. See [reproduction and expected result](follow-ups.txt). Keep this case separate from the passing test where Thokk starts in her normal form.

## Item and spell coverage plan

**Goal** – account for every item and spell described in the guide, including items mentioned outside the item chapter. The [guide notes](strategy-guide-tests.md) give the page numbering. For each entry, record its printed page, name, C# item sign or effect ID, triggering action, expected state change, counterexample, test name and status. Record aliases, entries missing from the remake and disputed behavior separately. Keep a reverse list for C# entries with no guide description.

The checked-in [item catalog](fixtures/catalogs/items.json) has 238 entries including 13 metadata entries. The [effect catalog](fixtures/catalogs/effects.json) has 222 entries. These counts describe the fork. They are not counts of guide entries or verified behaviors. The guide has no separate spell index. Cross-check its references against the spell menu and effect table. An item spawning or an effect running without an exception counts only as smoke coverage.

| Order | Guide pages | Cases to build |
| --- | --- | --- |
| 1 | 27–34, 46–48 | Set Recall with a Conjurer, travel, reload, use a recall scroll. Compare no marker, replacement marker, low MP, village fallback and the Bazaar hazard. Test restoring current MP separately from raising maximum MP. |
| 2 | 24–34, 62–64 | Expand food, corpse, potion and scroll remedies. Check consumption, blessing, curses, expiry, unrelated conditions and death. |
| 3 | 18–24, 39–45 | Cover each weapon, missile, armor piece, amulet and ring. Check equip, remove, re-equip, stacking, cursed removal and save/load. Pair melee and ranged tests with the Viking and Woodsman starts. |
| 4 | 2–3, 34–39 | Exercise each wand and targeted spell against susceptible, resistant, reflective and absorbing targets. Check resources, targeting, cancellation and collateral effects. |
| 5 | 42–45, 50–61 | Cover tools, containers, instruments, quest items and artifacts in context. Test ownership, retrieval, use restrictions, rewards and reuse. |
| 6 | 2–17, 46–64 | Sweep creature descriptions, tactics, locations, quests and remedies for remaining named items, spell interactions and alternate routes. Reconcile unmatched entries before reporting a percentage. |

### Spell candidates from the C# menu

[SkillsWindow](../project/GUI/SkillsWindow.cs) filters on skill and current MP. [UseSpell](../project/Creatures/NWCreature.cs) handles MP spending. Test those boundaries separately at one below and exactly at each threshold. The following six entries have both costs below 255 in the catalog. Include guide-only spells discovered during review.

| Effect | Skill | MP | First outcome to check |
| --- | ---: | ---: | --- |
| Set Recall | 1 | 1 | Passed the MP and saved-marker checks. Test cross-field returns and the Bazaar next. |
| Illusory Self | 3 | 6 | Inspect the illusion and escort target. Check for duplicated equipment. |
| Infravision | 4 | 12 | Check actual visibility in darkness. Handler currently stubbed. |
| Reflect | 5 | 11 | Test an incoming ray and its recipient. The handler currently emits messages. |
| Entomb | 7 | 13 | Verify chosen direction and changed terrain. Handler currently stubbed. |
| Draw Life | 9 | 11 | Compare bare hands against gloves and a weapon. Check both HP totals. The handler currently emits messages. |

Except for the listed Set Recall checks, these spell cases are planned. Check [EffectsFactory](../project/Effects/EffectsFactory.cs) and compare supported cases against Java before deciding disputed rules. Keep sound checks limited to whether an action triggers output.

## Next milestones

1. Leave the village from a fresh start. Save before crossing the field boundary, reload after crossing and check the return trip.
2. Find Oldman in the forest, verify the reward stays unavailable with hostiles present, clear the field through combat and collect DemonBane once. Keep checkpoints before combat and after reward.
3. Obtain and deliver one main quest artifact without moving the recipient or granting items or protection. Check ownership, survival, completion and persistence at each step.
4. Repeat the route with different classes using the actions above. Carry a single world through all six deliveries and test the victory condition. Keep the shorter tests to isolate regressions.
5. The [human Midgard checklist](playability-acceptance.txt) remains deferred. Audio quality, content and soundtrack review are also deferred.
