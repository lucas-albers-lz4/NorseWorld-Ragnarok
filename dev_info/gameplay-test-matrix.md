# Gameplay test matrix

The immediate goal is to catch broken mechanics before the UI changes. See [tests from the strategy guide](strategy-guide-tests.md) for quest steps, remedies and differences to investigate. Run from the repository root on Linux with Mono 6.8, the pinned libraries, a JDK and the [virtual display dependencies](test-harness.txt).

```sh
python3 dev_info/validate_gameplay.py --compact --fixtures QuestValidationTests WorldStateTests
python3 dev_info/validate_gameplay.py --compact --fixtures SacrificeRouteTests VidurRouteTests EitriRouteTests ShopTests BazaarTests QuestAcquisitionTests
python3 dev_info/validate_gameplay.py --compact --fixtures CombinedDeliveryTests RagnarokOutcomeTests PursuitTests
python3 dev_info/validate_gameplay.py --compact --fixtures TravelTests OldmanDemonBaneTests ArtifactRouteTests
./dev_info/fetch-java-dist.sh                 # once per checkout for the full suite
python3 dev_info/validate_gameplay.py --compact --all-heroes
```

Use `--fixtures` with exact class names to run only the specified engine tests without Java or SDL. Omit `--all-heroes` for faster feedback with Viking as the fresh start. Use `--headless-only` for the engine and Java checks or `--gui-only --all-heroes` for the nine SDL routes. Two private displays and one headless worker can run concurrently. Each has its own game, build outputs and saves. The printed directory holds per-route logs and temporary sessions. Preserve failed saves, screenshots, commands and logs before temporary storage expires.

## Starting characters

**2026-12-28 local run** on Mono 6.8.0.105. Each row used a newly generated world, the real 800×600 SDL menu, an F1 name and the indicated portrait. One successful world per class is a sample. Terrain, spawn positions and additional items vary.

| Class | Required starting kit and skills | Engine action and reload result |
| --- | --- | --- |
| Viking | Mace, leather armor | Kill a hostile rat in melee. Keep the mace equipped and retain earned XP. |
| Woodsman | Longbow, arrows, leather armor, longbow 50 and crossbow 30 | Kill a rat with the bow. Keep the remaining arrows equipped, spend exactly one and retain XP. |
| Sage | Sai, grey cloak, stylus, identification scroll, writing 1 | Consume the scroll. Keep the target identified and preserve its knowledge record. |
| Alchemist | Sai, leather armor, speed potion, alchemy 1 | Drink the potion. Preserve duration, magnitude and speed, then check the last tick and expiry. |
| Blacksmith | Silver sword, scale mail, ingot, ironworking 1 | Verify missing tool checks. Forge a steel knife of weight 2 from the ingot of weight 3. Keep the remaining steel of weight 1, equipment and total weight. |
| Conjurer | Sai, grey cloak, spellcasting 1, maximum MP 5 | Cast Set Recall. Keep four MP and the exact marker layer, field and tile after 100 waits and reload. |

All six must be alive with positive HP and the chosen class at turn zero in Midgard village (layer 401, field 2,2). Require food, a curing potion, a soul-trapping ring and 1,000 coins (2,000 for Blacksmith). Try other keypad directions if blocked. Require one tile and one turn for the successful step. Save, quit, relaunch, load and save again. Compare decoded player data including name, position, turn, stats, selected skills and inventory. The comparison covers selected player fields. World state needs separate checks.

The six [class checks](../project/NWR.Tests/Integration/Scenarios/StarterActions.cs) branch from the real turn-zero SDL save in a separate Mono process. Each performs an action in the engine, saves outside slots 0–9, opens a fresh engine and compares player state and the action result. The Viking and Woodsman receive a staged enemy on a trap-free tile and a seeded attack roll. The Blacksmith receives an anvil, tongs and fire wand after the missing tool checks. Other classes use their original kits.

The Conjurer also uses the SDL spell menu before moving. The marker must match the original tile after moving and reloading, with four MP left. The Alchemist uses the SDL inventory after reloading. Require a one-turn action, one fewer speed potion, one extra vial and a speed increase matching the saved positive effect. The Sage selects an identification scroll and a target through SDL. Check one turn, scroll consumption, saved knowledge and that unrelated unknown item types stay unknown. A kit with only known targets can demonstrate consumption alone. The Viking, Woodsman and Blacksmith still need class-specific menu coverage.

Replay recorded starts with `python3 dev_info/validate_gameplay.py --compact --replay-starts "$validation_dir"`. Pass additional validation or new-game directories to reuse a single build. An isolated replay passed 60/60 previously generated starts, ten per class. See [the harness guide](test-harness.txt) for retained checkpoints.

To repeat one row, run `python3 dev_info/play_session.py --new-game --hero Woodsman`. The executable expectations are in [new_game.py](new_game.py). The earlier generation hang occurred **before** class selection. A separate regression connects a three-tile corner room in an offset cave without breaching the enclosing wall.

### Generated forest journeys

Use `python3 dev_info/validate_gameplay.py --compact --forest-starts "$validation_dir"` on one or more saved starts. This is an opt-in gameplay probe. A death or exhausted action budget fails that attempt and leaves its evidence in place. The [driver](../project/NWR.Tests/Integration/FieldPlay.cs) knows the terrain, hidden traps, item identities and locations of all actors. It uses seed 69, waits for blocked paths and can ask villagers to yield. It wears a starting Regeneration ring when available. No gear, enemies, stat boosts or transfers are supplied.

The [route](../project/NWR.Tests/Integration/TravelTests.cs) saves at Oldman while the reward is locked, reloads, fights hostile living and undead creatures and plays the Russian reward script through Jint. A second reload checks the surviving pair, the single transferred sword, player snapshot and closed offer. The separate slot 8 SDL route still tests actual menu interaction. See [replay and checkpoint details](test-harness.txt).

On 2026-12-28 all 24 distinct turn-zero saves reached Oldman. **16 retained DemonBane through reload.** One Alchemist finished with two attacks and zero XP, so no personal kill was verified there. Of the eight failures, archers killed five heroes and bandits killed two. One Conjurer reached the 500-action limit pursuing WeirdFume (ToHit 30 against armor 20). The hero can die with positive HP still recorded. Check creature state and the last messages.

| Generated sample | Reached Oldman | Retained sword |
| --- | ---: | ---: |
| Viking, Woodsman, Alchemist and Blacksmith | 3 each | 3 each |
| Sage | 3 | 2 |
| Conjurer | 9 | 2 |

The sample includes six additional Conjurers to investigate the stalled fight and deaths. These results do not estimate class balance. Repeating the first six starts, one per class, reproduced all six route logs and all 36 player, terrain and journal files byte for byte.

## Other routes

A full local run on 2026-12-28 passed all ten jobs with **135 Tier B tests, 19 Tier C scenarios and nine SDL routes**. No startup failure recurred in this run after closing the database XML stream. Keep monitoring [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92). The optional forest attempts and the NPC transformation failure below are outside this gate.

| Route | Evidence from the local run | Scope |
| --- | --- | --- |
| Midgard SDL | Pass. Save, quit, load, request Trade from the guardsman, remove and restore mace | Fixture slot 8. Checks displayed stats and a response, no purchase |
| Basic audio | Pass. Inventory opens with silent output at volume 0 and a signal at 255. Settings survive restart | SDL disk output, music muted. No listening, sound identification or spell coverage |
| Village combat | Pass. Walk west, take damage, kill a rat in melee, earn XP, reload wounded and survive another turn | Seeded ambush in the fixture, debug invulnerability and fury off |
| Oldman and DemonBane | Pass. Walk three field boundaries, fight, meet Oldman with the reward locked, reload, clear the forest and return. Russian SDL dialogue awards one sword. Reload hides the finished topic and preserves one sword | [Seed 69](../project/NWR.Tests/Integration/TravelTests.cs), fixed village save. [Combat driver](../project/NWR.Tests/Integration/FieldPlay.cs) sees the entire field. Turn 74 at first meeting, 243 at return. No teleports, forced kills or extra gear. Short Jint control still stages the encounter |
| Field crossing | Pass. Walk 17 turns in the village, save and reload, step south into the forest, save and reload, return north on turn 19 | [Seeded slot 8](../project/NWR.Tests/Integration/TravelTests.cs). No teleport. Check both fields, tile occupancy, position and survival |
| Quest acquisition | Pass. Capture Thokk, solve the five-pit puzzle, recover Mimming from Gymir and retrieve Gjall from Aspenth, obtain Gungnir by either route and exchange an enchanted anvil for the Dwarven Arm | Separate [controlled encounters](strategy-guide-tests.md) with real rewards for all six. Some travel, materials, equipment, protection and stats supplied |
| Oldman to Gjall | The slot 8 Viking cleared the forest on turn 296 with 184 XP. The mace failed against Aspenth. The Viking killed him with the earned DemonBane on turn 305. After pickup, reload and resurfacing, delivery to Heimdall started Ragnarök. The equipped sword and completion survived reload | [Well route](../project/NWR.Tests/Quests/ArtifactRouteTests.cs) stages travel to the well and Heimdall, swimming, strength 55, temporary protection and heat resistance. The hero receives a Runesword in the separate test of sounding Gjall personally |
| Anvil and Armory | Pass. Walk to the village anvil, buy it, settle the debt to the merchant, pick up a cave scroll, descend the stairs and walk to Eitri. On seed 58 the hero reached him on turn 104. Partial payment and repeat payment have their own test | Stage travel to the scroll and Nidavellir stairs. Bring Tyr to the hero. Supply control items for rejected trades |
| Wishing and the five pits | Pass. Wish for invisibility, five Eyes, Quickening and a red bag. Descend the stairs, walk between pits, fight blockers and reload after two Eyes. Fill the last pit on turn 153, pick up Mjollnir and deliver it. Separate checks cover forbidden wishes and empty wands | Stage travel to existing wands, the surface stairs and Thor. The driver sees the entire field and answers the English wish prompt in code |
| Bazaar | Pass. A 1,000-coin hero cannot afford a 1,200-coin Eye. Sell a scroll for 3,750, buy three Eyes and pay 3,600. Reload with all three, 1,150 coins, no debt and the corresponding change in the merchant’s purse | [Existing stock](../project/NWR.Tests/Integration/BazaarTests.cs). Travel to Gods Fortress and the Bazaar staged. No extra money or items |
| Bazaar to Thor | Pass on seed 1. Climb the Asgard stairs, walk across the bridges, collect an enchantment scroll and a wishing wand, buy three Eyes and wish for two plus invisibility. Fill the pits on turn 187. Walk to Thor and deliver Mjollnir on turn 201. Reload with 1,150 coins and one charge | Stage travel to the Asgard stairs twice, to the shop and to the surface stairs. Identify floor stock and answer wishes in code. The [route](../project/NWR.Tests/Quests/QuestAcquisitionTests.cs) uses bridge waypoints to avoid lethal space ([#96](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/96)) |
| Temple SDL | Pass. Release Agnar or sacrifice him. Reload and check for Vidur carrying Gungnir or the spear on the ground. Clicking a resolved dialogue row must be safe | English conversation. Two prior sacrifices and travel supplied in a shared checkpoint |
| Combined deliveries and battle | Pass. Six deliveries in one world. Reload after Gjall, then wait for victory and all five attackers to fall. Separate tests verify the last casualty, defeat and reporting the result only once | [Seed 59](../project/NWR.Tests/Quests/CombinedDeliveryTests.cs). Items, travel and protection supplied. Combat and deaths occur in the simulation |
| Equipment | Pass. Two-handed weapon versus shield, full fingers, cursed removal and restored slots. Compare Ashes on Bifrost and Insulation in Niflheim before and after reload, then remove each ring | [Engine tests](../project/NWR.Tests/Combat/EquipmentSlotTests.cs) stage the hazards and verify the fatal message |
| World state | Pass. Sound Gjall personally or through Heimdall. Reload the started battle, check bridge flags, reject a missing event byte and clear previous creature states | [Terrain tests](../project/NWR.Tests/Serialization/WorldStateTests.cs) include old saves. Only worlds with active events use terrain 1.22 |
| Remedies | Six tests pass. Normal and blessed curing, lethal final ticks, petrification and phase trap escape | Conditions and items supplied. Engine controls only |
| Recall and mana | Pass. Cross-layer replacement, no marker, low MP, Jotenheim, lethal Bazaar, Raise versus Restore Magic, six-MP Illusory Self and 100 waits at zero MP | [Ten engine tests](../project/NWR.Tests/Effects/RecallTests.cs) supply skill and items. Fresh Conjurer SDL also covers Set Recall. Zero-MP menu still open |
| Forced turns | Pass. Reload a hero affected by both paralysis and sleep. Paralysis ends first and sleep ends on the next tick | Tests automatic turns through recovery and return of control |
| Main quest deliveries | All six pass independently. A living hero loses the item, the recipient owns it, and completion survives a fresh engine load. Thor waits for an equipped hammer to be uncursed | Bring each deity nearby and supply the item. Hela uses a ring marked with Thokk and temporary protection during delivery |
| Java v0.11 | Seven matching creature turn-eligibility results, three speed traces and three direct HP/MP recovery traces. The 25 report entries also include language files, save headers and C# checks | Two known text differences. No Java world turns or quest comparison |
| Random sequences | 1,000 short sequences at master seed 15 and a separate 500 longer sequences at seed 69 | See [replay instructions](fixtures/fuzz/README.txt) for limits and controls |

The six [delivery tests](../project/NWR.Tests/Quests/QuestValidationTests.cs) cover Gjall → Heimdall, Mjollnir → Thor, DwarvenArm → Tyr, Mimming → Freyr, Gungnir → Odin and the soul-trapping ring containing Thokk → Hela. Each starts from the same saved village. The combined test visits all six original recipients in order from Hela through Thor, Tyr, Freyr and Odin to Heimdall. It checks inventory ownership and the journal after each transfer and after reload. Victory took 25 additional turns in the integration run. The test allows 100. A complete unassisted victory from a new game remains unverified.

[Ranged combat](../project/NWR.Tests/Creatures/PursuitTests.cs) checks that Thor respects a ranged-only turn, approaches Jormungand and uses melee when a hammer throw has zero chance. A vulnerable rat still takes a ranged hit. The C# clamp on negative hit scores differs from the Java absolute value. This test exercises C# attack selection.

## Open failures outside the passing suite

A forced transformation of Thokk into a werewolf followed by a save and fresh load loses her original form. She remains a werewolf when the effect expires. This can make the authentic soul capture route impossible in that world. See [#89](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/89) and the [reproduction](follow-ups.txt). Keep this case separate from the passing test where Thokk starts in her normal form.

The Quickening amulet stayed equipped through 10,000 player turns with satiety maintained. No conversion timing was found. On older saves the first load rerolls speed. Saving with the amulet worn now records that roll in player format 1.22. Repeated reloads preserve the bonus independently of a speed potion. See [#94](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/94) and [#95](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/95).

All 149 random starting wands across 22 Sage and 22 Conjurer turn-zero saves had zero charges. In three actual Sage starts the wishing wand disappeared after a single use with no wish prompt. [#97](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/97) tracks whether the inventory should preserve rolled charges. The engine checks an empty wand when available after the class action reload. It does not require starting wands to be empty.

## Item and spell coverage plan

**Goal** – account for every item and spell described in the guide, including items mentioned outside the item chapter. The [guide notes](strategy-guide-tests.md) give the page numbering. For each entry, record its printed page, name, C# item sign or effect ID, triggering action, expected state change, counterexample, test name and status. Record aliases, entries missing from the remake and disputed behavior separately. Keep a reverse list for C# entries with no guide description.

The checked-in [item catalog](fixtures/catalogs/items.json) has 238 entries including 13 metadata entries. The [effect catalog](fixtures/catalogs/effects.json) has 222 entries. These counts describe the fork. They are not counts of guide entries or verified behaviors. The guide has no separate spell index. Cross-check its references against the spell menu and effect table. An item spawning or an effect running without an exception counts only as smoke coverage.

| Order | Guide pages | Cases to build |
| --- | --- | --- |
| 1 | 27–34, 46–48 | Repeat the recall and potion tests through the Conjurer menu. Check waiting, confusion, curse states and cancellation against the engine baseline. |
| 2 | 24–34, 62–64 | Expand food, corpse, potion and scroll remedies. Check consumption, blessing, curses, expiry, unrelated conditions and death. |
| 3 | 18–24, 39–45 | Cover each weapon, missile, armor piece, amulet and ring. Check equip, remove, re-equip, stacking, cursed removal and save/load. Pair melee and ranged tests with the Viking and Woodsman starts. |
| 4 | 2–3, 34–39 | Exercise each wand and targeted spell against susceptible, resistant, reflective and absorbing targets. Check resources, targeting, cancellation and collateral effects. |
| 5 | 42–45, 50–61 | Cover tools, containers, instruments, quest items and artifacts in context. Test ownership, retrieval, use restrictions, rewards and reuse. |
| 6 | 2–17, 46–64 | Sweep creature descriptions, tactics, locations, quests and remedies for remaining named items, spell interactions and alternate routes. Reconcile unmatched entries before reporting a percentage. |

### Spell candidates from the C# menu

[SkillsWindow](../project/GUI/SkillsWindow.cs) filters on skill and current MP. [UseSpell](../project/Creatures/NWCreature.cs) handles MP spending. Test those boundaries separately at one below and exactly at each threshold. The following six entries have both costs below 255 in the catalog. Include guide-only spells discovered during review.

| Effect | Skill | MP | First outcome to check |
| --- | ---: | ---: | --- |
| Set Recall | 1 | 1 | Passed cross-layer replacement, the Bazaar and a fresh Conjurer’s SDL menu. Check insufficient MP in the menu. |
| Illusory Self | 3 | 6 | Passed the five versus six MP threshold. One escort and no duplicated gear. Check duration and expiry. |
| Infravision | 4 | 12 | Check actual visibility in darkness. Handler currently stubbed. |
| Reflect | 5 | 11 | Test an incoming ray and its recipient. The handler currently emits messages. |
| Entomb | 7 | 13 | Verify chosen direction and changed terrain. Handler currently stubbed. |
| Draw Life | 9 | 11 | Compare bare hands against gloves and a weapon. Check both HP totals. The handler currently emits messages. |

The four unfinished handlers and passive mana recovery are tracked in [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91). Check [EffectsFactory](../project/Effects/EffectsFactory.cs) and compare supported cases against Java before deciding disputed rules. Keep sound checks limited to whether an action triggers output.

## Next milestones

1. Visit village shops on generated starts. Buy and equip stock before the forest and check both purses, debt and survival. Replay the WeirdFume and archer encounters with the new equipment.
2. Reduce staged travel to the well, Bazaar, Eitri and the pits. Check what the Viking needs to hit Aspenth with the earned sword before supplying strength.
3. Test the Conjurer menu at zero MP and after replenishment. Compare random starting wands with charged shop or floor stock under [#97](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/97).
4. Join progressively longer acquisition and delivery routes in one world. Preserve resource costs, combat, travel, survival and the actual battle result.
5. The [human Midgard checklist](playability-acceptance.txt) remains deferred. Audio quality, content and soundtrack review are also deferred.
