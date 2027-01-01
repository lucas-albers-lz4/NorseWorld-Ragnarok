# Gameplay test matrix

The immediate goal is to catch broken mechanics before the UI changes. See [gameplay rules](gameplay-rules.md) for decisions that affect play. Use the [guide coverage register](guide-coverage.md) for chapter review, the [guide case register](guide-cases.md) for executable checks by topic and the [encounter notes](strategy-guide-tests.md) for route details. [Profession training](class-progression.md) covers the difference between starting a new class and changing one during play. Run from the repository root on Linux with the .NET 11 SDK, the pinned libraries, a JDK and the [virtual display dependencies](test-harness.txt).

```sh
python3 dev_info/validate_gameplay.py --compact --fixtures QuestValidationTests WorldStateTests
python3 dev_info/validate_gameplay.py --compact --fixtures SacrificeRouteTests VidurRouteTests EitriRouteTests ShopTests BazaarTests RechargingTests QuestAcquisitionTests
python3 dev_info/validate_gameplay.py --compact --fixtures CombinedDeliveryTests BattleTimingTests RagnarokOutcomeTests PursuitTests
python3 dev_info/validate_gameplay.py --compact --fixtures TravelTests OldmanDemonBaneTests ArtifactRouteTests
./dev_info/fetch-java-dist.sh                 # once per checkout for the full suite
python3 dev_info/validate_gameplay.py --compact --all-heroes
```

Use `--fixtures` with exact class names to run only the specified engine tests without Java or SDL. Omit `--all-heroes` for faster feedback with Viking as the fresh start. Use `--headless-only` for the engine and Java checks or `--gui-only --all-heroes` for the ten SDL routes. Two private displays and one headless worker can run concurrently. Each has its own game, build outputs and saves. The printed directory holds per-route logs and temporary sessions. Preserve failed saves, screenshots, commands and logs before temporary storage expires.

The [Phase 1 desktop reference](phase1-reference.md) pins the tested build and records the default travel controls, flood and reload checks, assisted victory and remaining risks.

## Starting characters

**2026-12-28 local run** on Mono 6.8.0.105. Each row used a newly generated world, the real 800×600 SDL menu, an F1 name and the indicated portrait. One successful world per class is a sample. Terrain, spawn positions and additional items vary.

| Class | Required starting kit and skills | Engine action and reload result |
| --- | --- | --- |
| Viking | Mace, leather armor | Kill a hostile rat in melee. Keep the mace equipped and retain earned XP. |
| Woodsman | Longbow, arrows, leather armor, longbow 50 and crossbow 30 | Kill a rat with the bow. Keep the remaining arrows equipped, spend exactly one and retain XP. |
| Sage | Sai, grey cloak, stylus, identification scroll, 3–5 charged wands, writing 1 | Consume the scroll. Keep the target identified and preserve its knowledge record. |
| Alchemist | Sai, leather armor, speed potion, alchemy 1 | Drink the potion. Preserve duration, magnitude and speed, then check the last tick and expiry. |
| Blacksmith | Silver sword, scale mail, ingot, ironworking 1 | Verify missing tool checks. Forge a steel knife of weight 2 from the ingot of weight 3. Keep the remaining steel of weight 1, equipment and total weight. |
| Conjurer | Sai, grey cloak, 2–3 charged wands, spellcasting 1, maximum MP 5 | Cast Set Recall. Keep four MP and the exact marker layer, field and tile after 100 waits with NPCs frozen and reload. |

All six must be alive with positive HP and the chosen class at turn zero in Midgard village (layer 401, field 2,2). Require food, a curing potion, a soul-trapping ring and 1,000 coins (2,000 for Blacksmith). Use the starting map to skip trap destinations for the ordinary movement check. Try other keypad directions if blocked. Require one tile and one turn for the successful step. Save, quit, relaunch, load and save again. Compare decoded player data including name, position, turn, stats, selected skills and inventory. The comparison covers selected player fields. World state needs separate checks.

The six [class checks](../project/NWR.Tests/Integration/Scenarios/StarterActions.cs) branch from the real turn-zero SDL save in a separate Mono process. Each performs an action in the engine, saves outside slots 0–9, opens a fresh engine and compares player state and the action result. The Viking and Woodsman receive a staged enemy on a trap-free tile and a seeded attack roll. The Blacksmith receives an anvil, tongs and fire wand after the missing tool checks. Other classes use their original kits.

In the SDL route the Conjurer casts Set Recall five times before moving. Reload at zero MP, try the now-empty row and cancel. The marker must still match the original tile and the turn must stay unchanged. A separate copy receives one Restore Magic potion. Drinking it through SDL leaves a vial and restores all five MP. The spell reappears and a cast marks the new tile for one MP. The Alchemist uses the SDL inventory after reloading. Require a one-turn action, one fewer speed potion, one extra vial and a speed increase matching the saved positive effect. The Sage selects an identification scroll and a target through SDL. Check one turn, scroll consumption, saved knowledge and that unrelated unknown item types stay unknown. A kit with only known targets can demonstrate consumption alone. Fresh Viking, Woodsman and Blacksmith starts still need class-specific menu coverage. The smithy shield route uses the slot 8 Viking.

The five casts leave a new Conjurer exposed. On one start a bear was beside the hero. After four casts the hero had 6 HP. The title screen appeared before the first movement save, and the driver timed out. Two diagnostic replays of the same save showed 20 and 8 HP after five casts. The original end of play was not captured. Preserve failed starts when investigating this route.

Replay recorded starts with `python3 dev_info/validate_gameplay.py --compact --replay-starts "$validation_dir"`. Pass additional validation or new-game directories to reuse a single build. An isolated replay passed 60/60 previously generated starts, ten per class. See [the harness guide](test-harness.txt) for retained checkpoints.

To repeat one row, run `python3 dev_info/play_session.py --new-game --hero Woodsman`. The executable expectations are in [new_game.py](new_game.py). The earlier generation hang occurred **before** class selection. A separate regression connects a three-tile corner room in an offset cave without breaching the enclosing wall.

### Generated forest journeys

Use `python3 dev_info/validate_gameplay.py --compact --forest-starts "$validation_dir"` on one or more saved starts. This is an opt-in gameplay probe. A death or exhausted action budget fails that attempt and leaves its evidence in place. The [driver](../project/NWR.Tests/Integration/FieldPlay.cs) knows the terrain, hidden traps, item identities and locations of all actors. It uses seed 69, waits for blocked paths and can ask villagers to yield. It wears a starting Regeneration ring when available. No gear, enemies, stat boosts or transfers are supplied.

The [route](../project/NWR.Tests/Integration/TravelTests.cs) saves at Oldman while the reward is locked, reloads, fights hostile living and undead creatures and plays the Russian reward script through Jint. A second reload checks the surviving pair, the single transferred sword, player snapshot and closed offer. The separate slot 8 SDL route still tests actual menu interaction. See [replay and checkpoint details](test-harness.txt).

On 2026-12-28 the same 24 starts ran both directly and with `--shop-forest-starts`. All 24 paid for real village stock, equipped armor and passed the shop reload. Three used a starting enchantment scroll on the purchase. The driver identifies stock, calls Buy and PayDebt directly and answers targeting prompts in code.

| Generated sample | Starts | Sword directly | Sword after shopping |
| --- | ---: | ---: | ---: |
| Viking | 3 | 3 | 3 |
| Woodsman | 3 | 3 | 2 |
| Alchemist | 3 | 3 | 3 |
| Blacksmith | 3 | 3 | 2 |
| Sage | 3 | 3 | 2 |
| Conjurer | 9 | 3 | 4 |
| **Total** | **24** | **18** | **16** |

All 24 met Oldman directly. Four died to bandits, one to an archer and one to a dreg. After shopping, 23 met Oldman. Start 019 exhausted its arrow search first. Four died to archers (004, 005, 011, 022) and one to a bandit (003). Oldman died on 020 and a bandit pursuit hit the limit on 024. Fourteen earned the sword both ways, two only after shopping and four only directly. Alchemist 012 retained zero XP both ways, so a personal kill remains unverified. Shopping changes the timing of encounters. The sample includes six extra Conjurers and cannot isolate the effect of armor.

Conjurer 007 paid 300 for a shield, 230 for 24 arrows and 180 for a longbow. Shot 18 killed WeirdFume on turn 469, leaving six arrows. The hero returned on turn 519 with 5 HP and 24 XP. Check creature state at impact even when the dead target still shows positive HP. This start had stalled on the earlier revision (16/24 direct successes) and now also succeeds directly.

### Six additional starts and an earned visit to Valhalla

A separate paired sample on 2026-12-28 used one new SDL start per class. All six met Oldman both ways. The Conjurer, Blacksmith, Viking and Sage earned the sword directly. The Blacksmith, Viking and Sage also earned it after shopping. Every purchase route passed the armor reload. The Alchemist died to a kobold directly and ran out of arrows against WeirdFume after buying 16. The Woodsman died to an archer directly and a womera after shopping. The Conjurer died to an archer after shopping. These are optional route outcomes outside the integration gate.

A private continuation from the Sage's direct reward save started on turn 329 with seed 58. Equip DemonBane and pursue the kobold in forest (3,2) starting at (1,16). Pick up its Traveling scroll on turn 369. Defeat the brown bat from (12,17), eat it on turn 383 and read Traveling. Immediate use reached Vanaheim. After 28 waits the Sage reached Valhalla instead, drank the starting cure and climbed to Gods Fortress on turn 441 with 21 HP. Reload confirmed both visited lands and six wishing wands with 21 total charges on the floor. This initial probe used known locations, a restarted random stream after Oldman and selected timing. It supplied no items or transfers.

### Targeted forest replays

Four selected turn-zero starts passed the revised shopping route. These are replays of prior samples, so the tables above retain their original results.

* The Alchemist bought a cloak, a longbow and 16 arrows. After running out, the hero drank the starting Strength potion and recovered 22 arrow units in 16 pickups, including repeat shots. After 37 shots one arrow remained. Both WeirdFumes left the field alive. Oldman awarded DemonBane on turn 711 with 20 HP and 43 XP.
* Conjurer 019 bought ScaleMail for 660 and a shield for 300, equipped Agility and used Recharging on an empty starting fire wand. Nine charges on turn 77 became eight after firing on turn 596. WeirdFume was Dead at impact even though HP still read eight. The hero earned the sword on turn 609 with 18 HP and 77 XP. This establishes a use for an empty starting wand while [#97](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/97) remains open.
* Conjurers 007 and 017 kept their previous bow and armor enchantment routes. They returned on turns 519 and 525. All four retained the sword after reloading slot 12.

### Scouting for counted cave loot

Run `python3 dev_info/validate_gameplay.py --compact --scout-caves "$validation_dir"` on saved SDL starts. [CaveScout](../project/NWR.Tests/Integration/CaveScout.cs) favors the known stairs field (4,4) but searches for the actual entrance. It plans with observed terrain, remembers item sightings and tries blind steps. It ignores undiscovered traps when planning and never selects an enemy or ranks loot by identity. It checks the inventory weight limit before pickup. See the [harness guide](test-harness.txt) for search limits and slots. A corpse also counts as a pickup. No kit, effect, money, identification, kill or travel is supplied.

Two independent samples used one start per class and engine seed 69. **Eleven of twelve descended and nine retained a pickup after reload.** Each successful pickup cost a turn. The check compares player data, carried weight, remaining ground quantity and occupancy. These optional probes fail on death. They do not require a particular generated item.

| Hero | Wave 11 start, first pickup or last turn | Wave 12 start, first pickup or last turn |
| --- | --- | --- |
| Viking | ScaleMail, 203 | Wonder scroll, 402 |
| Woodsman | Died underground after 277 | BandedMail, 198 |
| Alchemist | Killed by a jacchus underground after 260 | Rejuvenation, 242 |
| Blacksmith | Tunneling, eight charges, 266 | Ice, three charges, 287 |
| Sage | Identification, 405 | Corpse, 328 |
| Conjurer | Identification, 179 | Died in (4,4) after 204 following two poisoned spike messages |

Two private continuations restarted seed 69 at pickup. The Viking removed leather armor and wore ScaleMail, raising armor from 4 to 6 by turn 205. The Blacksmith waited to see the adjacent walls. The hero fired the unidentified wand southeast from (63,11) in caves (1,2) and walked onto the cleared dungeon wall at (64,12). Reload confirmed the open tile, 30 HP and seven charges on turn 269. The wand became identified on use. The driver used the pickup log to choose the wand.

### Village purchase, DemonBane and the caves

A separate replay of the same six wave 12 starts used `--shop-forest-starts`. All six bought and equipped armor, retained it through reload and met Oldman. The Conjurer spent 300 on an IronShield but exhausted the pursuit limit on turn 684. Five earned DemonBane. A private continuation loaded each reward checkpoint, restarted seed 69, equipped the sword in two actions and used the scout from Oldman’s field with its surface search still anchored at (2,2). All five retained the equipped sword and a cave pickup through reload.

| Hero | Paid | Armor before and after | Sword earned | Descent | Pickup and reload |
| --- | ---: | --- | ---: | ---: | --- |
| Viking | 300 | 4 to 11 | 275 | 511 | Corpse, 611 |
| Woodsman | 780 | 5 to 9 | 196 | 276 | BandedMail, 283 |
| Alchemist | 300 | 4 to 8 | 456 | 603 | Rejuvenation, 604 |
| Blacksmith | 300 | 6 to 13 | 314 | 555 | Strength, 631 |
| Sage | 300 | 4 to 11 | 266 | 498 | RingMail, 516 |

The shopping and forest leg still sees stock, actors, terrain and traps, identifies the selected purchase, trades directly and scripts the reward dialogue. The scout starts with no terrain memory. These runs stop underground before any god delivery or victory.

### From a purchased shield to the Temple and back

Wave 13 replayed the same six starts with [the Temple scout](test-harness.txt). Five reloaded with DemonBane equipped and cave loot. **Only the Viking returned from the Temple with Gungnir.** The Conjurer ran out of pursuit moves, the Alchemist found no route and the Woodsman and Blacksmith died after turns 317 and 638. Drinking Strength at the Blacksmith’s turn 631 checkpoint raised strength from 17 to 18 but did not save that route. The Sage cured fever on turn 694, contracted it again in the next world step and died after turn 748. A replay checked the cure before the world step and logged the new fever separately.

| Viking turn | Action and result |
| --- | --- |
| 98–611 | Paid 300 for a shield, raised armor from 4 to 11, earned DemonBane at 275, entered the caves at 511 and reloaded with a corpse at 611 |
| 680–1,001 | Took an unidentified Time Stop scroll, drank a cure at 791, found the stairs at 966 and spent the scroll in Deep Caves after repeated blocks. Thirteen ticks remained |
| 1,364–1,615 | Found the hole in field (1,2), took the Temple rope, reached Ketill, Agnar and Haddingr and chose all three sacrifices. Picked up Gungnir |
| 1,660 | Climbed back to the same Deep Caves tile. A fresh load retained the spear, quest discovery, equipped DemonBane, 57 HP, 361 XP, 590 satiety and 700 coins |

The driver scripts trade and dialogue, knows forest targets and hazards, restarts seed 69 and recognizes items by internal identity. Underground it favors known destination fields and explores observed terrain with blind steps. No gear, travel, protection or kills were supplied. Three private attempts to continue from the return save ended in death, one after eating a ration and reaching turn 2,088. No delivery to Odin or victory on this route.

### Through the Bazaar to Odin and an assisted victory

Wave 14 branched at the first cave pickup on turn 611. The [Odin scout](../project/NWR.Tests/Integration/OdinRoute.cs) delivered on **one of seven** saved starts. It reloaded after collecting Gungnir, entering the Bazaar and reaching Odin. The private continuation reproduced the battle result from the delivery save.

| Viking turn | What happened |
| --- | --- |
| 749–831 | Tracked a wishing wand and an Identification scroll after monsters picked them up. Identified the wand and spent its three charges on Invisibility, Invulnerability and Phasing |
| 1,039–1,517 | Drank protection eight steps into Deep Caves. Made three sacrifices, took Gungnir at 1,379, cured fever and phased east from the Temple into the Bazaar |
| 1,518–1,552 | Sold the starting soul-trapping ring for 5,000, giving up Thokk with that ring. Paid 4,158 for Ashes, Relocation, Traveling, Blessing and Recharging. Recharged the wand for protection, blessed Traveling and crossed via the black disk |
| 1,696–1,735 | After two uses of Relocation, drank protection and crossed into Valhalla. Odin took the spear on arrival. Reload confirmed ownership, completion, bridge collapse, 65 HP, 515 satiety and 1,542 coins |
| 1,736–2,206 | Ate the starting ration. Collected fortress supplies, including two wishing wands and 19 Strength potions. Raised strength from 18 to 67. Wished for food and protection, used Recall and Time Stop, reached Slaeter Sea and found Skidbladnir after ten Traveling scrolls |
| 2,335–2,443 | Beat Aspenth with DemonBane, took Gjall afloat, phased into the castle, defeated Gymir and took Mimming. Wished for Music and a glass ocarina, delivered Mimming to Freyr at 2,441 and sounded Gjall personally in the village |
| 2,485–2,486 | Victory after 42 waits, with 76 HP and 365 satiety. All five attackers, Odin and Thor died. After reload Freyr still had Mimming, the Viking held Gjall and waiting did not repeat victory |

**Assists and failures.** The selected world, seed 69 restarts, retries, map, trap and inventory knowledge, scripted trading, dialogue, wishes and targeting remain. No gear, effects, stats, kills or travel were granted. The committed scout stops at Odin. A private shortcut across space was fatal and another attempt chose the wrong vortex. The winning driver followed the actual gates. This was an assisted win with two deliveries.

The second Viking reached Gungnir but could not reach the fixed Temple waypoint. A private replay used a fourth wish for an extra Phasing potion, crossed in two stages via (46,9) and (64,3) and delivered at 1,463. The Conjurer and Sage died, the Blacksmith and Alchemist exhausted the armor search and the Woodsman found no cave wishing wand.

**Quest history [#105](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/105).** Heimdall acquired Gungnir after Odin died. The quest still read Completed at victory and reverted to None on load. Staging just Odin’s death after delivery reproduced this without advancing a turn. The spear stayed on the same ground tile across reload in that control.

### Wave 15 • keeping a delivery after Odin dies

The [journal regressions](../project/NWR.Tests/Quests/QuestValidationTests.cs) reproduced three ways of losing an earned delivery after a staged casualty. Reading the journal reset the description, picking up the drop set the stage to Found and loading the same turn erased completion. The quest now records the hand-in permanently. `CheckQuestItem` still reports current possession. [RGT 1.24](test-harness.txt) is needed only when a completed delivery cannot be inferred from the recipient's inventory. Older readers cannot open these extended files and earlier saves cannot reconstruct missing history.

A private replay from the previous Viking's pre-castle checkpoint reproduced **assisted victory on turn 2,485**. Odin and Thor died in battle. Two fresh loads through turn 2,487 kept the hand-in to Odin, Heimdall's ownership of Gungnir, Freyr's ownership of Mimming, the player's Gjall and all five attackers destroyed. Neither wait repeated victory. A separate staged probe killed all six recipients one at a time and reloaded after each death. All six deliveries remained complete.

### Scouting the eastern wall and trying unknown wands

Both previous Vikings replayed from their generated starts with `--scout-odin`. After Gungnir, [CaveScout](../project/NWR.Tests/Integration/CaveScout.cs) explored seen and visited corridors, drank a single Phasing potion and headed east. The first Viking crossed from (68,7) into the Bazaar on turn 1,447 and delivered to Odin at 1,756. The second crossed from (68,3) on turn 1,199 and delivered at 1,535 without spending a fourth wish on Phasing. Both reloaded with 1,542 coins. Seed restarts, scripted decisions, direct trading, marked stock, hidden cave loot, actor and map knowledge elsewhere remain. The scout stops at delivery.

A private variant followed visible enemies and tried unidentified wands without searching monster inventories. On the second map it used Light on turn 383, took a wand at (9,9) and discovered Wishing on turn 438. The first wish bought Invisibility, leaving three charges. The Viking skipped Identification, earned Gungnir at 1,117 and delivered at **1,427** with 71 HP. The first map needed a different search direction. After trying Fire, the Viking discovered Wishing on turn 779 but later died. Both searches used selected exploration priorities. The driver resumed map-aware travel for the cave gates. Searching for the gates with observed terrain instead led to disease or forced turns before finding the stairs.

**CURE-08 private control.** On the first map the Viking acquired lycanthropy on turn 989, transformed at 990 and regained control on turn 991. Reload showed 371 XP, ongoing infection and an empty pack. DemonBane, Invisibility and the wishing wand lay at the original tile (52,3). The longer replay transformed twice more and died after turn 1,005. Four branches restarted seed 69 and used Curing before transformation or after control returned. Each drink took one turn and left a vial. Only blessed Curing cleared infection. Reload preserved Viking form, control, XP and the unstarted spear quest. The earlier branches used the starting cure. The later ones supplied a replacement and both blessings were staged. The wave 16 Tier B test now walks back for the original potion.

**Six new starts.** All six bought and equipped armor. Five met Oldman and three earned DemonBane. The Conjurer exhausted the arrow search and archers killed the Sage and Woodsman. The Viking hit the first cave pickup limit. The Alchemist reloaded with leather armor on turn 878 and the Blacksmith with Pure Evil on turn 502. Neither had a cave wishing wand source. None delivered to Odin. These optional probes are separate from integration.

### Wave 16 • finding the wand and both gates

Run `python3 dev_info/validate_gameplay.py --compact --discover-odin "$validation_dir"` on saved SDL starts. The [scout](test-harness.txt) follows visible enemies and tries wands without reading enemy inventories. It explores for the stairs and the hole from seen and visited terrain. The successful direction was selected after trying alternatives. It still knows the usual entrance and hole fields. The shop, forest and Bazaar legs retain scripted actions and map knowledge.

**One of two earlier Vikings delivered.** The Viking who had needed an extra Phasing potion in wave 14 now reached Odin after a longer search. The other died after turn 1,420 without finding Wishing. The original map-aware `--scout-odin` still delivered on that map at 1,756.

| Turn | Successful Viking |
| --- | --- |
| 11–382 | Paid 300 for a shield, earned DemonBane at 242, descended at 335 and picked up an unknown wand. |
| 383–438 | Tried Light, then a second wand at (9,9) in (1,2). Wishing opened a prompt and spent one of four charges. Wished for Invisibility, Invulnerability and Phasing without an Identification scroll. |
| 1,244–1,952 | Found stairs in (2,0) at (45,7), drank protection, cured fever, found the hole in (1,2) at (40,11) and resolved three sacrifices. Reloaded with Gungnir and one wish. |
| 1,953–2,026 | Replaced the spent cure with the last wish, drank it and ate the starting ration. Phased east from (68,3). Reloaded in the Bazaar with the empty wand. |
| 2,027–2,251 | Sold the soul ring for 5,000. Paid 4,158 for Ashes, Relocation, Traveling, Blessing and Recharging. Restored one wish for protection. Crossed Bifrost and reloaded with Odin holding Gungnir, 76 HP, 199 satiety and 1,542 coins. |

**Assisted victory on turn 3,033.** A private continuation recharged the empty wand in Gods Fortress for food before gathering supplies. Earlier attempts fainted at 150 satiety on turns 2,300 and 2,500. Four more wishing wands and 26 Strength potions helped the Viking reach strength 72. Recall, blessed Time Stop and six Traveling reads led to Skidbladnir at 2,769. DemonBane killed Aspenth at 2,889. The hero took Gjall, put Invisibility back on before resurfacing, avoided occupied tiles and phased into Gymir's castle. Music and the glass ocarina enabled delivery of Mimming to Freyr at 2,996 and a return to the village. The hero sounded Gjall at 2,998. All five attackers died. Odin and Freyr retained both gifts and the Viking retained Gjall. Two fresh loads through turn 3,035 preserved the result without another victory event. A second run from the reloaded Odin checkpoint produced byte-identical victory files.

The driver used selected worlds, seed 69 restarts, known actors, traps, stock and later loot, scripted trade, wishes, targeting and dialogue. Selling the ring gave up its use against Thokk. No gear, stats, transfers or battle kills were granted. The committed scout stops at Odin.

**[Hill Giant Crush #106](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/106).** An earlier return without the ring equipped ended after turn 2,920. A private trace confirmed that Crush rolled 28 against 22 HP with 127 ticks of Invulnerability left. The state changed to Dead while HP still read 22. At the time both engines blocked calculated melee damage but let Crush through. In a separate 1 HP test the first hit spent Second Life and the second killed the reloaded Viking. The [remake rule](gameplay-rules.md) now covers Crush. See FOE-09 and FOE-10 below.

### Alchemist delivery without a wish

A private replay returned the previous wave's Alchemist to the village from the first cave pickup at turn 878. The hero already had DemonBane and a paid shield. The merchant sold a GreyCloak for 300. Its Invisibility survived reload. Selling the starting soul ring for 5,000 financed one normal Phasing potion for 1,080. The hero drank existing Curing and Constitution, descended twice, used Speed and reached the Temple on turn 1,448. Without Curing the hero died of fever after 1,200.

The observed search stalled after Ketill. A second approach used known paths for all three sacrifices and earned Gungnir at 1,509. The scout used observed corridors to reach (68,15) and spent the purchased Phasing to enter the Bazaar. Ashes, Relocation, Traveling and Blessing cost 2,958. The black disk and two Relocation crossings led to Bifrost. **Odin took the spear on turn 1,889 without any wish or Invulnerability.** Reload confirmed completion, ownership, bridge collapse, 20 HP and 1,362 coins. Two runs from the same generated world matched byte for byte. The driver scripted trades and identification, knew gates, traps and actors and restarted seed 69 at checkpoints. No goods, money, kills or transfers were supplied. This route ends at delivery.

### Six fresh discovery attempts

All six bought and equipped armor, five reached Oldman and four earned DemonBane and reloaded with a cave pickup. None delivered. The Conjurer exhausted the arrow search and the Sage died after turn 314. The Alchemist found no path after collecting a war hammer. The Blacksmith tried Light and hit the search limit. The Woodsman tried Healing, Ice, Light and Armoring before dying after 940.

The Viking tried Ice on turn 570 and Wishing at 831. The starting cure cleared fever at 838 but the next world step inflicted it again. Disease killed the Viking after 1,299. A private replay delayed Curing until 20 fever ticks remained on turn 932. Lycanthropy forced play at 1,036. Control returned at 1,037 with an empty pack. The scout stopped there. See [CURE-08](strategy-guide-tests.md) for a controlled recovery of the dropped potion.

**[Unidentified names #107](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/107).** In four fresh processes the same turn-382 wand was called laurel, teak, rosewood and sycamore. Each use identified Light and took charges from nine to eight. Two same-engine controls used the wand and reloaded the earlier save. The original unidentified name and nine charges returned in both. Fresh initialization shuffles the display prefixes. The following runs check the fix across all four families.

### Saving unknown names and trying Hastening

Before the fix a regression expected a pine wand and loaded an elder wand. RGP 1.23 now stores 98 item and locale ID pairs (588 bytes). All 24 wand, 17 ring, 34 potion and 23 scroll mappings agreed across four launches of one converted save. Using the forked wand revealed Light and spent one of nine charges. The tables also matched within each fresh SDL hero across slots 0, 9 and 10. These were file comparisons. Two pairs of Russian labels still have identical text.

Older builds cannot read new player files. The reader accepts 1.21 and 1.22, including the latter's Quickening roll. Their original names are unrecoverable. Resaving fixes the startup shuffle in place. Converting the turn-3,033 victory and reloading through turn 3,035 retained both deliveries, the horn and all five destroyed attackers. See [save format](test-harness.txt) and [regressions](../project/NWR.Tests/Serialization/WorldStateTests.cs).

**[WAND-06](guide-cases.md).** A fresh Conjurer spent an unidentified smudged scroll on an empty fir wand. Reload retained the name, 14 charges and the worn Quickening speed of 15. A private driver selected a visible allied guard on turn 7. Hastening spent one charge and one turn. The guard's speed rose from 15 to 18. Reload showed 29 ticks left and the same allegiance. After waiting until turn 37 the guard was back at 15. The driver knew the starting items and target. The linked engine test also supplies hostile and resistant controls.

### Two Alchemists deliver without Wishing

Run `--scout-odin-no-wish` with generated start directories. The previous Alchemist again delivered at 1,889. A fresh Alchemist spent 252 on gauntlets, earned DemonBane at 245 and picked up a scroll at 617. The GreyCloak and Phasing cost another 1,380. Gungnir followed at 1,787. After the first Relocation the scout had one ration and 219 satiety. Waiting to eat cost control at 2,100. Eating on turn 2,032 raised satiety to 418 and allowed the second crossing. **Odin received Gungnir on turn 2,285.** Reload confirmed 21 HP, 165 satiety and 1,410 coins. Neither delivery used Invulnerability. Both sold the soul ring and retain the route assists above. Three other worlds stopped earlier at arrow stock, WeirdFume or cave descent.

### Retrying the infected Viking from turn zero

Two private scripts won on the same previously failed Viking world. Both paid 780 for RingMail_2, raised armor from 4 to 9, earned DemonBane at 206, tried Ice at 570 and discovered four-charge Wishing at 831. They spent the wishes on Invisibility, Immunity, Invulnerability and Phasing. At 836 poison resistance was 1 and the starting cure remained unused.

| Route | Gungnir | Odin | Gjall | Freyr received Mimming | Sounded horn | Victory |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Known gates and captives | 1,070 | 1,560 | 2,134 | 2,243 | 2,245 | 2,280 |
| Observed gates and captives | 1,682 | 2,166 | 2,748 | 2,861 | 2,863 | 2,895 |

The second scout favored north after an eastern attempt starved. It found stairs at 926 and the hole at 1,362. Remembering Haddingr's sighting at 1,421 let it return after Ketill and Agnar. It phased east, sold the soul ring for 5,000 and paid 4,158 for rings and scrolls, including Recharging for a protection wish. Eating between crossings on turn 2,066 avoided another forced turn at 2,100.

Fortress supplies funded wishes for food, protection, Music and a glass ocarina. Fourteen Strength potions with blessings raised strength from 18 to 54. Recall, Time Stop and Traveling led to the ship. DemonBane killed Aspenth. The Viking took Gjall afloat, put Invisibility back on before surfacing and waited for Phase to expire inside the castle before fighting Gymir. Music and the ocarina enabled delivery and the return home. The Viking won with 75 HP, 1,211 XP, 355 satiety and 1,062 coins.

**Both victories were assisted.** The scripts used retries, selected routes, seed 69 restarts, hidden actors, traps, stock and later paths, scripted purchases, identification, sacrifices, dialogue, wishes and targeting. No items, stats, effects, money, transfers or kills were granted. Two further loads per win preserved the gifts, horn and five destroyed attackers without another victory event. All 52 post-migration checkpoints retained their respective name tables. The private scripts go beyond the committed scouts.

**Separate recovery attempt.** When control returned on turn 1,037, the stripped Viking walked from (41,16) to the dropped gear at (43,15). Three of twelve seed retries recovered eight items, including a one-charge Wishing wand. At 1,051 reload showed DemonBane, Invisibility and RingMail_2 equipped, 65 HP, armor 12 and 475 XP. The infection remained. Nine attempts relapsed. Neither victory depended on this recovery.

### Wave 18 • forced drops and remembered captives

**Equipment.** On the old build a cursed Ashes ring still counted as worn on the floor after a staged guard death or Viking transformation. A separate test switched the equipped Viking into a rat and got armor −1 instead of 3. Forced drops now end the old wearer's bonuses before ownership changes. Body switching drops gear before copying the new stats. [FORM-08](guide-cases.md) checks the ring and mace through reversion and reload. Picking up a dropped ring gives no protection until the hero wears it. Ordinary removal still fails while cursed. These changes do not repair already affected saves or establish what a change in size should do.

**[Java v0.11 comparison](ab-test-java-vs-cs.txt).** One point of poison resistance blocked exposure in both engines. Wearing Immunity supplied that point only in C#. The ring did not clear an existing infection. Normal and blessed Curing each spent one potion, left a vial and restored one HP in the trace. Only the blessed dose cleared the infection.

**[Animation potion](guide-cases.md).** The extra fuzz batch initially passed 99 of 100 sequences. Seed 10018, sequence 70, moved, dropped a ration and Curing, then used a supplied Animation potion. The engine caught and logged a null reference. Independent replay with `NWR_FUZZ_REPLAY_SEED=100851357` reproduced the error. The potion was consumed without teaching the skill. The item now passes skill ID 16 to the existing ChangeSkill handler. The same sequence passed, and SKILL-06 verified one turn, one vial and Animation 0 to 1 through reload. The test does not attempt to animate a corpse.

**Scout.** The [Temple regression](../project/NWR.Tests/Quests/SacrificeRouteTests.cs) stages entry and places Agnar one step north of the hero. With seed 57 the scout saw him on turn 4, reached Ketill on 113, returned using the sighting, reached Agnar on 182 and picked up Gungnir on 211. It still scripts the choices. Use `--discover-odin-no-wish` for the Alchemist version. It keeps known cave gates. Use `--scout-odin-no-wish` to compare with known captive paths. Both can sell the soul ring before paying for the cloak if cash is short.

**Pre-crash evidence.** The interrupted session recorded two Viking deliveries on selected starts. The first wore Immunity at 834, picked up Gungnir at 1,707 and delivered at 2,018. A private continuation collected Gjall at 2,623, delivered Mimming at 2,730, sounded the horn at 2,732 and won at **2,767** with 71 HP. The second wore Immunity at 441, picked up Gungnir at 1,731, ate at 2,005 and delivered at 2,110. These traces used wishes, scripted decisions, seed restarts and hidden information. The restart erased the temporary saves and private continuation. The recovered logs cannot establish a replay of the final scout or an unassisted victory.

**Six fresh starts after recovery.** All six bought armor. Four earned DemonBane. No one delivered. One Viking died during wand discovery after turn 923. The other two lost the path during the first pickup search and after trying Armoring. One Alchemist died to a bandit after turn 293 and another exhausted the arrow search. The third spent 780 on ring mail and had only 220 left for a 300-coin cloak. The original 180-action search failed. Extending the search and selling the soul ring for 5,000 at the cloak shop allowed purchases of GreyCloak on turn 946 and Phasing for 1,080 on turn 954. Both reloads passed. A swordsman killed the Alchemist after turn 1,397 in Deep Caves.

### Wave 19 • four deliveries without wishes and a replayable Viking victory

**Selected replays.** Four starts that failed in wave 18 reached Odin with [the no-wish scout](test-harness.txt) using `--discover-odin-no-wish`. Each paid for armor, earned DemonBane, sold the starting soul ring for 5,000, bought a GreyCloak for 300 and paid 1,080 for Phasing. The Bazaar bill was 2,958. Reload confirmed Odin held Gungnir, the completed quest, the collapsed bridge and a living hero. None used Invulnerability before delivery.

| Start and armor | Oldman reward | Gungnir | East steps / Phase ticks | Odin | HP / satiety / coins |
| --- | ---: | ---: | ---: | ---: | ---: |
| Viking, Helmet | 325 | 1,140 | 8 / 22 | 1,700 | 67 / 550 / 1,482 |
| Viking, Shield_1 | 305 | 1,337 | 12 / 14 | 1,658 | 64 / 592 / 1,362 |
| Viking, Shield_2 | 302 | 1,523 | 8 / 18 | 1,967 | 54 / 283 / 1,362 |
| Alchemist, RingMail_2 | 511 | 1,562 | 18 / 21 | 1,880 | 21 / 570 / 882 |

**Why the route changed.** An empty room stopped the Shield_1 Viking at (27,1). The pickup search now tries blind steps across field edges after exhausting local options. It found Displacement across the north boundary and reloaded on turn 445. A separate diagnostic found no Wishing wand on the floor or carried by an actor in any of the three first cave layers at pickup. Retrying cleared combat tiles still left one scout stuck and another starving. The Vikings now go straight from Oldman to the village shops. Asking villagers to yield on both journeys changed the timing of the Shield_1 run, which had lost control on turn 1,515.

**Alchemist.** The earlier swordsman death after turn 1,397 reproduced. Delaying Speed until near the known hole allowed entry on turn 1,375. The easternmost connected floor was column 58. A private map-assisted crossing delivered at 2,119. The integrated scout used seen and visited terrain to reach (58,3), drank Phasing on 1,621 and ate in the Bazaar at 603 satiety. With little food the scout accepts more first-bank landings and aims closer to Bifrost on the second. Another replay rolled just 14 ticks for an 18-step crossing and failed.

**Assisted victory.** The first Viking's delivery save matched the private continuation's input byte for byte. Three fortress wishing wands, four Recharging scrolls, MithrilMail and 21 Strength potions (11 blessed) enabled the next leg. Strength rose from 18 to 56. The first wishes bought food and protection. Recall, blessed Time Stop and eight Traveling reads led to Skidbladnir on turn 2,130. DemonBane killed Aspenth at 2,269 and Gymir at 2,358. The hero collected Gjall afloat at 2,271, took Mimming, wished for Music and a glass ocarina, delivered Mimming to Freyr at 2,370 and sounded Gjall in the village at 2,372.

The Viking won at **2,405** with 75 HP and 445 satiety. Replaying the same pre-horn save with battle seed 70 instead of 69 won at 2,409. In both reloads the five attackers were destroyed, Odin had died, his quest remained complete, Freyr held Mimming and the hero held Gjall. Another world turn emitted no repeat outcome. The committed scout ends at Odin. The private continuation matched all six checkpoint triples across two builds. These are two battle outcomes on one selected world. Seed restarts, retries, known gates, actors, traps, stock and later loot, scripted trades, identification, targets and dialogue remain. Selling the ring forfeits its use against Thokk. No items, effects, stats, money, transfers or kills were granted on this route.

**One random stream after Odin.** A separate private run loaded the turn-1,700 delivery with seed 69 and played through the battle without reloading or reseeding. With zero or one wait before reading Time Stop at the vortex, the scout could not find a clear shore in Mimer's Well. With two waits, the Viking delivered Mimming at 2,433, sounded Gjall at 2,435 and won at **2,466** with 76 HP, strength 55 and 384 satiety. Reload confirmed both quests, all five attackers destroyed and no duplicate outcome on the next turn. Repeating the successful timing reproduced all 18 save files for slots 22 through 27 byte for byte. The route still restarts the random stream on earlier legs and uses the same map knowledge and post-delivery wishes.

**Six fresh SDL starts.** All six bought armor and four earned DemonBane. The Woodsman and Blacksmith stopped successfully there. The Conjurer exhausted the arrow search and a bandit killed the Sage. Neither fresh delivery attempt succeeded. The Alchemist found no affordable Phasing within 475 actions. The Viking bought both supplies but kept trying to enter an occupied tile across a field boundary. A private trace showed Retchweed at layer coordinates (286,53). Movement into an enemy on the next field requests passage instead of melee. Avoiding occupied tiles in other fields got past that obstacle. An archmage killed the Viking after turn 1,038.

**Other checks.** [FORM-04](guide-cases.md) stages a Weird Fume attack, cursed Ashes and lycanthropy. A Gnome gained a finger, dropped the ring and returned from werewolf form with the finger free. Body weight went from 50 to 75 and back to 50 through saves. The recovered ring restored heat resistance and resisted ordinary removal. Wave 30 checks potion forms separately. The [Java comparison](ab-test-java-vs-cs.txt) consumed Speed, produced a vial and verified that the worn Quickening bonus outlasted the potion in both engines.

### Wave 20 • from a new Viking to victory on one random stream

**Two assisted wins on one generated world.** The private driver loaded the original helmet Viking at turn zero, started seed 69 once and saved checkpoints without loading them during play. Both runs paid 180 for a helmet, returned to Oldman on turn 347 after 56 melee attacks, waited twice, equipped DemonBane and bought a GreyCloak at 462. Selling the soul ring funded Phasing at 840 and the Bazaar bill. Both saved the original Curing potion, spending one turn waiting at the counter.

| Milestone | Known surface stairs | Searched for surface stairs |
| --- | ---: | ---: |
| Temple entrance | 1,333 | 1,407 |
| Gungnir pickup | 1,447 | 1,522 |
| Odin received Gungnir | 2,031 | 1,760 |
| Skidbladnir pickup | 2,453 | 2,227 |
| Gjall collected afloat | 2,602 | 2,372 |
| Freyr received Mimming | 2,702 | 2,471 |
| Sounded Gjall in the village | 2,705 | 2,474 |
| Victory | **2,746** | **2,508** |
| Final HP / satiety | 73 / 504 | 71 / 542 |

The first Viking cured fever on turn 1,448. A previous attempt drank Curing in the village and had none left in the Temple. Without eating on arrival at Gods Fortress the hero lost control on 2,100. Eating the starting ration at 2,042 raised satiety from 209 to 408. The second run used [CaveScout](../project/NWR.Tests/Integration/CaveScout.cs) to discover the surface stairs on turn 1,062. Both used known underground gates and observed captives. A separate search for the Deep Caves stairs found them at 1,746, but the hero lost control on 2,300 after eating the only ration. Searching for the hole from the earlier descent stalled at (21,2).

Each win used DemonBane against Aspenth and Gymir. Both reached strength 55 and spent five fortress wishes on food, two doses of Invulnerability, Music and a glass ocarina. Reloads retained both completed deliveries, Gjall and all five attackers destroyed. Waiting did not repeat victory. Odin died in the first battle. Both recipients retained the gifts in the second. Repeats reproduced all 48 and 51 post-start checkpoint files respectively. Earlier runs beginning at the turn-325 reward on this world won at 2,301 and 2,593 by collecting a fortress cure before other supplies.

**Searching for all three gates.** The scout found the surface stairs at 1,062, the underground stairs at 1,746 and the hole at (57,15) on 1,953. The hero took Gungnir at 2,141 but lost control on 2,300. A repeat bought eight rations at the Bazaar for 96 coins on 2,248. Eating after purchase and after relocation extended play to 2,700. Eating the second ration earlier raised satiety to 498 on 2,352, then the hero lost control during relocation on 2,391. Waiting one turn before Traveling shifted the interruption to 2,392. None of these runs reached Odin.

**Limits.** The driver used a selected world, retries, chosen timing and knowledge of fields, hazards, stock, actors and item identities. It marked purchases identified, traded directly and scripted dialogue, sacrifices, targeting and wishes. No items, transfers, stats, money or kills were granted on these routes. The private driver avoided all occupied field crossings. The committed scouts end at Odin, still restart seed 69 between legs and allow mobile actors to yield.

### Wave 20 • six no-wish deliveries on earlier starts

* The previous wave's Viking tried the same crossing for 600 turns. [TravelTests](../project/NWR.Tests/Integration/TravelTests.cs) stages a Retchweed and an alternate crossing. The player must enter beside the plant before attacking. A plant always refuses passage across a field edge. Blocking every occupied crossing changed the timing of the previous Alchemist's route and a hill giant killed that hero. Restricting the rule to plants and avoiding an adjacent archmage while invisible let the Viking deliver on **1,679** with 68 HP. The other three Vikings delivered on 1,700, 1,851 and 1,967 and the earlier Alchemist on 1,880.
* The previous wave's other Alchemist missed affordable Phasing while waiting for the shop path to clear. The [river route](test-harness.txt) spent the cave's woven Identification scroll on the starting tepid potion at 848. It was Phasing. This saved 1,080 coins. Speed at the entrance to Deep Caves, three sacrifices and the identified potion brought the hero to the Bazaar at 1,678. One selected wait before blessed Traveling, a blue exit and Relocation led to Odin at **1,759** with 21 HP, 691 satiety and 2,442 coins.

All six sold the soul ring, forfeiting its use against Thokk. None used Invulnerability. Reloads checked the hero, quest, collapsed bridge and actual ownership of Gungnir. These selected replays use the assists described above.

**Six new SDL starts.** All six bought armor. The Woodsman, Blacksmith, Viking and Alchemist earned DemonBane. A bandit killed the Sage and the Conjurer exhausted the arrow search. The Alchemist died to a werewolf after turn 422 before the river experiment could reach the shops again. The Viking drank Curing on turn 667 and died of fever after 1,386. A private replay waited on 667, entered the Temple with 194 fever ticks, used the saved potion on 1,194 and picked up Gungnir at 1,654. Odin accepted it on arrival at 1,949. Reload showed 67 HP, 501 satiety and 1,362 coins.

### Wave 21 • the forced turn at Vid River

A private replay of the three-gate route showed lycanthropy and 460 satiety on turn 2,390. On 2,391 the Viking transformed into a werewolf with 30 Prowling ticks. The engine refused a save during forced play. In a second replay, processing automatic turns returned control on hero turn 2,392 with 458 satiety and ongoing infection. The Relocation and Invisibility effects were gone. Three more transformations began at hero turns 2,398, 2,400 and 2,453. The probe stopped during the fourth transformation. Check for an affordable Immunity ring or a spare Blessing scroll for Curing before trying this crossing again.

### Wave 21 • keeping the starting cure

With [NWR_DELAY_CURING=1](test-harness.txt), the no-wish scout waits one turn in the village if fever is absent and checks again at the Temple. Seven of eight selected starts delivered Gungnir. The wave 20 Viking’s turn-zero and pre-decision checkpoints matched in both runs. Early Curing led to death from disease after turn 1,386. Delayed Curing at 1,194 reproduced all three delivery files from turn 1,949. The fresh Alchemist died to a werewolf after turn 422, before this choice.

The four older Vikings still delivered on turns 1,679, 1,700, 1,851 and 1,967. The two older Alchemists delivered on turns 1,880 and 1,759. Each arrived one HP lower, with unchanged satiety and coins. The option keeps the same scripted trading, sacrifices, known gates and random stream restarts between legs. Selling the soul ring still forfeits its use for Thokk. This comparison ends at Odin. [GOD-11](guide-cases.md) still needs matched worlds and a wider check of surviving allies.

**Six new SDL starts.** All six bought armor and earned DemonBane after a reload on the [shop and forest route](test-harness.txt). The Viking returned to Oldman on turn 238, the Sage and Conjurer on 294, the Woodsman on 317, the Blacksmith on 357 and the Alchemist on 427. The Conjurer bought ChainMail for 780. The Sage bought bracers for 408, 19 arrows for 182 and a longbow for 180. Neither new kit contained a fire wand. These are engine replays with scripted purchases, targeting and route knowledge.

### Wave 22 • three gates and a crossing without infection

The private scout replayed the wave 20 helmet Viking from turn zero on one seed-69 stream. It found the three gates on turns 1,062, 1,746 and 1,953 and took Gungnir on 2,141. In one failed attempt, blessing the original Curing potion during relocation and drinking it on 2,391 cleared infection. A werewolf reinfected the Viking on the very next turn.

Selling the Lazlul Rope for 500 covered the 234-coin shortfall for Immunity and the original supplies. The Viking paid 1,620 for Immunity and equipped it on 2,191 in place of Ashes. The hero added Ashes on 2,484, immediately after the second Relocation. Waiting until the bridge exposed the hero to lethal fire on the approach. With both rings the Viking crossed on 2,529 and delivered to Odin on 2,544 with 61 HP, 266 coins and the unused starting cure. All three delivery files matched a second run on the updated engine.

The hero took MithrilMail and 21 Strength potions from Gods Fortress, blessed 11 doses and reached strength 57. Blessed Time Stop and two Traveling reads led to Skidbladnir on 2,926. DemonBane killed Aspenth on 3,054. The Viking took Gjall afloat on 3,056.

**Two deliveries and two wishes.** DemonBane killed Gymir on 3,132. After collecting Mimming, the Viking wished for Music and a glass ocarina, delivered the sword to Freyr on 3,138 and sounded Gjall in the village on 3,140. Victory came on **3,174 with 68 HP**. A fresh load retained both gifts, Gjall and all five attackers destroyed. Waiting one more turn produced no second outcome.

A repeat matched 69 save files and both logs byte for byte. The driver used a selected world and timing, scripted actions, direct trades and sacrifices, and hidden information about terrain, hazards, actors and stock. Selling the starting soul ring gave up its use for Thokk. No Invulnerability or intermediate reload was needed.

**One delivery and no wishes.** A third replay matched all 63 shared save files through Gjall. The Viking surfaced, read the spare Recall scroll and sounded Gjall in the village on 3,060. The driver recorded zero wish prompts. The battle ended in defeat with the hero alive. This attempt skipped Gymir and the delivery to Freyr and changed the battle timing. It cannot isolate the effect of Mimming on the outcome.

**Six fresh starts.** All six bought armor and met Oldman. Five earned DemonBane and kept their XP through reload. The Blacksmith returned on turn 265, the Viking on 279, the Woodsman on 318, the Conjurer on 417 and the Alchemist on 539. The Conjurer began with ten fire charges and the Sage with eleven. Neither encountered the scout’s trigger for firing at WeirdFume.

An archer killed the Sage after turn 201. A private replay matched all nine starting, armor and meeting files. It prioritized archers with the starting fire wand, spent all eleven charges on turns 131–149 and confirmed one archer dead at impact. Another archer killed the Sage after turn 166. Keep the original scout tactics while testing alternatives on more starts.

### Wave 23 • victory without wishes

The same helmet Viking won on **turn 3,178 with 68 HP, 472 satiety and 266 coins**. This private replay started from turn zero on `673f24b` with seed 69. It followed the three-gate route through Gungnir, Gjall and Gymir. After collecting Mimming on turn 3,134 the Viking kept the sword, read the spare fortress Recall scroll, landed in the village at (38,3), waited four turns and sounded Gjall on 3,140. The host recorded zero wish prompts through victory. The Viking still had nine charges across three wishing wands.

Odin and Thor fell. All five attackers were destroyed. A fresh load of slot 27 retained the completed Gungnir quest, the living Viking, Mimming and Gjall. One more turn produced no second outcome. A repeat and a fresh build at the same revision matched all 69 save files and both logs.

**Leaving Mimming behind also worked.** On `0604fee` the Viking defeated Gymir on turn 3,132, walked onto Mimming and spent the pickup turn waiting. Recall landed on the same village tile. Gjall sounded on 3,140 and victory came on 3,178 with the same HP, satiety and coins. The host again recorded zero wish prompts. After reload the sword remained on the castle floor at (53,6), the Gungnir quest was complete and all five attackers were destroyed.

Two controls skipped Gymir and Mimming. Both sounded Gjall on 3,140 with 68 HP and 510 satiety, and both lost. One waited at its Recall landing. The other walked to (72,13), the prior two-wish victory tile. Differences in combat, movement and random draws leave the effect of fighting Gymir open.

These assisted runs used the selected world, timing, hidden map and stock information, scripted trades, targeting and sacrifices, and the same fortress supplies including 21 Strength potions. The Viking sold the soul ring and used no Invulnerability.

### Wave 24 • two wins on a second generated world

**Victory on turn 2,316 with all five defenders still present.** The Wave 19 Viking who bought Shield_1 for 300 coins returned to Oldman on 305 and delivered Gungnir to Odin on 1,679. A private replay on `7d6bbda` loaded that checkpoint once and used one seed-69 stream to the end. The fortress held one Time Stop scroll, 14 Strength potions and no MithrilMail. The Viking took PlateMail, blessed 11 of the 14 doses, reached strength 45 and used both Recall scrolls. The vortex landing gave direct access to Skidbladnir. None of the 12 Traveling scrolls was needed.

Two waits before reading blessed Time Stop at the vortex led to the ship on 2,021. DemonBane defeated Aspenth on 2,163 and Gymir on 2,271. The Viking collected Gjall afloat on 2,165 and kept Mimming on 2,273. After Recall and four waits the horn sounded in the village at (10,15) on 2,279. Reload confirmed 74 HP, 134 satiety, 1,362 coins, Odin holding Gungnir and all five attackers destroyed. One more turn produced no duplicate outcome. A repeat matched all 24 save files and both logs.

**One wait instead of two** also led to both artifacts. The horn sounded on 2,279 at (62,6) and the hero lost on 2,316 with identical HP, satiety, strength and money. The fights and landing differed. With no wait, Aspenth killed the Viking after 2,139. Restarting seed 69 at the ship, Gjall and Mimming checkpoints won on **2,270** with 74 HP. Odin, Freyr and Heimdall fell. Replaying this chain from turn zero matched 63 files and six logs.

Both wins used zero wishes and no Invulnerability. The scout sold the soul ring, used known gates, hidden stock and actor information, scripted trades, sacrifices and targeting, selected timing and restarted the random stream between earlier legs. The three-gate driver stalled before finding an affordable GreyCloak in 480 actions on two worlds. Known-gate runs reached Odin on four. Two lacked the required Recall stock and another had no open approach to the sea vortex. These runs used private test drivers. The committed route still ends at Odin.

**Six more shop and forest replays.** All six Wave 23 SDL starts bought armor, met Oldman and reloaded with DemonBane and earned XP. The Viking returned on turn 245, Conjurer on 322, Blacksmith on 363, Alchemist on 405, Sage on 473 and Woodsman on 494. The scripted purchases cost 780 for RingMail_2 or ChainMail, 252 for Gauntlets and 300 for Shield_3.

The Sage started with nine charges on a fire wand. On turn 465 one shot left eight charges and killed WeirdFume. Its state changed to Dead while its recorded HP remained 11. The Sage reached Oldman with 20 HP and kept 31 XP through reload.

### Wave 25 • fewer supplies and a matched horn timing control

**Victory on turn 2,311.** Two private continuations loaded the Shield_1 Viking’s turn-1,679 Odin save on `c354bd0`. Each started seed 69 once, took PlateMail and drank ten fortress Strength potions. Both left the fortress Traveling scrolls behind. Two waits before blessed Time Stop at the vortex led to Skidbladnir on turn 2,035. DemonBane defeated Aspenth on 2,171 and Gymir on 2,270. Both runs collected Gjall on 2,173 and kept Mimming on 2,272.

The two runs matched 18 save files through slot 26 and logged the same Recall landing on turn 2,273 at village tile (70,10). They differed in the wait before sounding Gjall.

| Waits | Horn | Result | Surviving defenders |
| ---: | ---: | --- | --- |
| 0 | 2,274 | Victory on 2,311 | Odin, Thor and Tyr |
| 4 | 2,278 | Defeat on 2,315 | None |

Both used zero wishes and ended with 76 HP, strength 49 and 1,362 coins. A repeat of the win matched all 24 save files and the replay log. The first reload verifier tried a manual wait during a forced turn. The saved Viking had two ticks of Swoon left at 139 satiety. Processing the automatic turns returned control on 2,314. A manual wait reached 2,315 without a second outcome. Odin still held Gungnir at reload.

These outcomes apply to this world and random stream. Earlier checkpoints, known gates, hidden item and actor information, scripted trades and sacrifices, sale of the soul ring and chosen timing remain assists.

**Shopping on one stream from turn zero.** The earlier checkpointed route earned DemonBane on turn 305 and bought a GreyCloak for 300 coins on turn 385. Without the early reloads the Viking returned to Oldman on turn 359. From turn 393 through 873 the village floor held no GreyCloak despite a living merchant, changes in the till and 700 coins in the hero’s purse.

Shopping before the forest found a GreyCloak on turn 139. The Viking paid 300 on turn 141 and earned DemonBane on 476. Neither a 475-action search before the forest nor a separate search after the reward found Phasing. A third attempt kept the soul ring, descended on 615 and searched the caves. Prowling began on 1,386. Control returned on 1,387 with an empty pack. The scout stopped before checking the floor for the missing gear. This route has yet to reach Odin.

**Six more shop and forest replays.** All six Wave 24 SDL starts bought armor and passed the shop reload. The Blacksmith returned to Oldman on 287 with 18 XP and the Woodsman on 330 with 10 XP. Both retained DemonBane through reload. Archers killed the Viking after turn 165 and the Sage after 130. The Conjurer and Alchemist exhausted the 180-action arrow search before meeting Oldman. The scout requires a stack of at least 12 and reserves 180 coins for a longbow.

**The Sage survived a targeted replay.** The turn-zero, shop and Oldman saves matched the failed run byte for byte. On turns 126–128 the private driver aimed the starting Ice wand at the adjacent archer Thorbjorn by name. Three shots raised the Ice effect magnitude to 17, 29 and 45 on impact. The third killed the archer. The Sage kept 20 HP and seven charges immediately after the fight, returned to Oldman on turn 439 and retained DemonBane and 24 XP after reload. The driver knew the target and checked for other creatures beyond him. This one replay leaves the general scout tactics unchanged.

### Wave 26 • recovering the kit and earning Gungnir

**Where the gear went.** Two seed-69 replays from the Shield_1 Viking’s turn-zero save matched through the turn-615 descent. The east-first scout transformed on turn 1,386. The nine original inventory entries lay at (43,7) in cave field (2,2). On regaining control at (41,6), the Viking walked back, picked them up and equipped the original gear. Every item ID, quantity and wear state matched by turn 1,403. The replay timed out during a second bout on 1,415.

The north-first scout dropped the same kit at (11,8) in field (1,0) on turn 1,086. By turn 1,087 a Magician held all nine entries, including DemonBane and the 400 coins. Returning to the tile recovered nothing. Both traces account for the whole pack.

**Prevention and food.** A separate Viking replay sold the soul-trapping ring for 5,000, bought Immunity for 1,620 and equipped it on 162. The scout saw the lower stairs on 1,404 and reached Deep Caves on 1,405 without infection. Eating the only ration on 1,902 raised satiety from 349 to 548. The Viking starved after 2,450 while looking for the Temple hole. A 120-action village shopping attempt failed to acquire another ration.

**Gungnir on turn 1,165.** A route using known gates kept the soul ring and entered Deep Caves on 715. A Swordsman killed the Viking after turn 916. Excluding tiles occupied by Swordsmen produced a detour to the Temple on 1,011. A repeat matched all 33 save files through the entrance. The scout saw the three captives and returned to Haddingr’s earlier position after Ketill and Agnar. Sacrificing all three yielded Gungnir. The spear remained in the pack on reload with 54 HP, 1,085 satiety, 400 coins and the original cure and ration. There was no Phasing potion for the usual exit to the Bazaar.

Each attempt used one random stream from the start. The private driver scripted shopping, movement and sacrifices, inspected item identities and tracked inventory owners. The spear route used hidden gates, terrain, traps and enemy positions. It spent no wishes and used no Invulnerability. It stopped before delivery to Odin.

**Out of the Temple without Phasing.** A separate continuation restarted seed 69 at the turn-1,165 checkpoint. Refusing every occupied tile blocked the return. Allowing passage past two friendly Guardians let the Viking walk back to the hole and use the Lazlul rope on 1,233. He climbed from Deep Caves into the caves on 1,456. Stepping into the strange vortex at (13,12) in field (2,0) brought him to Mimer’s Realm in Midgard field (5,2), tile (59,11), on 1,465. Reload retained Gungnir, the rope, 54 HP, 785 satiety and an intact Bifrost. Three runs matched all 15 files, including the input. The driver used hidden terrain, gate and occupant information. This exit bypasses the Bazaar and its supplies.

### Wave 26 • three Eyes and no wishes for Thor

[LAND-03](guide-cases.md) starts the slot-8 Viking in Gods Fortress by staged transfer. Two Trap Generation scrolls share the tile with Enchantment. Transport reaches the Bazaar. Selling Enchantment for 3,750 pays for three Eyes at 1,200 each and Invisibility at 840, leaving 310 coins. The test moves the Viking to the surface stairs, then descends and walks to the reading sites. Each scroll costs one action.

On seed 14, reading at (27,8) replaces the pit at (26,7) with a trap. The second read at (30,7) determines how many pits remain. Both branches reload on turn 34.

| Second read | Open pits | Result |
| --- | ---: | --- |
| One staged turn of Confusion | 4 | The trap disappears and its pit stays gone. The pit at (31,6) still takes an Eye. The Viking walks out with two Eyes on turn 43. |
| Clear | 3 | A trap replaces the pit at (31,6). The Viking fills the remaining pits east first, picks up Mjollnir on 147 and climbs out on 169 with 25 HP. |

The clear branch stages the return to Asgard, approaches Thor and completes the delivery on 180. Reload confirms Thor owns the hammer. The driver knows the stock, pit coordinates and hidden traps. Other rolls missed pits or blocked the safe path. An earlier west-first attempt died to a Preden.

**Generated Sage.** Ari Ragnarsson’s unidentified starting scroll replaced two pits in one read at (26,10) on a different map. The confused control kept all five. Both reads taught the scroll type and spent one turn and one satiety. The changed terrain survived reload. Both branches walked back to the stairs and climbed out in seven actions. The confused Sage also spent the starting Curing potion. This private replay staged travel to the surface stairs, seeded the read and supplied Confusion in the control. The Sage carried no Eyes.

### Wave 27 • the ship and a Fire Dragon replace the Bazaar detour

**Assisted victory on turn 2,384 from a turn-zero save.** Hauk Ozursson’s Shield_1 start ran twice with seed 69. Neither run reloaded a checkpoint during play. The two replay logs and all 72 save components matched byte for byte. The Viking spent 600 coins in the village, kept his starting soul ring and used no wishes, Bazaar purchases, Invulnerability, Traveling or Time Stop.

| Turn | Route and checks |
| --- | --- |
| 31–476 | Pay 300 each for Shield_1 and a GreyCloak. Return to Oldman after 105 melee attacks and earn DemonBane. |
| 1,011–1,466 | Enter the Temple, pick up the rope and sacrifice all three captives. Take Gungnir on 1,165, climb out on 1,233 and use the cave vortex to Mimer’s Realm. Keep the starting Curing potion. |
| 1,555–1,670 | Pick up Skidbladnir at (26,6) in Slaeter’s Sea, launch and cross the Vid River. Kill a Fire Dragon in Nidavellir and eat it. Satiety rises from 581 to 665 and heat resistance from zero to one. |
| 1,800–1,909 | An Ice Dragon occupies the intended launch tile at (40,2). The first attempt there spends a turn without sailing. Retry successfully on 1,802. Cross Bifrost without Ashes on 1,878. The quest is complete by 1,908. Verify Odin owns Gungnir on 1,909 with 65 HP, 426 satiety, the ration and 400 coins. |
| 1,921–2,065 | Enter Gods Fortress. Eat the ration for 199 net satiety, use ten Blessing scrolls on ten Strength potions and put on PlateMail. Strength rises from 18 to 47. Take two Phasing potions and two Recall scrolls. Use one scroll to return to the village. |
| 2,228–2,344 | Enter the forest vortex at (29,14) in (4,4). Launch the ship again at sea. Drink Phasing at the well, dive and fight when solid. DemonBane kills Aspenth. Collect Gjall afloat. |
| 2,345–2,384 | Surface, read the second Recall and sound Gjall personally on 2,347 at village (19,6). The battle ends in victory after 37 turns. Odin dies. The other four defenders survive. |

Reload preserved the completed Gungnir quest, all five attackers destroyed, Gjall, the spare Phasing potion, Curing, 65 HP and 151 satiety. A further wait produced no second outcome. A separate attempt to collect Mimming lost control on turn 2,385. The winning route skipped the castle. The driver used selected timing, hidden terrain, gates, traps, actors and loot, direct shop transactions and scripted Oldman and captive dialogue. This was a private headless replay.

**Earlier checkpoint control.** Restarting seed 69 at turn 1,465 and drinking Curing immediately also delivered by 1,884. Neither Fever nor Lycanthropy was active at that checkpoint. The early drink raised HP by one. A separate attempt that kept the potion died to an Elle Giant. These branches do not establish a need for Curing.

### Wave 27 • spending scrolls instead of Eyes

Neither of two generated Sage worlds had an Eye of Sertrud on a map floor. Their Bazaars offered three and six normal Trap Generation scrolls respectively at 600 each. On Ari’s save the starter scroll left three pits. Selling the starting soul ring for 5,000 funded all three purchases. Reload retained 4,200 coins, no debt and three scrolls. Two paid reads at (56,10) and (32,11) left **one pit at (63,14)**, one spare scroll and no hammer after reload. The replay staged travel to the stairs and Bazaar. Blocked walks led to staging the paid reading positions too. Each read used seed 14. The last paid scroll, read from (64,15), replaced the final pit with a door trap on turn 13. Reload left zero pits and no Mjollnir.

**[Last-pit blocker #110](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/110).** A supplied Eye dropped on the former pit stayed on the floor. From the same one-pit save, dropping the Eye before reading the scroll produced Mjollnir. The Sage picked it up and reloaded with the quest at Founded. In a separate slot-8 Viking control, four staged Eye drops left (26,7) open. Both branches loaded the same turn-four save at (27,8). Reading on seed 14 and then dropping the fifth Eye left a door trap and no hammer. Dropping it directly and picking up the hammer reached Founded. Both outcomes survived reload on turn six. Travel and the Eye supplies were staged. Wave 30 adds recovery for newly covered pits.

### Wave 28 • the last Eye and the last turn of Confusion

The original [LAND-13](guide-cases.md) test reproduced [#110](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/110) with a slot-8 Viking. Stage Invisibility, travel and supplies. Four Eye drops leave the pit at (26,7). Start each comparison at (27,8) on turn four. After the reads, walk northwest, drop the fifth Eye and reload **before** pickup.

| Trap Generation reads | Tile before drop | Ground item after reload |
| --- | --- | --- |
| None or one confused read | Small pit | Mjollnir. Pickup reaches Founded and survives another reload. |
| One clear read on seed 14 | Discovered door trap | Eye |
| Clear, then confused after reload | Bare floor | Eye |

All four drops leave zero pits and quest state None before pickup. A repair relying on those two values could create a second hammer. Java v0.11 matches the surviving, replaced and cleared cases in a flat field with direct item calls. The existing three-Eye delivery still completes on turn 180. These observations precede the recovery change in wave 30.

**Confusion now wears off.** A persistent effect receives its final callback before its timer decreases. Confusion added a fresh dose during that callback. With one tick left from mead, a Viking waited and still had nine ticks left. Reading Recharging then drained both wands. [WAND-07](guide-cases.md) repeats this from a save. Waiting now lets Recharging raise Wishing from two to three charges and leaves Fire at seven. Reading immediately still drains both. Another drink on the last tick still extends Confusion. Java v0.11 renews it by 5–15 ticks without another drink. The C# change removes that extra roll, which can change subsequent random outcomes. No save format change.

### Wave 28 • finding the Temple exits and spending Phasing on the way to Agnar

Svein Yngvaldsson started in a second generated Viking world. On seed 69 he bought Shield_1 on turn 24 and GreyCloak on 142 for 300 each. One branch remembered Oldman’s location after seeing him on 414, met him on 417 and earned DemonBane on 512. He found the Temple hole on 1,644 but arrived infected. After transformation a Guardian took the dropped gear. The log and all 36 save components matched on the old and corrected Confusion builds.

The longer branch used a remote Oldman lookup and earned DemonBane on 330. The scout found the lower stairs by sight on 922, took Phasing on 1,028, avoided a visible Swordsman and entered the Temple on 1,497. It remembered all three captives. After sacrificing Ketill, the Viking could no longer find a path to Agnar. Drinking the found Phasing on 1,730 let him reach Agnar and Haddingr. He took Gungnir on 1,780, used the rope and returned to Mimer’s Realm on 1,980 with 71 HP, 270 satiety and the starting cure. He ate the ration and reached Slaeter’s Sea on 2,072. The ship had disappeared from the ground. An adjacent Orc carried it.

**Recovering Skidbladnir.** On a second replay from turn zero the Viking attacked the visible Orc at (25,5) in field (5,7). The ship dropped there. He stepped onto the tile, picked it up on turn 2,075 and launched on 2,079. All 66 save components through the encounter matched the earlier route. Immediately reloading the pre-fight checkpoint did not give the driver a visible enemy to target.

**Food on the return to Odin.** Three branches reloaded the same ship checkpoint at 71 HP and 375 satiety, restarting seed 69. The driver chose Fire Dragons using hidden positions. Each meal gained one heat resistance and 84 net satiety on the eating turn.

| Hunting route by field | Outcome |
| --- | --- |
| (1,3) | Fainted en route. Ate on 2,400 but starved after turn 2,535 with 71 HP still displayed by the test. |
| (5,5) | Ate on 2,134. Survived hunger faints and delivered Gungnir on 2,526 with nine satiety. |
| (5,5), (4,6), (3,6) | Ate on 2,134, 2,250 and 2,305. Crossed Bifrost on 2,459 and delivered on 2,477 with 228 satiety. |

Both delivery saves reloaded with the bridge collapsed, Odin holding Gungnir, the quest complete, the Viking alive at 71 HP and the starting cure still in his pack.

**Delivery from turn zero without a reload.** Increasing the private driver’s 30-attack limit to 65 let the Viking finish the third Fire Dragon fight. He ate on 2,116, 2,213 and 2,303. He crossed Bifrost with three heat resistance on 2,455 and delivered Gungnir on 2,479 with 71 HP and 226 satiety. Reload confirmed Odin’s ownership. The uninterrupted run entered Gods Fortress on 2,497 with 208 satiety. Trying to collect the previous Viking’s supplies stopped at a forced turn on 2,555.

Reloading the fortress entrance with seed 69, taking only two Recall scrolls and one Phasing potion, then reading Recall reached the merchant shop on turn 2,538. One ration cost 12. Eating raised satiety from 167 to 366. Repeating the shorter shopping list from turn zero landed outside the shop at (19,16) on the same turn.

Allowing forced turns during the walk let Svein reach the merchant on turn 2,692. He paid 12 for one ration, ate on 2,693 and recovered from 13 to 212 satiety. Reload confirmed the completed delivery, 71 HP, 388 coins and one spare Recall. The driver then spent its 120-action allowance looking for another ration. This run reached resupply, but the war was still ahead.

These private headless routes used selected timing, scripted dialogue, purchases, sacrifices and targeting, remote Oldman lookup on the delivery branch, and hidden knowledge of the map, gates, traps, stock, loot, enemies and HP. Svein earned the items without wishes, supplied gear or staged transfers.

### Wave 29 • resupplying Svein before Mimer’s Well

**From the village meal on turn 2,693.** Reloading with seed 69 restarted the random stream. Svein had 71 HP, 212 satiety and 388 coins. The scout left the shop while waiting for stock. A normal Strange Herb appeared at (55,9) on turn 2,742. Svein went back in and paid 54 on turn 2,746. Eating it raised satiety from 159 to 2,999. The Viking reloaded at 71 HP with 334 coins, an intact cloak and the completed Gungnir delivery. The shop check uses the building’s merchant to price goods. Checking the owner of a floor item after reload had missed stock.

Svein walked to the forest vortex at (7,13) in field (4,4) and reached Slaeter’s Sea on turn 2,854. A second reload confirmed 2,892 satiety. On the uninterrupted leg from the village checkpoint he used Skidbladnir, reached the well, drank Phasing and descended on turn 2,951. He relaunched, waited until solid and died to Aspenth after turn 2,980 with Strength 18. He did not get Gjall.

**From turn zero on a single random stream.** The route matched 90 earlier save components through Gods Fortress, including delivery to Odin on turn 2,479. Svein picked up and blessed Time Stop on the way to two Recall scrolls and Phasing. He recalled to the village on turn 2,543. The ration cost 12 on turn 2,632, sixty turns earlier than before. Eating it raised satiety from 73 to 272. The shop search stopped on turn 2,802 at 103 satiety with the blessed scroll still unused. A separate attempt to pack food before the first departure used the earlier seller lookup. It left with just the starter ration and stopped in the caves.

These private headless runs used real purchases, kills, sacrifices, loot and consumables. They used no wishes or supplied items. Assists included scripted trade, targeting and dialogue, remote Oldman lookup, selected timing and hidden knowledge of stock, terrain, gates, traps, enemies and loot.

**Assisted victory after a fortress reload.** Starting again from the same turn 2,497 fortress save with seed 69, Svein collected a Time Stop scroll and blessed it, gathered two Recall scrolls and Phasing, and blessed and drank eight Strength potions. Strength rose from 18 to 37. He recalled at 109 satiety. The merchant’s stock changed on the way to a ration. Svein paid 120 for WayBread on turn 2,624 and ate it on the next turn, raising satiety from 81 to 2,580.

He reached Mimer’s Well on turn 2,819, drank Phasing and read the blessed Time Stop scroll for 123 turns. He descended, launched Skidbladnir and waited for Phasing to wear off. DemonBane killed Aspenth on turn 2,842. Svein took Gjall while afloat, surfaced, read the remaining Recall and sounded the horn himself in the village on turn 2,847. The battle in Asgard continued while local time was stopped. Victory came on turn 2,885.

Reload retained Gjall, 71 HP, 2,320 satiety, 280 coins, 59 turns of Time Stop and the completed Gungnir delivery despite Odin’s death. All five attackers were destroyed. One more wait produced no duplicate outcome. The victory used the earlier route’s assists and a random stream restarted at the fortress. The group of changes does not isolate how much Strength or protection was necessary.

**Removing the reload.** With the same eight doses from turn zero, Svein reached Strength 36 and recalled to (2,17) on turn 2,598 with 107 satiety. The ration disappeared from the stock scan on turn 2,643, while he was at (29,6). The scout paused alive on turn 2,675 with 30 satiety and all 400 coins. The earlier checkpoint win did not reproduce on this random stream.

With seven doses from turn zero Svein also reached Strength 36. He bought a ration for 12 on turn 2,624 and WayBread for 120 on turn 2,822. He killed Aspenth on turn 3,058, took Gjall two turns later and sounded it in the village on turn 3,063. All five defenders fell. The game reported defeat on turn 3,099 while Svein still had 71 HP. He had delivered Gungnir but not Mimming. Neither uninterrupted attempt demonstrated victory.

### Wave 29 • learning three powers from Alfheim’s pools

[GuideAlchemyTests](../project/NWR.Tests/Guide/GuideAlchemyTests.cs) starts with the slot-8 Viking. A supplied cursed Traveling scroll reaches Alfheim on seed 58. Drink the starting cure to get an empty vial, wait one turn, then walk to the known banks. At (27,16) fill from the east. At (14,14) fill from the west and then the south. The Music, Diagnosis and Geology fills cost one turn each on turns 27, 42 and 44. Each drink costs another turn and leaves one vial. Reload with Musical Acuity, Diagnosis and Terraforming at one. Drawing Geology again from the same tile raises Terraforming to two. Playing a supplied glass ocarina returns the Viking to the village on turn 48. The pools supplied all three potions. The Viking had no acid resistance and used no recipes. Without the wait the Viking died after turn 30 following acid-fog messages. The exact killing blow was not established.

Wave 29 passed 269 engine tests, 19 scenarios, 110 Java comparisons with ten known differences, and 106 linked guide methods. Fuzzing passed 1,000 sequences on seed 15 and 100 on seed 10029. All ten SDL launches failed at screen creation in the sandbox. A GUI-only rerun outside the sandbox passed all ten on the same source.

### Svein’s uninterrupted victory

**Wave 30, assisted.** Svein Yngvaldsson started at turn zero on seed 69. After three Fire Dragon meals he gathered a Strange Herb at (59,15) in Vid River field (3,7). Eating it on turn 2,342 raised satiety from 364 to 2,999. Odin received Gungnir on 2,515. Seven blessed Strength potions raised Strength from 18 to 38. Svein gathered two Phasing potions, two Recall scrolls, two blessed Time Stops and ten Traveling scrolls in the fortress. He recalled and bought Mead for 60 coins.

Under separate Time Stops he killed Aspenth on 2,997 and Gymir on 3,087 using DemonBane. He picked up Gjall afloat on 2,999 and Mimming on 3,089. Mead and four Traveling scrolls brought him to Vigrid on 3,094. He walked to Valhalla, handed Mimming to Freyr on 3,206, recalled and sounded Gjall in the village on 3,208.

**Victory on turn 3,234.** All five defenders survived. Svein had 71 HP, 2,107 satiety and 340 coins. Reload preserved both deliveries and Gjall. Waiting a turn produced no second outcome. The log and 123 save components matched on the earlier and updated game builds. The prior seven-dose defeat on 3,099 also reproduced. Food, travel, combat and timing changed together, so the win cannot be attributed to Mimming alone.

There were no wishes, supplied items or checkpoint restarts. The private driver used selected timing, remote Oldman lookup, scripted purchases, dialogue, identification and targeting, plus hidden knowledge of stock, loot, gates, terrain, traps and actors. An unassisted victory is still open.

**Last Grynr pit.** [LAND-13](guide-cases.md) stages travel, Invisibility and supplies. Cover the last pit twice and reload. Only the first cover produces the localized glow clue. Stepping on the trap resolves its normal effect and reveals the pit. A confused read also reveals it. Supply the last Eye, reload before pickup and deliver exactly one hammer to Thor on turn 18 or 14 respectively. The three-purchased-Eye route still delivers on 180. A collapsing roof cannot erase the recovered pit. An old save with the pit already erased has no marker.

Wave 30 passed 280 engine tests, 19 scenarios, 111 Java checks including 12 known differences, and 110 linked guide methods. Fuzz seeds 15 and 10030 passed 1,000 and 100 sequences. The Woodsman SDL launch failed at X11 window focus. A GUI-only retry passed all ten on the same source.

### Wave 31 • Svein finds Oldman by sight and wins with one delivery

**Victory on turn 2,704.** Two uninterrupted replays from the same generated Viking start with seed 69 matched the event log and all 105 save components. Odin died. Heimdall, Freyr, Thor and Tyr survived. Svein finished with 64 HP, 2,359 satiety and 3,780 coins. Reloading slot 27 preserved the completed Gungnir delivery, Gjall and 27 ticks of Time Stop. Waiting one turn produced no second outcome.

1. Buy a shield and Grey Cloak for 300 each. Sell the starting soul ring for 5,000 on turn 144, giving up its use for Hela. Buy Immunity for 1,620 on 170. Spot Oldman on 568, meet him on 572 and return for DemonBane on 624 after 14 melee attacks.
2. Use the known Temple hole, sacrifice the three captives and collect Gungnir on 1,494. Climb back to the surface on 1,824. Pick up Skidbladnir on 1,923. Kill a Fire Dragon in Nidavellir on 2,042 and eat it three turns later. Heat resistance rises from zero to one and satiety from 406 to 490. Eat a Strange Herb at Vid River on 2,064 to reach 2,999 satiety. Give Gungnir to Odin on 2,272.
3. Use the fortress supplies. Seven blessed Strength potions raise Strength from 18 to 39. Recall on 2,389, drink Phasing on 2,615 and read blessed Time Stop for 115 turns on 2,616. Kill Aspenth with DemonBane on 2,655, take Gjall afloat on 2,657 and sound it in the village on 2,660. Skip Mimming.

On an earlier route a werewolf transformation left the spear on the Deep Caves floor on 1,422. Another dragon kill left no reachable corpse. A longer attempt stalled while shopping for Mead. These are route observations. The winning driver allowed longer fights, chose a different dragon and went straight for Gjall.

The private driver used sight and memory for Oldman. It still used a selected world, timing and targets, scripted purchases, dialogue and sacrifices, and hidden knowledge of terrain, the Temple hole, stock, traps, loot and actors. No wishes, supplied resources, staged transfers or checkpoint restarts were used in either winning replay. An unassisted victory remains open.

### Wave 31 • combat and mixed quest choices

**Hill Giant Crush.** [FOE-09 and FOE-10](strategy-guide-tests.md) give a Viking both potions, save at 1 HP and reload. Direct Crush leaves Second Life intact. After the timer expires the next hit spends Second Life and another kills. Waiting next to the giant produces a real Crush with 111 ticks left. Protection falls to 110 without spending Second Life. Removing protection first costs the extra life. A separate protected control still took 25 damage from Hatchetfish Teeth and one from fever. The blocked skill skips its damage roll, which can change later seeded outcomes.

**One spear in both orders.** [GOD-14 and GOD-15](strategy-guide-tests.md) use the original Temple captives. Freeing Agnar immediately summons Vidur. Kill him, pick up Gungnir on turn 20 and sacrifice Ketill and Haddingr. Odin takes the spear once on 149. Sacrifice both before freeing Agnar and the pickup and delivery occur on 99 and 100. Both journals stay complete after reload. Entry positions, fight preparation and the visit to Odin are staged. The [Java probes](fixtures/ab/README.txt) use a fixed captive order, release the first or last and invoke Vidur’s death after all three decisions. Both engines drop one spear. Five generic hand-in messages now name the recipient. Hela keeps her own dialogue.

**The soul ring.** [GOD-01 and GOD-16](guide-cases.md) use direct melee and staged proximity. Taking the ring off before a second kill preserves Thokk. Leaving it on until after the kill traps the rat instead. Reload with either ring in the pack and wait one protected turn beside Hela. Only Thokk’s soul frees Balder. The rat soul, refusal and unfinished journal survive reload.

**Curing and Reflect.** A focused run exposed an intermittent [CURE-05](guide-cases.md) failure. Seed 41 reproduced full healing from 3 to 30 HP. The test now verifies the saved roll and stages the same wound after reload for the Rejuvenation check. Healing is unchanged. [SPELL-05](strategy-guide-tests.md) spends 11 MP on Reflect. Two successive Fire rays still hit the caster. The intended spell behavior remains open under #91.

**Full integration.** All 284 engine tests, 19 scenarios, ten SDL routes and 114 linked guide methods passed. Java v0.11 passed 113 checks including 14 known differences. Fuzz passed 1,000 sequences at seed 15 and 100 at 10031. The [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92) equipment and Recall failures did not recur.

### Wave 32 • Svein spots the Temple entrance and returns with Gungnir

**Food sets the search budget.** From the same generated Viking start and seed 69, Svein found the Temple hole on turn 1,981, took the spear and reached Mimer’s Realm with 72 HP and just 26 satiety. He starved on the way to the ship. Two other search patterns ran out of food before finding the hole. On the winning route a 58-turn forest detour for a Strange Herb raised satiety from 1,566 to 2,999 on turn 685. Svein reached Deep Caves on 1,304, found Phasing on 1,382 and avoided a visible swordsman. He saw the hole at (5,9) from (7,11) on turn 1,859 with 1,825 satiety. The search used explored tiles and favored the south. It no longer read the hole from the gate list.

**One delivery.** Svein entered the Temple with 4 HP, sacrificed all three captives, picked up Gungnir on 1,971 and surfaced on 2,190. He recovered Skidbladnir from an Orc on 2,292, ate a Fire Dragon and a second herb, and delivered the spear on 2,633. Seven blessed Strength potions raised Strength from 18 to 31. Phasing and blessed Time Stop helped Svein reach Aspenth and take Gjall. He sounded it on 2,982 and won on 3,026 with 70 HP, 2,407 satiety and 3,780 coins. Odin fell. Four defenders survived and all five attackers died.

**Assistance.** The turn-zero run used no wishes, supplied resources or checkpoint restarts. It still used a selected start, scripted travel, encounters and timing, whole-field combat, known herbs, shop and fortress stock, hidden terrain, traps and climb gates, and a selected dragon. The approach still used the ship’s original location.

**Finding the missing ship.** The first winning driver read the carrier’s inventory. The independent replay matched its log and all 108 save components. A search using only current sight first stalled at an unreachable Gorm. Scouting the shoreline recovered the ship seven turns later but left no reachable dragon corpse after combat. With remembered terrain, Svein stepped west on turn 2,286, saw the Orc on 2,287, struck on 2,289 and saw the ship on the ground on 2,290. That run used no carrier inventory lookup and matched all 108 original save components through victory. Reloading the victory retained Gjall, completed Gungnir and 15 ticks of Time Stop. Another turn produced no second outcome.

**Six staged hand-ins.** [GOD-18](strategy-guide-tests.md) packs the ring holding Thokk, hammer, arm, sword, spear and horn together. The supplied gifts stay hidden from recipients and the journal through a wait and reload. Unpack one for free and wait to deliver it. Gjall transfers on turn 12 versus 6 with loose gifts. With staged travel and protection the two battles end in victory on turns 27 and 25. The [Java comparison](fixtures/ab/README.txt) also checks Odin’s response to the same earned spear inside and outside a bag.

**Spell decisions.** [SPELL-04 through SPELL-08](strategy-guide-tests.md) measure costs and observed effects. [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91) still needs detection range and duration for Infravision, eligible attacks and duration for Reflect, terrain and occupancy rules for Entomb, and the trigger, equipment restrictions and HP gain for Draw Life. The Temple test uses circular sight across reload. The directional test host initially showed no Guardians on reload until view refresh. Menu eligibility remains separate.

**Startup failure.** Holding the private game database open exclusively reproduced the secondary layer-count exception in [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92). A required read failure now stops construction with the database error, clears the failed game’s registrations and lets the prior world release its own database. Starting a translated world after releasing the handle works. The cause of the earlier intermittent failures remains unknown.

**Full integration.** All 289 engine tests, 19 scenarios, ten SDL routes and 118 linked guide methods passed. Java v0.11 passed 113 comparisons including 14 known differences. Fuzz passed 1,000 sequences at seed 15 and 100 at seed 10032.

### Wave 33 • Svein buys from local offers and spots the forest herb

**Shop timing mattered.** On the same turn-zero start with seed 69, the driver read offers only inside each trader’s shop. It followed the inventory window’s identification and pricing rules headlessly. Haki sold a shield for 300 on turn 24. Runnbjo sold the Grey Cloak for 300 on 142, paid 5,000 for the soul ring on 144 and sold Immunity for 1,620 on 170. Waiting inside the shop for 240 actions failed to produce the cloak. Buying Immunity on 144 instead changed the subsequent route and Svein died in the Deep Caves after turn 1,671.

**Food and victory.** Svein returned to the forest field he had crossed on turn 325. He saw the herb from (72,16) on 653 and ate it on 685. The 58-turn detour raised satiety from 1,566 to 2,999. He sighted the Temple hole on 1,859, recovered the ship on 2,292, delivered Gungnir on 2,633, sounded Gjall on 2,982 and won on 3,026. He had 70 HP, 2,407 satiety and 3,780 coins. Odin fell. Reloading slot 27 retained Gjall and completed Gungnir. The next turn produced no further outcome. All 108 save components matched the earlier local-offer replay in this wave. Only 38 matched Wave 32.

**Assistance.** The driver used no wishes, supplied resources or checkpoint restarts. It still used a selected hero and seed, known shop locations, the previous shopping itinerary and timing, hidden terrain, traps and actors, fortress stock, the second herb’s location, the ship’s original location, scripted dialogue, travel and combat. The shop test exercised engine transactions without operating the SDL menu.

**Armory approaches.** [GOD-19 and GOD-20](strategy-guide-tests.md) compare a one-turn map with scouting. The scroll revealed the stairs six turns earlier, but following the same path cost one extra turn. The hero passed Uorik twice while invisible, returned with one arm after reload and died in a separate control after removing the ring beside the guard. LAND-14 checks the three scroll states against Java. LAND-15 checks terrain memory under Confusion in C#.

**Reload and death.** A valid saved facing now restores directional sight without issuing a party order. In the first candidate, an alchemist collected the gear dropped during a transformation test. The corrected build retains the original manual pickup checks. Older saves without a valid facing cannot recover it. A separate [formation defect](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/114) affects repeated wedge orders. Creating a detached forest ghost now preserves its name without crashing. [TRAP-05](strategy-guide-tests.md) checks a new world and the untouched original slot. [#113](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/113) tracks loss of ghost identity on a later world reload.

**Full integration.** The corrected build passed 296 engine tests, 19 scenarios, ten SDL routes and 123 linked guide methods. Java v0.11 passed 116 comparisons including 14 known differences. Fuzz passed 1,000 sequences at seed 15 and 100 at seed 10033.

### Wave 34 • Svein finds both herbs by sight

**Assisted victory on turn 2,978.** From the same turn-zero save on seed 69, Svein spotted the forest herb on 653 and the Temple hole on 1,859. He recovered the ship on 2,292. The driver steered west toward the south bank of Vid River field (3,7), checking visibility on each step. On 2,420 Svein saw a Strange Herb at (59,15) from (60,11). He ate it on 2,426 and satiety rose from 1,344 to 2,999.

Odin accepted Gungnir on 2,598. Blessed Time Stop left 119 ticks on 2,909. DemonBane killed Aspenth on 2,930. Svein took Gjall afloat on 2,932 and sounded it in the village on 2,935. Odin and Tyr fell. Svein finished with 70 HP, 36 Strength, 2,447 satiety and 3,780 coins. A fresh load retained the completed delivery, horn and 50 ticks of Time Stop. The next wait emitted no second outcome.

The driver used no wishes, supplied items or checkpoint restarts. It still knew the river field and search direction, shop locations and schedule, hazards and hidden terrain, fortress stock, ship location and targets. It scripted dialogue, sacrifices, travel and combat. The first replay matched 72 of Wave 33’s 108 save components.

**Final battle timing.** [GOD-21 and GOD-22](strategy-guide-tests.md) check five staged battles through reload. From the village, both personal use and delivery start combat immediately. On Vigrid, Time Stop delays the first damage until expiry. At this revision, waiting in Valhalla stalled the adjacent battle even without the scroll. Wave 37 fixed the stall. See [#115](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/115).

**Ghosts and escorts.** [TRAP-06 and TRAP-07](strategy-guide-tests.md) verify identity through reload, list changes, death and malformed lists. [RGT 1.25 and RGL 1.1](test-harness.txt) apply to ghost worlds and populated lists. An independent probe retained the ghost through lycanthropy, a delivery after Odin’s death and Bifrost collapse. The first southeast wedge order now sends the guard to (33,9), as does the repeated order. The test checks all eight wedge directions, a chain after reload and no free movement. A separate four-member probe checked all 32 formation and direction combinations.

**Smithy credit [#116](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/116).** The first SDL shops run saved both doors open on turn 39 with the IronShield equipped and 300 coins outstanding. The smith had stepped west. In a separate test, reloading the same unpaid pack purchase and equipping the shield with seed 0 kept the smith still and both doors closed. Seed 7 moved him east and opened both. The debt stayed at 300. A direct trader step west also reopened both doors. Payment with the shield in the pack cleared the debt and opened both doors. Wave 38 revisits these same steps after the credit rule changed.

**Integration.** The tested build replayed the river route with an identical log and 108 of 108 matching save components. All 301 engine tests, 19 scenarios, 127 linked guide methods and 117 Java v0.11 comparisons passed, including 14 known differences. Fuzz passed 1,000 sequences at seed 15 and 100 at seed 10034. Nine of ten SDL routes passed initially. The same build passed all ten on a GUI-only rerun. The intermittent smithy check remains open.

### Wave 35 • finding fortress supplies by sight

**One turn changed the outcome.** On seed 69, Svein Yngvaldsson saw the forest herb, Temple hole and river herb on turns 653, 1,859 and 2,420. He delivered Gungnir to Odin on 2,598. The driver checked tile visibility before choosing each of 19 fortress pickups. Svein saw Time Stop from (39,12) on 2,640. He collected that scroll, eight Blessing scrolls, two Recall scrolls, one Phasing potion and seven Strength potions. The last sighting was on 2,720.

Blessed Time Stop granted 111 turns on 2,918. Svein killed Aspenth on 2,971 and took Gjall afloat on 2,973. Sounding it in the village on 2,976 without waiting led to defeat on 3,030 with all five defenders dead. Waiting once and sounding it on 2,977 led to **victory on turn 3,031**. Odin, Thor and Freyr survived. Svein had 70 HP, 36 Strength, 2,394 satiety and 3,780 coins. The two logs match through the first 391 lines. This paired observation gives no estimate of the odds. A fresh run on `91ee26f` reproduced the winning log and all 108 save components. Loading slot 27 kept Gjall and the completed Gungnir quest. Turn 3,032 produced no second outcome.

**Assistance.** Both branches started at turn zero without wishes, supplied items or checkpoint restarts. The driver still knows item identities, rooms, search waypoints, shop timing, the ship area, terrain, hazards and occupants. It scripts targets, dialogue, sacrifices, travel and combat. The winning delay was selected after observing defeat. An earlier market experiment on `adab870` returned to two merchants three times each but found no affordable Grey Cloak within 240 actions. The winning run kept the scheduled purchases.

**Recovery and trading.** [TRAP-08 to TRAP-11](strategy-guide-tests.md) cover a replacement hole that previously sent the hero to the destroyed staircase’s destination. In an older save with both exits, the party now reaches the new cave field beside the occupied reverse link. [SHOP-06](strategy-guide-tests.md) separates stationary and moving traders. This run held the smith in place for the SDL equipment purchase and allowed ordinary movement for repayment. Wave 38 removes that restriction.

**Startup.** With a second reader holding the English text file, a cold start could leave the Bifrost message missing. The formatting exception interrupted the turn before the unprotected hero died. Opening the locale files read-only restored the expected death. An exclusive text lock now fails English initialization in the test host. This does not establish the original cause of [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92).

**Integration.** All 309 engine tests, 19 scenarios, 132 linked guide methods and 120 Java v0.11 comparisons passed, including 14 known differences. Seed 15 passed 1,000 sequences and seed 10035 passed 100. The first run passed nine of ten SDL routes. Midgard failed at X11 window focus before gameplay. All ten passed on the same source in a GUI-only rerun. A separate launch showed the first visible window being destroyed and replaced before menu readiness. See [#118](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/118).

### Wave 36 • buying after the stock changes

**Svein delivered Gungnir on turn 2,799.** From the same generated Viking start and seed 69, the driver watched the merchant’s shop from (51,9). It compared descriptions at the same visible tiles, ignoring a temporary loss of sight. On turn 137 a Grey Cloak replaced a ring of agility at (56,10). Svein entered and paid 300 on 138. He sold the soul ring for 5,000 on 140. After four other goods changed on 338, he returned and bought Immunity for 1,620 on 339. Only the local offer list revealed that ring. Both scheduled shopping legs were disabled.

The forest herb came into view on 797 and the Temple hole on 1,955. Carrying Gungnir, Svein drank cave loot to phase past Jacchus on 2,154 and reached Midgard on 2,329. The first ship search failed. A diagnostic located Skidbladnir on an Orc. With access to hidden inventories, a fresh run recovered the ship on 2,450 and spotted the river herb on 2,588. Loading the delivery in a separate process confirmed Odin alive, one spear in his inventory, none on Svein, the completed quest and the collapsed bridge.

**Final battle.** After sighting 19 fortress supplies, Svein requested passage to reach the vortex, killed Aspenth on 3,139 and took Gjall on 3,141. On `170b4bb`, waiting one or two turns before sounding the horn led to defeat on 3,181 and 3,182. Crossing to the eastern village and sounding it on 3,192 led to defeat on 3,229. Svein survived all three. On `e14e452`, sounding Gjall immediately on 3,144 led to defeat on 3,180 with 69 HP left. The two runs from the same village tile with zero and one turn of delay matched for all 573 log lines before sounding the horn and 99 of 105 save components, including all three delivery files. Both deliveries passed fresh process checks.

**Assistance.** No wishes, supplied kit or checkpoint restarts in these fresh runs. They still use the selected world, known shop and room locations, item types, terrain, hazards, creature and carrier lookups, scripted dialogue, sacrifices, travel and combat. The old scheduled shopping control on `170b4bb` matched the earlier victory on 3,031 and all 108 save components.

**Saves and targeting.** [FORM-12 to FORM-17](strategy-guide-tests.md) reproduce a lost bag inventory, an unspent scroll, stale body and party records and selection changes after reload. Ordinary switches now move the target’s actual gear. Combining the scroll and a Transformation potion could write an unreadable save. The second use is refused when the potion record cannot represent the result. It costs a turn and preserves the item. The two-way exchange and restoration rules remain open in [#119](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/119).

**Integration.** The first run at `e14e452` passed all 315 engine tests, 19 scenarios, ten SDL routes, 138 linked guide methods and 126 Java v0.11 checks including 18 known differences. Seed 15 passed 1,000 sequences and seed 10036 passed 100. The [SDL driver](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/118) now waits for the current launch’s menu before focusing its visible window. Five driver regressions and both Midgard volume checks passed.

### Wave 37 • finding Skidbladnir by sight

**Svein delivered Gungnir on turn 2,771.** After the same observed purchases as Wave 36, Svein reached the Slaeter Sea search waypoint on turn 2,427. The scout explored remembered shore, skipped an unreachable Cockatrice and saw an Orc from (24,4) on 2,434. The Orc died on 2,438, revealing Skidbladnir at (26,0). Svein picked it up on 2,440. A separate reload after delivery found the sole spear with Odin, the bridge down, 69 HP, 2,827 satiety and 3,780 coins.

**Three defeats.** Svein collected Gjall afloat on 3,137. Sounding it on 3,140, 3,141 or 3,142 led to defeat on 3,178, 3,179 or 3,180. All five gods died. Fenrir survived, as did Svein with 69 HP. The two-wait launcher failed while recording metadata after the game saved the defeat. A fresh replay at `7c3cb67` reproduced the defeat and matched all 105 save components, including the delivery and final battle. A separate process verified the delivery again.

**Assistance.** Each run started from the selected turn-zero Viking save with seed 69. No wishes, supplied goods or checkpoint restarts. The local search used visible creatures and ground descriptions. The rest still uses known waypoints, terrain, hazards, occupants, item identities and targets, plus scripted trade, sacrifices, dialogue, navigation and combat. No unassisted win.

**Mechanics.** [GOD-23, TRAP-12 to TRAP-21 and ITEM-06](strategy-guide-tests.md) cover the Valhalla battle fix, Tunneling and party travel, and six staged Nymph encounters. Time Stop pauses the battle only on Vigrid. Vertical wand use works in both directions. Wave 38 adds multi-turn pick work under [#117](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/117). [SDL checks](test-harness.txt) found a conflict in the default travel bindings. Nymphs attacked without stealing anything.

**Integration.** At `7c3cb67`, all 327 engine tests, 19 scenarios, ten SDL routes and 150 linked guide methods passed. The 128 Java v0.11 checks include 19 known differences. Both engines require unpacking a bagged rope to climb. Seed 15 passed 1,000 sequences and seed 10037 passed 100.

### Two deliveries and a victory without wishes in Wave 38

**Svein won on turn 3,503.** The seed 69 Viking found Skidbladnir on 2,440 and gave Odin Gungnir on 2,771. In Gods Fortress he collected three Phasing potions, two Time Stop scrolls, two Recalls and 16 Traveling scrolls. He blessed both Time Stops and raised Strength to 40. He spent one Phasing to reach the village Alchemist through a wall and bought Mead for 60 coins on 3,008.

**Getting back to Freyr.** Svein used Phasing, Time Stop and DemonBane against Aspenth and Gymir. He took Gjall afloat on 3,304 and Mimming on 3,397. With Bifrost gone, he drank Mead and read Traveling while confused. Stop at the seventh read on this route. It landed in Gods Fortress on 3,405. An earlier attempt kept reading and froze in Niflheim. Svein descended to Valhalla on 3,424 and waited out Time Stop so Freyr could act. Freyr took Mimming on 3,470. A separate reload confirmed both deliveries and a single copy of each weapon.

**The battle.** Recall returned Svein to the village on 3,471. He sounded Gjall on the next turn. All five gods survived and all five attackers died. Svein kept the horn, 78 HP, 2,095 satiety and 3,720 coins. A fresh replay at `a1620c8` matched all 120 save components from `c35ea64`.

**Assistance.** The winning run started from a selected turn-zero save with no wishes, injected supplies, forced transfers or checkpoint restarts. Earlier probes revealed shop access and stock. The script used known terrain, traps, occupants and destinations, called trading directly and chose targets, dialogue and actions. An unassisted victory remains open.

**Mechanics.** [TRAP-22 to TRAP-32, SHOP-04, SHOP-06, SHOP-07 and FOOD-03](strategy-guide-tests.md) cover interrupted pick work, credit and petrification. [SDL](test-harness.txt) resumed both dig directions after Escape and F3. The unpaid smithy stayed shut with normal movement enabled. Headless tests forced the stationary and moving cases. Java reopens both doors on an unpaid step.

**Integration.** At `a1620c8`, 340 engine tests, 19 scenarios, ten SDL routes and 163 linked guide methods passed. The 129 Java v0.11 checks include 20 known differences. Seed 15 passed 1,000 sequences and seed 10038 passed 100.

### Wave 39 • recognizing the return route and finding Freyr

**Svein won on turn 3,514.** On the same seed 69 Viking start, Odin received Gungnir on 2,771. Svein took Mimming on 3,397. While confused he read Traveling until the displayed land name matched an Asgard destination. The seventh read landed in Gods Fortress on 3,405. He recognized the remembered stairs at (40,11) and descended. Waiting at the foot of the stairs had failed to reveal Freyr. This time, after Time Stop ended, Svein searched Valhalla using visible terrain. He saw Freyr at (49,8) from (45,9) on 3,477 and the hand-in was complete. Recall and Gjall followed. All five defenders survived, all attackers died and Svein kept 78 HP, 2,084 satiety and 3,720 coins.

**The shop search was a separate run.** Two sightings of Hedin let Svein choose a visible north wall at (25,7). Phasing into it exposed the interior. He paid 60 for Mead on 3,055, collected Gjall on 3,347 and Mimming on 3,456, then froze in Niflheim on the eighth confused read. Another attempt with an extra Time Stop died in open space on the third read. Searching the Merchant’s offers for up to 620 actions failed to secure Insulation.

**Assistance.** The winning script still used the previous Alchemist approach, the selected start, earlier field and stock knowledge, direct trading, scripted targeting and pathfinding. No wishes, supplied goods, forced transfers or checkpoint restarts. It has yet to combine the observed wall choice with a successful return.

**Mechanics.** [GOD-03, ITEM-07 to ITEM-10, FOOD-04, FOOD-05 and CURE-09](strategy-guide-tests.md) cover Quickening, relocation, blocked destinations and clay after stoning. [SDL](test-harness.txt) showed both warnings and the worn Eye on turn 300. The [Java comparison](fixtures/ab/README.txt) kept both amulets intact through turn 301.

**Integration.** A fresh replay at `45d54fd` matched all 120 save components from `26ce125`. After reload, both deliveries remained complete and waiting to 3,515 produced no second outcome. The combined run passed 348 engine tests, 19 scenarios, ten SDL routes and 171 linked methods. The 130 differential checks include 21 known differences. Fuzz seeds 15 and 10039 passed 1,000 and 100 sequences respectively.

### Wave 40 • buying cold protection after the observed Mead purchase

Svein bought a Ring of Insulation for **1,500 coins on turn 3,669**. This branch resumed the seed 69 Viking on turn 3,075 with Gungnir delivered, Mead in hand and 3,720 coins. A normal approach failed. The first wall choice led into the Alchemist next door. The next attempt checked the building on a visible wall after sighting the Conjurer. One Phasing potion on 3,214 let Svein reach nine local offers two turns later. Insulation was missing. After Phasing expired he revisited through ordinary doors until the shop restocked. A three-charge Restoration wand appeared earlier and went unpurchased.

The ring was equipped on 3,670. A separate reload and wait preserved cold resistance, Mead, the delivery and 2,220 coins. **No victory.** A branch drank the Mead and reached the Armory, Deep Caves and then open space in Gods Fortress. The third confused Traveling read killed the grounded hero before a Niflheim test. On another branch a wider Vid River survey spotted an Ice Sphere on 2,738. Fighting it over water yielded no reachable corpse. Waiting on shore lost sight of it.

These branches used selected checkpoints, restarted random streams, known river waypoints, a building lookup, scripted pathfinding and shop visits, exact offer checks and direct trading. They used no wishes, supplied items, granted abilities or forced landings. Flight is still missing.

**Startup and combat.** Invalid Viking speed previously caused a null reference and an invalid price silently removed Raise Magic. [Required database loading](../project/Database/NWDatabase.cs) now reports the failing entry and preserves the parse error. The original intermittent trigger of [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92) is unknown. [FOE-11, FOE-12 and ITEM-11 to ITEM-13](strategy-guide-tests.md) cover Ruxicon contact, armor enchantment and the two black gem paths. Wave 41 fixes the thrown effect error. Life transfer remains open.

**Six fresh SDL starts.** Each hero paid for village armor, wore it and passed the reload check. The Woodsman, Blacksmith and Viking earned DemonBane with 22, 52 and 107 XP respectively. The Sage met Oldman but an archer killed him after turn 258. The Alchemist exhausted 50 waits for a path on turn 54. These optional branches used seed 69, the known location of Oldman, stock inspection and direct trade. No equipment was supplied.

The Conjurer paid 300 for a shield and used a starting scroll to raise armor from 5 to 13 to 20. In the following 180 actions no arrow stack had a seller. Loose stacks ranged from one to eight. Lowering the minimum from 12 to six did not help. In a private trial with a 600-action limit and the original minimum, 17 arrows appeared at the smithy on turn 279. On 280 the Conjurer bought them for 163 and a longbow for 180, leaving 357. He met Oldman on 338 and fired all 17 arrows at Weird Fume on turns 636–652. The foe still had 4 HP and no arrows were reachable on 653. Wave 41 extends the search for restocks.

**Famine on this Conjurer (G13).** A separate branch used the hidden identity of a normal unidentified starting ring. Wear on turn 3 and removal on 8 cost one turn each. Hunger increased by 11 per worn turn instead of one, including after reload on 5. The two branches started at 2,250 satiety and reloaded on 10 at 2,190 and 2,240. Maximum HP stayed at 20. Current HP differed in an unseeded pair but stayed at 20 in both seed 69 runs. Wave 41 adds matched controls for Draining and Ashes.

**Integration.** A new replay at `1dfa9c5` matched all six purchase checkpoint components and all three reload components byte for byte. The combined run passed 354 engine tests, 19 scenarios, ten SDL routes and 175 linked guide methods. The 131 Java comparisons include 21 known differences. Fuzz seeds 15 and 10040 passed 1,000 and 100 sequences respectively. The optional forest branches and thrown gem probes ran separately.

### Wave 41 • returning to Gods Fortress

From the Insulation purchase in slot 70, Svein drank Mead and read Traveling while confused. He reached Valhalla on turn 3,673 and took the stairs to Gods Fortress on 3,716. Five Knowledge scrolls taught Spellcasting, Crossbow, Hand-to-Hand, Fire Vision and Embalming. A survey of 24 storeroom tiles found no more scrolls. After reloading slot 81 and waiting to turn 3,789, he retained 69 HP, Insulation and the Gungnir delivery. He still lacked flight. This assisted route used a selected seed, a checkpoint with restarted random stream, known waypoints and scripted actions. No wishes, supplied gear, selected destinations or forced lessons were used. Niflheim and victory remain open.

**Two village replays.** The Conjurer bought 17 arrows and a bow on turn 280. Three Ice shots on turns 761–763 finished Weird Fume. The Conjurer returned to Oldman on turn 784 with 71 XP and the Alchemist on 390 with 10 XP. Both retained DemonBane through reload.

**Guide results.** [ITEM-13 through ITEM-15 and SHOP-08](strategy-guide-tests.md) cover thrown black gems, hunger, health, loose armor and a shield bought on credit. The black gem fix prevents another targeting prompt or a caught exception on impact. The intended life transfer, torso armor enchantment and Draining remain open under #122, #124 and #125.

**Integration at `db9584c`.** The first run stopped with SDL startup errors. A fresh private run on the same source passed 359 engine tests, 19 scenarios, ten SDL routes and 180 linked guide methods. The 134 Java comparisons include 21 known differences. Fuzz seeds 15 and 10041 passed 1,000 and 100 sequences respectively. The successful rerun leaves the earlier startup errors unexplained.

### Wave 42 • flying to the Crossroads and surviving Niflheim

From the fortress stairs on turn 3,716, Svein picked up and read five sighted Knowledge scrolls. The fifth taught Levitation on 3,742. He stepped into open space on 3,752 with the paid Insulation ring still equipped. He found Blessing, used it on a carried Traveling scroll and read that scroll on 3,762. At the Crossroads he walked the disks and stepped onto the exposed cold color. He landed in Niflheim at (22,14) in field (2,1) on 3,779. Three waits, a fresh load and three more waits left him at 69 HP on 3,785. Levitation, cold resistance and the Gungnir delivery persisted. Time Stop was inactive.

**Assists and limits.** The route used the selected Viking world, Wave 41 slot 78, a selected random restart at seed 72, scripted actions, known waypoints and signs of visible items. Ten timing variants at seed 69 and restarts at 70 and 71 failed to teach Levitation. A separate restart from the flying checkpoint reached Gioll instead, where Harbard blocked the stairs. The successful branch used no wishes, supplied items, forced lessons, direct transfers or debug protection. It ends before a return journey or victory.

**Engine checks.** A lethal hit from Draining used to trigger the same ring twice when consuming Second Life. [ITEM-20 and ITEM-21](strategy-guide-tests.md) check the rescue, a second real ring and a separate timer on death. [G15](guide-coverage.md) found a fresh reload can prevent a fatal cave collapse and disable the Disruption horn ([#126](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/126)). Required database loading rejects duplicate hero and potion IDs. These in-memory collisions reproduce a startup failure and a silent item loss. The original intermittent [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92) remains unexplained.

**Slot-switch probe.** Save slot 9 immediately before using the horn and slot 8 after it. Loading slot 9 in the same engine retained the later three-tick countdown and killed the Viking. Opening slot 9 in a fresh engine left him alive after three waits. This separate reproduction of #126 failed the same survival assertion on both `743bee4` and `e8ce87f`.

**Integration at `e8ce87f`.** The candidate matched both route logs and all 21 saved components. All 366 engine tests, 19 scenarios and 185 guide methods passed. The 136 Java comparisons included 21 known differences. Fuzz passed 1,000 sequences on seed 15 and 100 on 10042. All ten SDL jobs initially failed during screen creation. An isolated Xvfb probe could not bind local sockets in the sandbox. The same probe and all ten SDL routes passed outside it on the same source, including both volume checks.

### Wave 43 • returning from Niflheim

Svein spent his earned Recall on turn 3,786. At seed 69 he arrived inside the Merchant’s shop at (55,9). One normal Traveling scroll put him outside at (59,11). A fresh load and an ordinary step east on 3,788 left him at 69 HP with 2,220 coins, Levitation, Insulation, a Phasing potion and two blessed Time Stops. Odin was alive and still had Gungnir. At seed 72 and on three independent default random streams, Recall landed outdoors and saved the Traveling scroll.

**Route limits.** The selected Viking checkpoint, scripted actions and exact item names remain assists. The seeded runs restart the random stream. No wishes, forced destinations or supplied gear were needed for the return. A separate walk using map and actor knowledge reached Gioll River on 4,017 with 69 HP. Harbard still guarded the stairs. No fight, descent or victory was attempted there.

**Save and equipment checks.** [ITEM-19 and ITEM-23 to ITEM-26](strategy-guide-tests.md) verify the Disruption countdown, chamber ownership and slot switching in [RGT 1.27](test-harness.txt). A generated Sage world exposed a passage door one tile outside its room. Door coordinates now use the owning map’s bounds. FOOD-07 and FOOD-08 verify movement after a Relocation ring frees a trapped hero. At that revision a separate [water trap bug](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/127) interrupts the first flood tick at an empty tile.

**Integration at `9e3a83c`.** The first run at `4f02ae7` rejected the Sage’s off-room door and expected the older terrain revision for a generated ghost world. After the corrections, the same Sage save loaded without a byte changing. Three return replays matched their logs and all 24 saved components. All 374 engine tests, 19 scenarios, 193 guide methods and ten SDL routes passed. The 138 Java comparisons included 21 known differences. Fuzz passed 1,000 sequences at seed 15 and 100 at seed 10043.

### Immediate Traveling on six more starts

A separate private probe used one fresh SDL start per class from the preceding integration run. All six met Oldman. Five earned DemonBane. The Sage died to a bandit before the reward and the Alchemist died to a ranger afterward. The Woodsman found no affordable Traveling within 600 village actions.

| Hero | Traveling source | Confusion source | First landing | Starting cure after reload |
| --- | --- | --- | --- | --- |
| Blacksmith | Paid 258 on turn 502 | Killed and ate a brown bat | Muspelheim (70,9) on turn 608 | Turn 609 |
| Viking | Paid 258 on turn 498 | Killed and ate a brown bat | Crypt (66,5) on turn 671 | Turn 672 |
| Conjurer | Looted a kobold on turn 490 | Bought mead for 60 on turn 922 | Deep Caves (13,4) on turn 924 | Turn 925 |

Each hero read the scroll on the first turn after becoming confused. The driver used seed 69 from turn zero, knowledge of terrain, traps, actors and loot, scripted Russian dialogue, marked shop stock and direct purchases. It supplied no resources or travel. Muspelheim reseeds its terrain changes on arrival. None reached Asgard in this sample.

### Generated Viking from the Crypt to Odin

In repeated private replays from turn zero with seed 69, the Viking read Traveling as soon as he became confused. The driver did not select a departure turn to reach a particular destination. The driver still knew the maps, traps, owners and loot. It scripted dialogue, shop identification, purchases, payment and targeting. No resources, effects, kills or transfers were supplied.

1. Climb out of the Crypt through (44,8) on turn 709. The Phasing potion in Deep Caves (2,2) was missing from (34,7). Track its new owner, a hostile Archmage, and collect the dropped potion at (24,10) on turn 1,058.
2. Walk to the hole at (70,15) in (1,2). Descend to the Temple on turn 1,107. Walk to Ketill, Agnar and Haddingr, using the sacrifice dialogue at each. Only the third produces Gungnir. Pick it up on turn 1,183 and check the quest changes from absent to found.
3. Work through the occupied corridors. Starting Phasing near the entrance in an earlier attempt left the hero short of the Bazaar. Walk to (72,8) first, drink Phasing and pass through the eastern wall. Reload at the Eye shop on turn **1,336 with 61 HP**, 742 coins, the spear and the quest still marked found.
4. Remove and sell the starting soul-trapping ring for 5,000. This gives up the ring for Hela. Buy Ashes, Relocation, Invisibility, Traveling and Blessing for 3,798 in all. Switch from Ashes to Invisibility. Bless Traveling and follow the Crossroads disks to an uncovered black tile. Reach Nidavellir (4,6) on turn 1,381 with 1,944 coins.
5. Walk south. Wear Relocation and wait for a landing near the western edge in (3,7), then remove it and enter (2,7). Repeat to cross the water, remove Relocation and put Ashes back on. One earlier route without Invisibility ended with a crushing attack. Another entered Bifrost without Ashes and burned up.
6. Cross Bifrost to Valhalla on turn 1,569. Walk to Odin. He receives **Gungnir on turn 1,596 with the Viking at 72 HP**. Reload and check the hero is alive, Odin holds the spear, the player no longer has it and the quest is complete. The same delivery turn and HP were reproduced from turn zero.
7. Climb the stairs at (40,11) to Gods Fortress on turn 1,610. Walk to (60,16). The only wishing wand on the floor has three charges. Pick it up on turn 1,651 and verify all three charges after reload. The slot 8 helper expected four charges, so this probe checks against the actual floor value.
8. Spend one charge on a scripted wish for a potion of invulnerability. Walk to (39,16), collect a Recharging scroll and use it on the wand. Reload on turn 1,697 and verify the three charges, the new potion and the completed delivery to Odin.

### Generated Viking victory after two deliveries

The Wave 9 transcript records a private replay from turn zero through Odin and the fortress above. **This was an assisted victory.** The driver used seed 69 in a selected world, map and item knowledge, scripted dialogue, targets and wishes, marked stock and direct trading. It supplied no equipment, effects, kills or travel. The starting soul-trapping ring was sold. The original world and checkpoints were lost on reboot. The reconstructed driver compiled, but seed 69 alone cannot regenerate that world. The following turns are historical observations outside the integration suite.

1. Collect Recall, Time Stop, Blessing, Traveling, Recharging and Phasing in the fortress. Bless Time Stop and as many Strength potions as the scrolls allow. Drinking the potions took strength from 18 to 65. Recall without a marker reached the village on turn 1,896. Drink the wished protection potion and follow the vortex in field (4,4) to (5,7), stopping time before entry.
2. Eat a ration on arrival. An earlier attempt lost control to hunger. Two Traveling scrolls brought the Viking to (8,2). Walk to (26,6) and collect Skidbladnir on turn 2,114. Renew protection, remove Invisibility and head north. Phase, descend into Mimer's Well, launch and wait for Phasing to expire. Kill Aspenth with DemonBane on turn 2,238. Pick up Gjall on turn 2,240 and reload afloat.
3. Surface with the horn unused. Bifrost has collapsed. Wish for food, walk to (64,11) in field (5,5), wish for Phasing and cross the castle wall. Wait on the floor until solid, kill Gymir and take Mimming on turn 2,341. Recharge the wand when empty. Wish for music and a glass ocarina, drink the potion and play for previously visited Valhalla. Freyr received Mimming on turn 2,362.
4. Play the ocarina again for the village. Sound Gjall personally on turn 2,364, save, reload and wait. **Victory came on turn 2,396 with 82 HP, 1,944 coins and no wishes left.** The reload check required all five attackers destroyed and the hero still holding Gjall. Waiting to turn 2,397 gave no second outcome. Only Gungnir and Mimming were delivered.

Sounding Gjall afloat immediately after the first delivery led to defeat. After both deliveries, one attempt in Valhalla ended in death and another had no result within 100 turns. The attempts differ in timing and actions, so the village alone cannot explain the win.

The separate SDL trial stopped the driver at the village Sage shop on turn 498. It recorded a drag into inventory, a save, relaunch, payment click and second save. The transcript ends before the paid save was verified in the driver. To repeat this experiment, match all three pre-trade files before joining the paid save. Confirm ownership of one identified Traveling scroll, zero debt and the same turn. The direct purchase cost 258, leaving 742 with the buyer and 23,467 with the seller. Recompute balances for a new world.

### Fresh Viking purchase after the reboot

Two new turn-zero saves tested the reconstructed approach on seed 69. One Viking met Oldman on turn 78 and died to a womera after turn 96. The second returned to Oldman on turn 255, earned DemonBane, defeated a kobold and took Traveling on turn 308. The nearest brown bat survived the 220-action pursuit limit. Replaying from turn zero and heading for the village alchemist instead reached the counter on turn 515 with 38 HP. No shop purchase was needed for the sword or scroll.

* The headless driver marked the mead identified and bought it for 60. Drink it, then read Traveling while confused. This reached Vid River (1,2) at (3,15) on turn 517. Reload, drink the starting cure and reload again. The Viking had 39 HP and 940 coins on turn 518.
* A private SDL session started from the same three pre-purchase files, with the mead still unidentified. Drag mead into the pack and save on credit. Relaunch, load and pay, then save and relaunch again. Engine loads confirmed one identified mead, stock removed, debt 60 then zero, buyer 1,000 to 940 and merchant 21,882 to 21,942. Drinking the mead on turn 516 left a vial, confusion and the scroll. The next save dialog timed out after reading Traveling. The SDL destination and survival remain unknown.

### Fresh Viking from the mead counter to a working wish

Two new SDL branches spent the looted scroll on turn 517. The earlier timeout remains unresolved. The game can show an arrival picture until the next keypress. Take a screenshot before saving, dismiss the picture with Space if present and check the land and HP. Reloading does not preserve the random stream.

* From the paid save, drink mead and read Traveling. Dismiss the Muspelheim picture. Save at (27,16) with 38 HP. Drink the starting cure, save, relaunch and step east on turn 519 with 39 HP. The only field had no gates or floor items. The Viking had no apparent way back in the pack. No return was demonstrated.
* From the post-drink save the message said nothing happened. The Viking stayed at village (35,9) and lost the scroll. Cure on turn 518. Both branches retained DemonBane, 940 coins and two empty vials after curing.

Continue the village branch using the engine for navigation and combat and SDL for trading, aiming and wishing. The driver knows hidden terrain, actors and unidentified loot. It scripts Oldman’s dialogue, restarts seed 69 at selected checkpoints and chooses a surviving branch. No items, money, identification flags, effects, kills or map transfers were supplied. The first SDL leg ends with Bifrost intact and no deliveries.

1. Reach the conjurer and remove the soul ring. SDL refuses Ashes at 940 coins. Sell the ring containing the kobold for 5,000, giving up the starting ring for Hela. Buy Ashes for 1,560 and wear it on turn 534. Buy a fire wand for 2,046. Save on credit and relaunch before each payment. Fresh loads confirm zero debt, 2,334 coins, one heat resistance and all 12 charges from the shop floor. Compare the empty starting wands in [#97](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/97).
2. Walk to forest (2,3) at (15,0). Right-click the wand, then click the adjacent southern tree. The charge count drops to 11. Walk onto the cleared tile on turn 552. Reload confirms the eastern tree remains. In controls, Escape spends the turn and charge without burning the tree. Keypad 2 against the tree spends another turn and leaves the direction prompt pending. A later mouse click still fires.
3. Return to the village, wait for restocking and walk to the alchemist. Buy two Phasing potions through SDL for 2,160 on turn 914. In a western detour at forest (2,4) tile (1,7), the mountain to the west still blocks the Viking while Phasing is active. After reload the Viking can enter the tree at (1,5) via (2,6) while Phasing.
4. Resume the paid save with both potions. Walk east to the stairs at (69,11) in (4,4) and descend. Reload in the caves at (69,6) in (1,2) on turn 1,103. Collect Recharging on turn 1,110. Drink Phasing, cross into (2,2) and follow the orc that takes the two-charge wishing wand from (10,6). Recover that same wand at (4,5) on turn 1,128. Its charges survive reload.
5. In SDL use the unidentified wand and type `potion of invulnerability`. Relaunch with the potion and one charge. Read Recharging and select the wishing wand. Relaunch on **turn 1,130 with 39 HP, 174 coins, two wishes and 11 fire charges**. The scroll is gone. One Phasing potion and the unused protection potion remain. Bifrost is intact.

### Fresh Viking from the cave wish to two deliveries

**Victory on turn 2,699** with 74 HP, 174 coins, 22 turns of protection and no wishes left. Two engine replays ran from the turn 1,130 SDL save with seed 69 and no intervening loads. One saved after picking up Mimming. The other saved only after victory. The driver used hidden map, trap, creature and item information, scripted dialogue, wishes and target responses. Earlier legs used selected checkpoints. No equipment, money, kills, identification or map transfers were granted. The old world retains zero-count cave loot. This is an assisted result.

1. Recover Traveling from a Homunculus on turn 1,176 and Recharging from a Bandit on turn 1,244 in caves (2,1). Restore a third wish. In an alternate attempt the vortex at (30,9) led to Slaeter’s Sea at (45,6). A normal Traveling read after reload landed at (57,9). Neither landing offered a walk to the ship.
2. Instead take the stairs in caves (0,0) at (10,16) and the hole in Deep Caves (1,2) at (68,10). Collect the rope and resolve the three sacrifices. Take Gungnir on turn 1,756 and climb out. Wish for Blessing, Relocation and Invisibility. Bless Traveling, take the black Crossroads exit to Nidavellir and cross the Vid River with Relocation. Wear Ashes across Bifrost. The bridge falls. Odin receives Gungnir on turn 1,973.
3. In Gods Fortress, eat before gathering supplies. Bless and drink 16 Strength potions to go from 18 to 66. Bless the original Invulnerability potion and Time Stop. Take Wishing and Displacement, recharge twice and wish for three rations. Recall to the village. Walk invisible to the forest vortex at (4,4), tile (48,16). Stop time and enter. From (7,5) walk to Skidbladnir at (26,6) by turn 2,428 without spending Traveling at sea.
4. At Mimer’s Well drink Invulnerability on turn 2,522 for 199 turns. Use Phasing, dive, launch and fight when solid. DemonBane kills Aspenth on turn 2,547. Take Gjall on turn 2,549 and surface. Keep the horn.
5. In Jotenheim use Phasing to approach Gymir. Killing him in place left Mimming inside a mountain at (37,10). Spend one Displacement charge first, moving him to (61,6). Fight after Phasing ends and take the sword at (64,5) on turn 2,660. Spend the last two wishes on Music and a glass ocarina. Drink, play for Valhalla and deliver to Freyr on turn 2,667. Play for the village, eat and sound Gjall personally on turn 2,670. Reload after victory and verify both gifts, the horn and five destroyed attackers. Waiting one turn produces no second outcome.

With just Gungnir delivered, a checkpoint route won on turn 2,422 and a continuous cave replay lost on turn 2,588. Timing and random draws also differed. These runs establish no minimum number of deliveries.

### Generated Sage victory with one random stream

A private replay began at the Sage's original turn-zero SDL save and kept engine seed 69 through the final battle, including reloads. No gear, charges, transfers, wealth, stats, effects, kills or identification flags were supplied. **This is still assisted.** The driver knows the map, traps, loot, item identities and actors. It uses selected delays, scripted prompts and dialogue, and direct shop calls. This single world is outside the integration gate.

1. Earn DemonBane on turn 329, replace the sai, kill the kobold on turn 387 and collect Traveling. Follow the brown bat into (3,3), kill it on turn 429 and eat the body. Wait 24 turns, read the scroll and reach Valhalla at (35,4) on turn 457. Use the starting cure. Climb to Gods Fortress and take three five-charge wishing wands.
2. Read Transport on turn 537. Walk to (10,6) in the Bazaar. Sell Enchantment for 3,750, buy the only Eye for 1,200 and settle the debt. Keep the starting grey cloak for invisibility. Wish for four Eyes and two protection potions. Bless Traveling and cross to the halls. Fill the pits by turn 741. Wish for music and a glass ocarina, return to Valhalla and deliver Mjollnir on turn 759.
3. Return to the fortress. Bless and drink 15 Strength potions to reach 49 from 12. Take a three-charge wand, phasing, nine Traveling scrolls and Time Stop. Bless Time Stop and read Recall. After two protection doses, wait twice in the village, then walk to the vortex at (7,5) in (4,4). Stop time just before entering. From (59,4) in (5,7), the second Traveling lands at (25,2). Walk to Skidbladnir and pick it up on turn 1,193.
4. Renew protection and walk north to the well. Phase, descend, launch, wait for Phase to expire and try the ordinary sai before DemonBane. Defeat Aspenth on turn 1,353. Reload afloat, sound Gjall on turn 1,356, reload and surface. All five attackers fell. Victory came once on turn **1,389 with 21 HP**. After a fresh load the Sage held Gjall, five wishes and 3,550 coins. Thor held the hammer and all five attackers remained destroyed. Waiting one more turn did not repeat the result.

An earlier seed change after Oldman yielded victory on turn 1,361. Failed branches exhausted Time Stop or all nine scrolls without reaching the ship. With only 27 strength the Sage died while attempting melee. These are observations across different combat and travel rolls. They do not establish a required strength or a reliable random landing.

### Generated Sage victory through the SDL shop

This follow-up starts at the same original turn-zero save. The headless driver uses seed 69 once and keeps the selected 24 waits after eating the bat. At turn 596 it saves and hands the world to a private SDL session. Open inventory, try to buy the Eye with 1,000 coins, sell Enchantment for 3,750, drag the Eye into the pack and save with 1,200 debt. Relaunch, load, pay and save. Load the paid world back in the headless driver. The original merchant has 20,862, the Sage has 3,550 and the only Eye, and the balance is zero. The earlier direct trade checkpoint also kept its unpaid debt through reload.

* Reach Grynr Halls on turn 629. Wish for Speed and drink it to reach speed 15. Prefer unoccupied trap-free paths, fighting when blocked. Renew protection on turn 854 and fill the last pit by turn 857. Deliver Mjollnir on turn 869.
* Bless and drink the 15 Strength potions to reach 52. Pick up all three remaining wishing wands with two, three and one charges. Recall to the village on turn 1,185. After protection proceed immediately toward the vortex, omitting the old two waits. The third Traveling lands at (27,0) and the Sage collects Skidbladnir on turn 1,305.
* Defeat Aspenth on turn 1,461. Pick up Gjall, reload afloat, sound it personally on turn 1,464, reload again and surface. Victory comes once on turn **1,497** with 21 HP. After another reload the five attackers are Destroyed, the Sage still has Gjall, 3,550 coins and six wishes, and waiting through turn 1,498 does not repeat victory.

This private route replaces the direct trade. It still uses a selected world and travel timing, map and item knowledge, scripted Russian dialogue, targets and wishes. The shop runs in a separate SDL process. No items, wealth, stats, effects, kills, identification flags or map transfers were supplied. Mjollnir was the only delivery. Earlier attempts exceeded the 220-turn pit budget or exhausted nine Traveling scrolls without a path to the ship. The successful route allowed 340 turns in the halls. No reliable random landing or unassisted victory is established.

## Other routes

Wave 24 passed **253 Tier B tests, 19 scenarios, 95 linked guide methods and all ten SDL checks**. The [Java comparison](fixtures/ab/README.txt) passed 101 checks including the same nine known differences. Seven new checks measure Weird Fume growth and attack scores through the missing-eye controls. See [BODY-04](strategy-guide-tests.md) for armor and reload limits. Fuzzing passed 1,000 of 1,000 sequences at seed 15 and 100 of 100 at 10024.

Wave 23 passed **250 Tier B tests, 19 Tier C scenarios, 92 linked guide methods and all ten SDL checks**. The [Java comparison](fixtures/ab/README.txt) passed 94 checks including nine known differences. Both engines granted two red bags, Music and Second Life. [WISH-04](strategy-guide-tests.md) also repeats the packed requests after a C# reload. Fuzzing passed 1,000 of 1,000 sequences at seed 15 and 100 of 100 at 10023.

Wave 22 passed **248 Tier B tests, 19 Tier C scenarios, 91 linked guide methods and all ten SDL checks**. The [Java comparison](fixtures/ab/README.txt) passed 93 checks with nine known differences. Both engines restored sight with normal Curing and required blessed Curing to remove the staged missing-part effects and restore walking. [CURE-07](strategy-guide-tests.md) also checks the cost and a step after reload. Fuzzing passed 1,000 of 1,000 sequences at seed 15 and 100 of 100 at 10022.

Wave 21 passed **241 Tier B tests, 19 Tier C scenarios, 90 linked guide methods and all ten SDL checks**. Both starter kits now have gated [Java comparisons](fixtures/ab/README.txt). All 91 checks passed with nine known differences. Fuzzing passed 1,000 of 1,000 sequences at seed 15 and 100 of 100 at 10021. The route experiments above run separately.

Wave 20 passed **238 Tier B tests, 19 Tier C scenarios and 89 linked guide methods**. All 89 Java comparisons passed, including seven known differences. Fuzzing passed 1,000 of 1,000 sequences at seed 15 and 100 of 100 at 10020. All ten SDL launches failed in the sandbox during SDL2Screen construction. Repeating just the SDL checks in private Xvfb displays outside the sandbox passed 10/10. [FOE-07 and ITEM-05](strategy-guide-tests.md) cover the player throw command and tool enchantment through reload.

Wave 19 passed **235 Tier B tests, 19 Tier C scenarios, 10 SDL routes and 87 linked guide tests**. All 87 Java comparison checks passed with seven known differences. Fuzzing passed 1,000 of 1,000 sequences at seed 15 and 100 of 100 at 10019. The optional scouts above run separately.

Wave 18 passed **233 Tier B tests, 19 Tier C scenarios, 10 SDL routes and 86 linked guide tests** after the Animation potion fix. The Java comparison recorded 86 checks with seven known differences and no failures. Seed 15 passed 1,000/1,000 and seed 10018 passed 100/100 on the final build. The six optional scouting attempts above are separate from the passing suite.

Wave 17 passed **228 Tier B tests, 19 Tier C scenarios and 83 linked guide tests**. Both fuzz batches passed. The combined invocation failed all ten SDL starts in the sandbox before gameplay. The GUI-only retry passed all ten. The subsequent opt-in ration adjustment was checked separately on both Alchemist worlds and the focused route fixtures.

Wave 16 passed **224 Tier B tests, 19 Tier C scenarios and all ten SDL routes**. All 82 linked guide tests passed. Fuzz passed 1,000 sequences at seed 15 and 100 at 10016. Java v0.11 reported 79 checks, zero failures and four known differences. A mixed selection of guide and combat fixtures had failed ten times in the bootstrap helper. A regression now verifies that it replaces a disposed world and reuses a live one. All 22 tests in that selection passed.

Wave 15 passed **221 Tier B tests, 19 Tier C scenarios and all ten SDL routes**. All 80 linked guide methods passed, including [SHOP-04](strategy-guide-tests.md). A wall exit delayed pursuit until the merchant could see the buyer. The 300-coin debt survived either exit and reload. Both buyers paid and kept the shield. Fuzz passed 1,000 sequences at seed 15 and 100 at 10015. The 75 Java v0.11 comparison checks had zero failures and the same three known differences.

Wave 14 passed **215 Tier B tests and 19 Tier C scenarios**. The ten SDL runs failed during screen creation in the sandbox. All ten passed on the GUI-only retry outside it. All 79 linked guide methods passed, including two FireDragon meals with Ashes removed after reload. Fuzz passed 1,000 sequences at seed 15 and 100 at 10014. Java v0.11 reported 74 checks, zero failures and three known differences.

The 2026-12-29 wave 13 rerun after the cave fix passed **212 Tier B tests, 19 Tier C scenarios and all ten SDL routes** using private Xvfb displays. All 78 linked guide methods passed. Seed 15 passed 1,000 sequences and seed 10013 passed 100. The Java comparison reported 71 checks with zero failures, including the two known language differences. Wave 12 had passed 205 Tier B tests, 19 Tier C scenarios and all ten SDL routes.

The first wave 13 integration passed eight of ten SDL routes. Before Sage selection the generation screen stalled at 8/15. Two replays of the Conjurer showed a wild dog killing the hero during wait 68. The mana test now reports death immediately. All ten passed an SDL-only retry. The wave 11 SDL startup and Oldman focus failures remain under [#92](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92). Generated journeys remain separate from the integration gate.

A separate [Deep Caves regression](../project/NWR.Tests/Integration/CaveGenerationTests.cs) isolated a hang with layer seed 555. Field (2,0) had no ground and item placement looped indefinitely. A new generation attempt produced 14 items and 13 creatures there. The first two cave layers now retry up to eight layouts and skip population of any remaining sealed fields. Exhaustion and gate connectivity are unverified. No stack trace links the original SDL stall to this hang.

For [#104](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/104), seed 238 placed 25 creatures on five open tiles and seed 555 placed a Preden outside its field. Random cave placement now searches within bounds for free terrain the creature can enter and skips failed spawns. A private sweep checked 5,126 actors across 12 seeds and three layers. Existing saves and explicit scripted spawns are unchanged.

| Route | Evidence from the local run | Scope |
| --- | --- | --- |
| Midgard SDL | Pass. Save, quit, load, request Trade from the guardsman, remove and restore mace | Fixture slot 8. Checks displayed stats and a response, no purchase |
| Village shop | Pass. The slot 8 Viking paid 300 for an IronShield on turn 38, raised armor from 4 to 8 and earned DemonBane on turn 315 with 167 XP | [VillageShop](../project/NWR.Tests/Integration/VillageShop.cs) checks merchant funds, stock, debt and equipment through reload. Scripted trade |
| SDL shops | Pass. With a red bag open, the slot 8 Viking was refused an Eye before selling Enchantment. Buying one Eye into the bag left a debt of 1,200 coins. After restart and payment the hero held 3,550 and the merchant 12,556. In the smithy the Viking paid 300 and equipped an IronShield for four armor on turn 39 | [ShopScenarios](../project/NWR.Tests/Integration/Scenarios/ShopScenarios.cs) prepares separate visits. Bazaar travel staged and one scripted wish spent on the bag. Actual village walk on seed 69. SDL handles sale, purchase, payment and equipment. Both smithy doors used to remain closed in the paid save. Now they close on credit and reopen on payment |
| Basic audio | Inventory opens silently at volume 0 and produces a signal at 255. Settings survive restart. A separate [local import](sfx-pack.txt) probe decoded Warrior_Move on Viking transfer and Potion_Use when drinking Curing. Both were silent at zero. | SDL disk output with project placeholders. The probe forwarded the selected engine event to the window through a headless host. No third-party recordings, listening or spell coverage |
| Village combat | Pass. Walk west, take damage, kill a rat in melee, earn XP, reload wounded and survive another turn | Seeded ambush in the fixture, debug invulnerability and fury off |
| Oldman and DemonBane | Pass. Walk three field boundaries, fight, meet Oldman with the reward locked, reload, clear the forest and return. Russian SDL dialogue awards one sword. Reload hides the finished topic and preserves one sword | [Seed 69](../project/NWR.Tests/Integration/TravelTests.cs), fixed village save. [Combat driver](../project/NWR.Tests/Integration/FieldPlay.cs) sees the entire field. Turn 78 at first meeting, 264 at return. No teleports, forced kills or extra gear. Short Jint control still stages the encounter |
| Field crossing | Pass. Walk 17 turns in the village, save and reload, step south into the forest, save and reload, return north on turn 19 | [Seeded slot 8](../project/NWR.Tests/Integration/TravelTests.cs). No teleport. Check both fields, tile occupancy, position and survival |
| Quest acquisition | Pass. Capture Thokk, solve the five-pit puzzle, recover Mimming from Gymir and retrieve Gjall from Aspenth, obtain Gungnir by either route and exchange an enchanted anvil for the Dwarven Arm | Separate [controlled encounters](strategy-guide-tests.md) with real rewards for all six. Some travel, materials, equipment, protection and stats supplied |
| Oldman to Thor and Heimdall | Pass. Earn DemonBane, deliver Mjollnir on turn 870, sail for Gjall with zero swimming, reload afloat, deliver to Heimdall on turn 1,802 and win 47 turns later with 67 HP | [Two deliveries in one world](../project/NWR.Tests/Quests/ArtifactRouteTests.cs). Slot 8, scripted decisions and seeded random travel. No staged transfers. The separate personal sounding control supplies swimming, a Runesword, strength and protection |
| Skidbladnir | Pass. Fresh and populated loads preserve sailing until landfall. Reload an embarked guard, sail, disembark and reload on shore. Tree and hostile blockers keep the captain and guard on land. A second launch cannot duplicate the guard. Drop the ship only after landing | [TravelTests](../project/NWR.Tests/Integration/TravelTests.cs) supplies a ship, two water tiles and free recruitment. Scripted direction. Ordinary inventory transfer guards have no SDL drag coverage |
| Anvil and Armory | Pay 12 coins for the village anvil. Enter Nidavellir from the north, pass Uorik, trade with Eitri on turn 108 or 109 and return to the previous field on 171 or 172 with one arm. GOD-06 separately checks payment and the Tyr hand-in | Stage travel to the cave scroll and the field north of Nidavellir. Supply Invisibility, Ethereality and the optional map. GOD-06 stages the stairs and brings Tyr into range |
| Wishing and the five pits | Pass. Wish for invisibility, five Eyes, Quickening and a red bag. Descend the stairs, walk between pits, fight blockers and reload after two Eyes. Fill the last pit on turn 155, pick up Mjollnir and deliver it. Separate checks cover forbidden wishes and empty wands | Stage travel to existing wands, the surface stairs and Thor. The driver sees the entire field and answers the English wish prompt in code |
| Bazaar | Pass. A 1,000-coin hero cannot afford a 1,200-coin Eye. Sell a scroll for 3,750, buy three Eyes and pay 3,600. Reload with all three, 1,150 coins, no debt and the corresponding change in the merchant’s purse | [Existing stock](../project/NWR.Tests/Integration/BazaarTests.cs). Travel to Gods Fortress and the Bazaar staged. No extra money or items |
| Bazaar to Thor | Pass on seed 1. Climb the Asgard stairs, walk across the bridges, collect an enchantment scroll and a wishing wand, read Transport, walk 38 turns to the shop, buy three Eyes and wish for two plus invisibility. Fill the pits on turn 227. Walk to Thor and deliver Mjollnir on turn 232. Reload with 1,150 coins and one charge | Stage travel to the Asgard stairs twice and to the surface stairs. Identify floor stock and answer wishes in code. The [route](../project/NWR.Tests/Quests/QuestAcquisitionTests.cs) uses bridge waypoints to avoid lethal space ([#96](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/96)) |
| Temple SDL | Pass. Release Agnar or sacrifice him. Reload and check for Vidur carrying Gungnir or the spear on the ground. Clicking a resolved dialogue row must be safe | English conversation. Two prior sacrifices and travel supplied in a shared checkpoint |
| Combined deliveries and battle | Pass. Six deliveries in one world. Reload after Gjall, then wait for victory and all five attackers to fall. Separate tests verify the last casualty, defeat and reporting the result only once | [Seed 59](../project/NWR.Tests/Quests/CombinedDeliveryTests.cs). Items, travel and protection supplied. Combat and deaths occur in the simulation |
| Equipment | Pass. Two-handed weapon versus shield, full fingers, cursed removal and restored slots. Compare Ashes on Bifrost and Insulation in Niflheim before and after reload, then remove each ring. Two Ashes rings stack and removal restores the original heat resistance | [Engine tests](../project/NWR.Tests/Combat/EquipmentSlotTests.cs) stage the hazards and verify the fatal message |
| World state | Pass. Sound Gjall personally or through Heimdall. Reload the started battle, check bridge flags, reject a missing event byte and clear previous creature states | [Terrain tests](../project/NWR.Tests/Serialization/WorldStateTests.cs) include old saves. Events require at least RGT 1.22, transformed field NPCs 1.23 and deliveries missing from recipient inventories 1.24 |
| Remedies | Six tests pass. Normal and blessed curing, lethal final ticks, petrification and phase trap escape | Conditions and items supplied. Engine controls only |
| Recall and mana | Pass. Cross-layer replacement, no marker, low MP, Jotenheim, lethal Bazaar, Raise versus Restore Magic, six-MP Illusory Self and 100 waits at zero MP | [Ten engine tests](../project/NWR.Tests/Effects/RecallTests.cs) supply skill and items. Fresh Conjurer SDL covers the empty menu at zero MP, cancellation, a supplied potion and recasting |
| Forced turns | Pass. Reload a hero affected by both paralysis and sleep. Paralysis ends first and sleep ends on the next tick | Tests automatic turns through recovery and return of control |
| Main quest deliveries | All six pass independently. A living hero loses the item, the recipient owns it, and completion survives a fresh engine load. Thor waits for an equipped hammer to be uncursed | Bring each deity nearby and supply the item. Hela uses a ring marked with Thokk and temporary protection during delivery |
| Java v0.11 | [113 checks](fixtures/ab/README.txt) including seven Temple choices, Odin’s response to packed and unpacked Gungnir, two protected Crush comparisons, language files, save headers and C# checks | 14 known differences. Both engines check individual operations. C# covers the full journeys, reloading and world turns. The [typed handler comparison](ab-test-java-vs-cs.txt) bypasses a Java ring parameter cast failure. Blessed IronShield rounding also differs outside the gate. |
| Random sequences | 1,000 short sequences at master seed 15 and 100 more at 10032. Earlier runs covered 100 each at 10020–10031, 10019, 10018, 10017, 10016, 10015, 10014, 10013, 10012, 10011, 10010, 10009 and 10008 and 500 longer sequences at 69 | See [replay instructions](fixtures/fuzz/README.txt) for limits and controls |

The six [delivery tests](../project/NWR.Tests/Quests/QuestValidationTests.cs) cover Gjall → Heimdall, Mjollnir → Thor, DwarvenArm → Tyr, Mimming → Freyr, Gungnir → Odin and the soul-trapping ring containing Thokk → Hela. Each starts from the same saved village. The combined test visits all six original recipients in order from Hela through Thor, Tyr, Freyr and Odin to Heimdall. It checks inventory ownership and the journal after each transfer and after reload. Victory took 25 additional turns in the integration run. The test allows 100. A complete unassisted victory from a new game remains unverified.

[Ranged combat](../project/NWR.Tests/Creatures/PursuitTests.cs) checks that Thor respects a ranged-only turn, approaches Jormungand and uses melee when a hammer throw has zero chance. A vulnerable rat still takes a ranged hit. The C# clamp on negative hit scores differs from the Java absolute value. This test exercises C# attack selection.

The combat regressions cover removing an enchanted shield after reload, firing a blessed enchanted arrow from a stack and recovery at low strength. Recovery previously drained a wounded WeirdFume to −12 HP without triggering death. C# now floors the recovery amount at zero. See [Java differences](ab-test-java-vs-cs.txt). No repair of previously miscounted armor is attempted.

## Two earned deliveries and an assisted victory

Repeat with `python3 dev_info/validate_gameplay.py --compact --fixtures ArtifactRouteTests QuestAcquisitionTests CombinedDeliveryTests TravelTests`. The joined test uses the saved slot 8 Viking, seed 58 and the nested seed 69 forest route. No items, money, effects, abilities or stats are supplied. The driver knows the map, threats, traps and items, identifies shop stock, trades directly and scripts dialogue, targeting and wishes. **No staged transfers remain.** The first Asgard landing depends on deliberate timing of a random scroll. A new-game victory without assists remains open.

1. Earn DemonBane on turn 242. Walk back toward forest (2,3). Kill the kobold on turn 311 and collect its normal Traveling scroll. Wait nine turns before chasing the brown bat. Wait for it to fly over accessible ground before attacking. Eat its body on turn 460. Read Traveling while confused and reach Valhalla at (55,12) on turn 461 with Bifrost intact. Drink the starting curing potion. Walk to (40,11) and climb to Gods Fortress.
2. Collect an enchantment scroll, four recharging scrolls, Blessing, Traveling, Transport and a four-charge wishing wand. Recharge twice. Read Transport on turn 568 and walk 35 turns to the Bazaar shop. Sell the enchantment scroll and pay for three Eyes. Wish for invisibility, two more Eyes and two doses of protection.
3. Bless Traveling and read it to enter the Crossroads. Walk the disks, checking each disappears after use. Step onto an uncovered white tile and enter Grynr Halls on turn 645. Fill the five pits by turn 827 and collect Mjollnir.
4. Recharge twice. Wish for a potion of music and a glass ocarina. Drink the potion to gain Musical Acuity. Check that Valhalla is on the visited-land list and select it. Arrive on turn 834. Wait when blocked while following Thor. Deliver the hammer on turn 870. Reload with 1,150 coins and one charge.
5. Walk back to Gods Fortress. Drink 13 strength potions to raise strength from 18 to 31. Collect phasing, two more wands, Recall, Time Stop and the eight remaining Traveling scrolls. Wish for Ashes and protection. Recall without a marker reaches the village on turn 1,093. Wear invisibility and drink protection.
6. Walk toward the vortex at (74,3) in Midgard (4,4). Stop time one step before entering. The vortex leads to (21,13) in (5,7). The seventh normal Traveling scroll lands at (22,3). Walk to Skidbladnir and collect it on turn 1,296 before time resumes. Renew protection twice and remove invisibility. Walk to Mimer's Well in 86 turns. One more wish and drink raise protection from 163 to 302 turns.
7. Drink phasing, descend, launch and wait aboard for Phase to expire. The mace fails. Defeat Aspenth with DemonBane on turn 1,474 and pick up Gjall two turns later. Reload afloat and resurface. Wear invisibility and spend the last two charges on protection. Follow Heimdall for 320 turns with six launches. Check his ownership, reload the battle and verify both completed quests. After 47 turns all five attackers are Destroyed and the host reports victory once.

Timing matters. The nine waits were selected through private replays. Other timings lost the bat or sent the hero to other lands, including a lethal landing. Skipping curing drained the wishing wand on the first recharge. One protection dose expired in the pits and Starkad killed the hero. The joined test uses the same outer random stream across reloads after the forest route.

**Sounding the earned horn (GOD-41).** A separate run from slot 8 followed steps 1–7 through the reload afloat. The Viking sounded Gjall on turn 1,477, reloaded, surfaced and won on turn 1,511 with 57 HP. All five attackers were destroyed. He kept Gjall and only Mjollnir was delivered. Wave 63 added this route to the suite. Both remaining wishes stay available, Thor retains delivery credit and Heimdall has no horn. Replays from the earned horn checkpoint with reseeding at load also won on seeds 58 and 59. Surfacing took 33 and 35 turns from the sound to victory, compared with 164 and 144 turns waiting aboard at speed 50. Combat timing and actions differ. A 100-turn limit alone cannot establish a stalled battle.

Before the field check in `NWCreature.TakeItemDef`, Heimdall could take Gjall from another map during the offscreen battle when local coordinates happened to be close. Two of the four reseeded branches lost the horn that way. All four kept it after the fix. [QuestValidationTests](../project/NWR.Tests/Quests/QuestValidationTests.cs) supplies the horn and aligns local coordinates on different maps, then checks a real handoff on the same map.

### Gymir’s castle and Mimming

[Castle generation #103](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/103) now clears both interior tiles. A tree or mountain could survive under the floor, blocking Mimming after a kill. [QuestAcquisitionTests](../project/NWR.Tests/Quests/QuestAcquisitionTests.cs) rebuilds the castle on mountain foreground, stages strength 55 and protection at the south door, then fights, picks up Mimming and checks both floors, walls and entry after reload. Delivery still stages the approach to Freyr. A separate controlled probe spent one charge of a supplied fire wand to burn the center tree from (48,16). Gymir moved onto the door. After 12 melee attacks the hero collected Mimming there on turn 16, visited both floors, reloaded and exited through the door by turn 21.

The castle could also cover existing actors. A generated FireDragon at (19,8) and Gymir shared one square, with only Gymir visible in the tile lookup. Seed 12 around field initialization and 43 around castle generation reproduced this independently of whole-world reseeding. The generator now searches the original bounds for an empty footprint. Across 32 isolated fields, all 20 clear rolls stayed put. Skipping 12 occupied sites protected 18 actors. The FireDragon kept (19,8) and Gymir appeared at (22,8). With every site artificially occupied, generation logs the failure and omits Gymir. No old saves were changed.

A Java v0.11 comparison stages the old mountain obstruction. Both engines spend the last Displacement charge at the prompt. Answering moves Gymir to walkable floor with Mimming and 300 HP even with DisplacementRay resistance set to 100. The caster stays in place. See the [comparison conditions](fixtures/ab/README.txt) and the earlier Viking workaround.

## Spell and item regressions

**Starter wands [#97](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/97).** All 149 wands in 44 older Sage and Conjurer kits were empty. Inventory initialization overwrote the roll from item creation with the default zero. The remake deliberately differs from Java v0.11 here. New player kits retain each random wand’s roll unless a numeric status overrides it, including zero. Fixed gear, NPC inventory and existing saves keep their old values. Recharging at zero still works. Activating the empty wand first destroys it in one turn.

[RechargingTests](../project/NWR.Tests/Effects/RechargingTests.cs) compares the next RNG draw with an explicit zero control. A separate before/after probe matched the next draw and item types in 68 selected kits and confirmed all 238 charges were within their own database ranges. Two old SDL saves still lost their empty wands on use after reload. A new SDL Sage retained five charged wands and a new Conjurer retained two. All seven stayed within range across relaunch, including after the Sage identified Annihilation.

[ShopTests](../project/NWR.Tests/Integration/ShopTests.cs) selects a Conjurer with seed 74 in the village fixture. The scout used to buy 16 arrows for 154 and time out looking for a bow. It now buys ChainMail for 780 and retains its 15 fire charges and Recharging scroll through reload. The separate [Sage test](strategy-guide-tests.md) starts with one actual wish and rewrites a scroll for a second.

[CaveGenerationTests](../project/NWR.Tests/Integration/CaveGenerationTests.cs) covers quantity, price and weight of newly generated loot, including a wand picked up and reloaded after staging the hero on its tile. Random floor loot previously skipped quantity initialization. In the two cave layers of six older turn-zero starts, all 966 floor items had count zero. In six new starts none of 1,093 did. Existing saves are unchanged. The old Viking could still use both zero-weight scrolls and the zero-count wishing wand.

An NPC polymorph used to clear the pack before the new form could keep or drop it. Two controlled [ray tests](../project/NWR.Tests/Effects/RayTests.cs) change a guard into a Gnome or Rat. The Gnome keeps the pack and the Rat drops it. In both cases the worn effects end, the curse remains and all three wand charges survive a reload.

[Red bag reload](../project/NWR.Tests/Serialization/WorldStateTests.cs) supplies a bag and mead. Pack the starting cure and mead, save and reload. Using mead inside the bag caused a null reference. So did using a potion after dragging it back to the pack. Items now retain their owner and are consumed once in the right list. The hammer test also uses these transfers. A private probe called the inventory drop handler with a supplied bag and the existing Bazaar Eye. Before the fix a refused purchase took the Eye and an accepted purchase left it in both the pack and bag. Afterward the Eye stayed on the floor or went only into the bag. This extra probe used a synthetic selection, suppressed redraw and supplied coins for the affordable branch.

The SDL shop regression now makes both attempts with a wished bag open. A refusal leaves all three Eyes for sale. One purchase survives restart and payment in the bag and can then be unpacked. Loading a different save with F3 while the bag was selected used to charge the smithy Viking 300 coins and put the shield into the previous inventory’s bag. The saved Viking owed the money and had no shield. The window now clears a bag missing from the loaded inventory. The shield stays equipped on credit after reload.

[RechargingTests](../project/NWR.Tests/Effects/RechargingTests.cs) stages a kit and drinks mead. Curing first adds charges only to the selected fire wand. Reading while confused drains the loose fire and wishing wands, barbed whip and wooden flute. An enchanted knife and a bagged ice wand keep their bonuses. After reload and curing, one scroll restores one wish, spent on an Eye. Three Java v0.11 comparisons use direct handlers with a message sink. They confirm the empty, charged and confused wishing wand cases. Four further Java comparisons use the scroll itself. Blessed and cursed reads consume the scroll at the prompt, even when answered with arrows. Confusion drains both loose wands. Three successive reads on a wishing wand raise charges from 14 to 17. Only C# checks cancellation and reload.

[RayTests](../project/NWR.Tests/Effects/RayTests.cs) stages a westward firing lane. Fire used to skip an adjacent rat or tree while damaging a rat two tiles away. Directional and creature-targeted rays now include the first tile after the caster and retain their original endpoints. Fire stops at the first tree. A supplied Wyvern breath reaches its adjacent target. The hook pulls one tile, hits a blocker instead of moving and can pull a trapped non-swimmer onto rubble but not water. Rays stop at the field edge. Looking up a neighboring tree with local coordinates previously let Polymorph add a creature to the wrong field. Cross-field targeting would need coordinate translation for movement, spawns and drops.

The Wyvern AI previously supplied a creature without initializing the ray's required parameters. The attack produced no hit. Monster rays now initialize missing requirements and reject targets in other fields. An adjacent target also used to select the stationary direction outside the eight directional frames. The eastward Wyvern check verifies the frame as well as the path and HP. Four breath skills now have tree and resistance controls in the [guide experiments](strategy-guide-tests.md).

[TimeStopTests](../project/NWR.Tests/Effects/TimeStopTests.cs) supplies a blessed scroll in Valhalla at (36,10). On seed 58 the gate put 17 TimeMasters at (31,5), leaving a single visible occupant. Gate summons now use distinct walkable tiles within five steps. The count and occupancy survive reload and a wait while time is stopped. A controlled corner has only one free tile at (0,0) and admits one creature. These changes prevent new overlaps. They do not reconstruct old saves.

Java v0.11 bytecode also skips the adjacent ray tile and subtracts five at both ends of each gate coordinate range. These are intentional C# differences based on the actual target, barrier and occupancy failures. Neither Java world interaction was played.

[Prowling expiry](../project/NWR.Tests/Effects/ProwlingEffectsTests.cs) previously put an actor back on the original tile during restoration, then transferred it to its current field a second time. A staged werewolf displaced a rat from the original tile lookup and the player appeared twice at the Crossroads. Restoring in place keeps both actors registered once. A save after expiry preserves Thokk and the rat. The player keeps the pressed disk and land memory. Active field NPC transformations now also survive reload under [#89](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/89).

## Travel regressions

[Fortress path selection #96](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/96). On seed 4 an automatic step from (60,8) toward (55,11) used to kill a grounded Viking at (59,9). [FortressPathTests](../project/NWR.Tests/Integration/FortressPathTests.cs) now takes the safe seven-step bridge. A real Insanity turn starts south at (60,9). An isolated Viking stays put. Visible goals, adjacent space and field edges have separate controls. A deliberate southwest step still kills the hero. Levitation allows safe crossing, Bifrost still leads to Niflheim and a rat can cross a field edge. Java v0.11 allows the automatic adjacent step on a flat field. Only C# runs the full fortress route.

Climbing the Gods Fortress stairs onto an occupied tile used to replace the destination creature in the tile lookup. The new regression puts a rat there and blocks every neighbor. The failed climb costs one turn and leaves both actors in place. Restoring the surrounding terrain lets the player enter beside the rat. Both occupants survive a world turn and reload. Fixed stair and hole exits now check for a free adjacent landing when occupied. The special descent around Aspenth keeps its existing search.

A blocked Bifrost landing previously announced and flagged a collapse before the player crossed. The regression stages travel, Ashes and a tree on Valhalla (0,9). The refused step spends a turn and leaves the bridge intact. Remove the tree and step again. The collapse message and flag follow the successful crossing. Reload preserves the flag and player occupancy.

The untrained ocarina test intermittently failed when Muspelheim changed walkable lava under the guard at (22,14) to impassable rubble during the first world turn. Check walkability immediately upon arrival and compare actual post-turn terrain, occupants and movement across reload. A private control using the old field to choose the escort tile failed the arrival check. The engine still regenerates terrain with fresh randomness. Safe footing on subsequent turns is not guaranteed.

[Random travel #99](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/99) now passes the slot 8 engine checks. Cursed Traveling reaches Alfheim. Normal and blessed Traveling after mead both reach the caves on seed 58. Transport collected in Gods Fortress and read after staged travel to the Crypt returns the hero to the village. The normal control stays in the village. An untrained glass ocarina takes the player and a recruited guard to Muspelheim. Playing raises Musical Acuity to one. Reload and choose the village on the next play. The guard needs a walkable tile on the destination map. Java v0.11 checks ocarina target requests and the first transfer requested by the scroll handlers. Only C# checks actual landings.

With a guard on seed 5, cursed Traveling selects Mimer's Well. The old fallback placed a non-swimmer on rock at (0,0) even after reload. The player now checks for a free legal tile after random attempts fail. With none, the player stays put and sees a failure message. The scroll and turn are spent. A swimmer reaches water without the guard. A targeted ocarina cannot move either party member to an inaccessible well. A separate one-tile control permits a legal (0,0). These [tests](../project/NWR.Tests/Integration/TravelTests.cs) supply items, recruitment and selected abilities. They do not repair existing saves or prevent hazardous landings on legal tiles.

A blessed scroll also exposed a Crossroads reload failure. Waiting or reloading on a pressed disk sent the player to another land. The regression checks the pressed disk and player occupancy after both actions, then walks to Grynr Halls, checking that each disk falls on departure. One landing at (44,11) exposed the hero to fire breath from (43,10) and a fatal Preden attack on the arrival turn. At those same coordinates, one point of heat resistance left the hero alive with 30 HP. This disk test supplies that resistance after the reload and wait, then checks occupancy in the halls. The earned quest routes still use their own equipment.

[Skidbladnir reload #98](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/98) no longer reproduces. Loading the player previously entered a tile before terrain was ready. An embarked mercenary also appeared in both the ship and the terrain and could throw an invalid cast during load. The ship now owns its passengers. An old guard save loaded with one escort and disembarked correctly. No save format change. No recovery claim for already lost effects, missing ships or repeated passengers inside a ship.

A blocked launch previously raised speed from 10 to 50 on dry land and removed the guard from the field. The player now gains water access for the attempt and boards only when the move commits. The regressions stage water with a tree or hostile rat. Private checks also covered excess weight and flooded vortices with wet and dry exits. One rejected prototype left the guard behind at a dry exit.

### Reviving a carried corpse

Before [#90](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/90), a revived rat could appear in the destination list while its tile pointer stayed in the village, even after reload and movement. Five of six [RevivalTests](../project/NWR.Tests/Effects/RevivalTests.cs) failed on that build. The fix registers the destination before the creature becomes active. The rat now occupies one tile in the right field after revival, fresh load and a step. The Retchweed in the village and the caster in the destination field keep their tiles. The same-field controls also pass.

The original six tests stage death, pickup, field transfer and blocked tiles. They call revival or the Animation and Golem Creation handlers directly. A blocked search keeps the corpse. A valid (0,0) counts as a landing and adjacent fields are excluded. Snake and ivy tests check old segment occupants immediately after revival. Those direct calls bypass skill checks and menus.

[SKILL-07](strategy-guide-tests.md) follows a supplied Animation potion through the player skill command. The Viking cancels, selects the vial and tries the carried corpse across fields without a landing tile. Each attempt costs one turn at zero MP. After reload, opening one tile and trying again consumes the corpse. A second reload keeps the living rat and the original village occupant. The test host answers the item prompt. No creature in the database uses automatic respawn, and the fix does not repair old saves with stale coordinates.

### Loose resources with an adjacent archive

Before [#109](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/109), placing the Java archive beside the executable hid the 582,464-byte loose database. The C# loader now opens loose files for reading even when `Ragnarok.rfa` is present. It leaves the archive untouched. [LocaleLoadsAndDisposesTests](../project/NWR.Tests/Serialization/LocaleLoadsAndDisposesTests.cs) checks a temporary marker, repeated initialization, optional and malformed names, shared reads and an exclusive lock. Private Debug and Release checks with the Java archive also verified database and locale startup. The log reports fallback once and up to eight distinct file errors per process. Missing optional files stay quiet.

## Transformation and save coverage

The [Java v0.11 comparison](fixtures/ab/README.txt) intercepts one potion dispatch before the handler. Both engines send a valid parameter object without a monster ID, consume the dose and leave a vial. The original handlers logged errors. C# now chooses a potion form separately from Wonder and Polymorph. The initial pool uses Hill and Fire Giants for equipment users and an Ice Dragon for restricted play. It excludes extinct and current forms. The dragon requires a charged Restoration wand in the left hand, no sailing and no underwater travel.

[TransformationTests](../project/NWR.Tests/Effects/TransformationTests.cs) stages a slot-8 Viking, supplies, a recruited guard, an extra finger, 137 XP and Alchemy 2. A self-directed Polymorph wand costs a charge and a turn without changing the caster. A potion costs a turn and leaves a vial. A Hill Giant retains equipment bonuses and the bag. The Ice Dragon drops the gear and intact bag beside the ration set down beforehand. After reload the dragon moves west and restores for one charge, leaving the wand at two. Return and pick up the originals to recover them. The curse persists. The tests track party, skills, HP, learned progress, ownership, resists and quest state, including rejection of invalid form records. See [player format 1.24](test-harness.txt).

A private probe supplied a potion and Restoration wand to one generated start per profession. Viking, Woodsman and Blacksmith became Hill Giants on seed 1. Sage, Conjurer and Alchemist became Fire Giants on seed 2. All six reloaded in form and again restored at turn two with one of two charges left. These were scripted item actions, without manual inventory testing.

## Other limits

Before wave 13 a save during forced lycanthropy left Thokk permanently transformed. [RGT 1.23](test-harness.txt) preserves her original form and the cause of the transformation. After loading, expiry in a different field restored Thokk without displacing the rat on her old tile. In a private probe, staged infection, proximity, protection and direct attacks allowed capture in the ring and delivery to Hela. Balder returned and survived reload. Natural infection and off-field passengers remain unverified. Older saves cannot recover a lost form.

Before [#94](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/94), Quickening never converted in 10,000 player turns with hunger offset. The remake now [converts at 300 worn turns](gameplay-rules.md). Loading RGP 1.21 still rerolls speed. Player formats from 1.22 onward preserve a worn amulet’s roll independently of a speed potion ([#95](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/95)). Wear data requires [Release 2](test-harness.txt) only in files containing partly worn amulets.

## Item and spell coverage plan

**Goal** – account for every item and spell described in the guide, including items mentioned outside the item chapter. The [guide notes](strategy-guide-tests.md) give the page numbering. For each entry, record its printed page, name, C# item sign or effect ID, triggering action, expected state change, counterexample, test name and status. Record aliases, entries missing from the remake and disputed behavior separately. Keep a reverse list for C# entries with no guide description.

The checked-in [item catalog](fixtures/catalogs/items.json) has 238 entries including 13 metadata entries. The [effect catalog](fixtures/catalogs/effects.json) has 222 entries. These counts describe the fork. They are not counts of guide entries or verified behaviors. The guide has no separate spell index. Cross-check its references against the spell menu and effect table. An item spawning or an effect running without an exception counts only as smoke coverage.

| Order | Guide pages | Cases to build |
| --- | --- | --- |
| 1 | 27–34, 46–48 | Check Conjurer waiting, confusion and cursed potions against the engine baseline. Distinguish combat interruptions from menu failures. |
| 2 | 24–34, 62–64 | Expand food, corpse, potion and scroll remedies. Check consumption, blessing, curses, expiry, unrelated conditions and death. |
| 3 | 18–24, 39–45 | Cover each weapon, missile, armor piece, amulet and ring. Check equip, remove, re-equip, stacking, cursed removal and save/load. Pair melee and ranged tests with the Viking and Woodsman starts. |
| 4 | 2–3, 34–39 | Exercise each wand and targeted spell against susceptible, resistant, reflective and absorbing targets. Check resources, targeting, cancellation and collateral effects. |
| 5 | 42–45, 50–61 | Cover tools, containers, instruments, quest items and artifacts in context. Test ownership, retrieval, use restrictions, rewards and reuse. |
| 6 | 2–17, 46–64 | Sweep creature descriptions, tactics, locations, quests and remedies for remaining named items, spell interactions and alternate routes. Reconcile unmatched entries before reporting a percentage. |

### Spell candidates from the C# menu

[SkillsWindow](../project/GUI/SkillsWindow.cs) filters on skill and current MP. [UseSpell](../project/Creatures/NWCreature.cs) handles MP spending. The [command tests](../project/NWR.Tests/Effects/SpellCommandTests.cs) supply each required skill level. At one MP short the command spends one turn and keeps MP. At exact cost it spends the full amount. Cancelling Entomb or Draw Life through the host also spends the full amount and one turn, confirmed on reload. A fresh Conjurer with staged skill and MP passed 12 checks in the SDL Skills window using dummy video. Infravision, Reflect, Entomb and Draw Life appeared at both thresholds and stayed hidden one skill level or one MP short. These checks inspected the menu rows without casting. The following six entries have both costs below 255 in the catalog. Include guide-only spells discovered during review.

| Effect | Skill | MP | Observed outcome and remaining checks |
| --- | ---: | ---: | --- |
| Set Recall | 1 | 1 | Passed cross-layer replacement, the Bazaar and a fresh Conjurer’s SDL menu. Confirmed the menu hides it at zero MP and restores it after a supplied Restore Magic. |
| Illusory Self | 3 | 6 | Passed the five versus six MP threshold. One escort and no duplicated gear. Check duration and expiry. |
| Infravision | 4 | 12 | In the dark Temple, neither spell nor entrance amulet extended sight. The range check reached two tiles. The circular map showed Guardians two and four tiles away and hid the one at six. |
| Reflect | 5 | 11 | The caster takes both consecutive Fire wand shots and the same eight melee damage as before casting. Both shots also hit the rat behind the caster. Granting RayReflect returns both shots to the guard and protects the rat. |
| Entomb | 7 | 13 | Answering west left open floor, floor under a living rat and solid rock unchanged. |
| Draw Life | 9 | 11 | With bare hands, gauntlets or a mace, targeting a guard and landing a hit left the caster’s current and maximum HP unchanged. Only the hit damaged the guard. |

The four unfinished handlers and passive mana recovery are tracked in [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91). Check [EffectsFactory](../project/Effects/EffectsFactory.cs) and compare supported cases against Java before deciding disputed rules. Keep sound checks limited to whether an action triggers output.

## Death wand encounters and quest credit

Run the [quest lanes](../project/NWR.Tests/Quests/DeathRayQuestTests.cs)
and [defense checks](../project/NWR.Tests/Guide/DeathRayTests.cs) with the
existing battle and melee controls.

```sh
python3 dev_info/validate_gameplay.py --compact --fixtures DeathRayTests DeathRayQuestTests SoulCreditTests BattleTimingTests CombinedDeliveryTests
```

GOD-24 to GOD-30 move real actors into controlled lanes. All ten actors
that determine the outcome on Vigrid survive. In Valhalla the Wizard
reflects and the Hel dragon absorbs. Hela absorbs without releasing
Balder. Gymir keeps Mimming and Aspenth drops Gjall. A direct kill of
Thokk awards XP and captures her soul with the ring worn. Hela accepts
the ring after reload. An earlier attacker cannot take the credit.

WAND-08 and WAND-10 check the last reachable return square, a second
reflection, Second Life, a mirror shield, resistance, overhealing and
the cost of one shot. The XP check uses a level 10 caster and a tree
past both targets to exclude healing on level-up and extra kills beyond
the test lane. Wave 62 assigns immediate return kills to the reflector. The Hel dragon attack described in #138 is deferred.

## Lost artifact access

**Wave 60.** The initial survey found no lost artifacts in three new
worlds. Under [#139](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/139)
new worlds now draw four distinct artifacts after terrain, gates and
quest items have been placed. Existing saves keep their contents. Later
random draws can differ. LOST-04 checks ground items, creature inventories
and nested items across all fields, then reloads and compares locations.
The initial seeds are 60–62. Some builders reseed during generation.

| Case | What persists after recovery and reload | Staged conditions |
| --- | --- | --- |
| LOST-07 | Village arrival with one summit artifact. In 11 trials lava expanded to 1,368 tiles before the hero used a pick and Recall. No eruption rule change was needed. | Advance the field directly, start west of the volcano and supply tools. |
| LOST-08 | The generated ship and underwater artifact both leave by vortex. | Start by the ship, remove sea creatures and supply Time Stop. |
| LOST-09 and LOST-10 | The Crypt and Muspelheim treasures return to the village in two turns each, with no duplicate at the source. | Start on the treasure with a trained ocarina user. Remove enemies and clear adjacent lava in Muspelheim. |

**Earlier travel controls.** The slot 8 checks below predate placement.
The [English glass ocarina description](../languages/en_db.xml#L2429)
calls its destination Muspelheim and refers to the return as exiting chaos.

| Location | What the test establishes | What was supplied |
| --- | --- | --- |
| Wasteland | A pick clears the summit. Phasing needs the cone replaced with a tree. Both routes retrieve a ring, step back and return to the village with Recall. Reload keeps one ring. | Adjacent start, Ring of Ashes, tools, skills and Recall |
| Slaeter’s Sea | Both routes use the actual forest vortex. Swim two tiles and sail back or reshape the water and walk back. The original Skidbladnir fits after dropping a vial, at 80/80. Return and reload preserve the ship. | Approach, Time Stop, movement skills and weight setup |
| Muspelheim | On returning by glass ocarina, an unknown destination fails. One remembered forest section permits travel only there. A separate well control has no legal landing and keeps the party together. | Ocarina, a staged forest visit and a well visit in the control |
| Crypt | The world survey checks all three fields. | No retrieval attempted without an artifact |

The ocarina check exposed a separate escort landing problem. A nearby
square could refer to a neighboring map, and (0,0) could be mistaken for
a failed search. LAND-19 confines the guard to a single legal corner.
The return test checks the party immediately on arrival and after the
world turn. An additional isolated replay of the saved return with
seeds 0–31 kept the guard with the hero in all 32 runs.

## Creature attacks and escape rings

FOE-13 through FOE-16 use real attack commands or monster skills in
staged lanes. An Elle giant’s physical boulder hits the first target
and lands there. Slinn lowers luck even on a poison-resistant target
and stops at a tree. Scyld’s force ray rolls 26–125 damage. Death ray
resistance protects its bearer, and reflection and absorption use the
same path as the wands. The separate mace check damages Scyld only
with a loose green stone, including after unloading it from a red bag.

GOD-31 to GOD-34 distinguish lethal direct elemental hits from enemy
and ally attacks, returned beams, nonlethal damage and Second Life.
A previous player hit does not give the player credit for an ally’s kill. Wave 62 separates this from local soul capture.

FOOD-06 compares knilb meal jumps with and without Locus Mastery.
[#140](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/140)
now enforces random landings in all listed regions and during Sleep. The first awake cave jump restores targeting with no extra turn. In FOOD-09, after Phasing
expires inside rock, Relocation moves the hero out. With Delusion
the hero remains there through 40 waits. An adjacent floor permits
a step out. From the center, the tested escape needs another potion.
Removing each ring and reloading preserves the movement result.

### Wave 59 • Gioll and ranged combat

**Gioll.** Starting at (57,8) with supplied rings, a visible Viking and
a phasing Viking died at (59,8). Invisibility got the hero onto the stairs
but Harbard could still strike there. On seed 63 the invisible Viking
passed the living guard and froze on arrival. Wearing Insulation as well
preserved all 30 HP through descent and reload in Niflheim on turn 9.
The approach from the village and return journey remain separate.

**Forest.** On slot 8 a Sage paid 77 for eight arrows on turn 33 and
173 for eighteen more on turn 74. The second purchase merged into the
equipped stack. After reload the Sage spent 180 on a longbow, fired 24
shots at archers and two at a bear, then finished in melee. The hero
returned on turn 539 with 20 HP and 74 XP and earned DemonBane.
In a separate staged pursuit both weapons dealt five damage in the
sampled hit. The Archer recovered the arrow but left the bolt on the
ground and fired back. These are individual outcomes, not hit rates.

**Ice.** Against a stationary Weird Fume with a staged reserve of 20
arrows, a charged Ice wand finished on turn 4 after the Wave 67 fixture cleanup. Recovery without Ice
finished on turn 23. One Ice charge followed by recovery took 24 turns. A stale tile occupant previously caused an unnecessary sidestep and return.
Thawing previously tried to cast a ray from the victim without a wand.
The fix leaves damage, duration and XP unchanged.

### Wave 62 • reflected kills and Thokk

Before #136, killing Thokk then a rat with one Death ray immediately
replaced Thokk and prevented the Hela exchange. The reverse order
succeeded. GOD-35 checks both orders through the actual handoff.
GOD-36 to GOD-38 distinguish a protected capture from an ordinary worn
ring across forced turns, canceled targeting and save boundaries.
GOD-39 and GOD-40 exercise immediate return XP. ITEM-12 now checks
that a lethal directed Black Gem also fills a worn ring. The life
transfer and thrown-gem questions in #122 remain separate.

### Wave 63 • moving Weird Fume (FOE-21)

Both branches load the same Conjurer on turn 165 after buying 16 arrows and
a bow. The starting Ice wand has 12 charges. The encounter uses an open
forest with a mobile Fume and Oldman, a staged approach and the same combat
seed. After 16 shots the Fume has 9 HP. Both branches finish with 20 HP,
leave Oldman unharmed and receive DemonBane through scripted dialogue.

| Finish | Return turn | Coins | Arrows left | Ice charges left | XP |
| --- | ---: | ---: | ---: | ---: | ---: |
| Ice | 202 | 666 | 0 | 9 | 0 |
| Buy 17 extra arrows before leaving | 279 | 503 | 1 | 12 | 4 |

Shopping takes 67 of the 77 extra turns. Direct Ice kill XP remains unchanged.
The comparison excludes overland travel and measures one combat sequence.

### Wave 63 • Gymir’s north wall (GOD-42)

The original outdoor return save was unavailable. The slot 8 Viking starts
at (59,11) with supplied Levitation, one blessed Time Stop and one normal
Phasing potion. With map and actor knowledge he crosses six field borders
in 217 turns including the step east. Levitation clears the mountain but
the wall stops him. One potion permits entry. A fresh load inside the wall
preserves both timers. He steps next to Gymir, who still has Mimming,
then retreats outside with 30 HP. Four unseeded trials passed.

### Wave 63 • Great Caves scroll (GOD-43)

On slot 8, seed 2, the Viking pays 840 for Invisibility on turn 34,
sells the starting soul-trapping ring for 5,000 and pays 1,080 for
Phasing on turn 299. That leaves 4,080 coins and no ring for Thokk.
A transfer skips travel to (65,6) in the Deep Caves. He walks down
the stairs at (73,8). Ordinary pathfinding finds no route to the scroll.
Seed 10 gives a long Phasing roll. He picks up Enchantment on turn 323
with 20 turns of Phase left, reloads and climbs back on turn 336 with
30 HP. The old slot has a zero-count scroll. This checks ownership,
effect duration and the return trip. Scroll use remains separate.

### Wave 64 • buying the soul ring back (SHOP-10)

GOD-43 branches after buying Phasing. After a fresh load, the ring is
still for sale at 12,000 coins. The Viking has 4,080 and cannot buy it.
With 7,920 extra coins supplied, he walks to the Conjurer, buys the ring
on turn 316 and pays the whole debt. A second reload leaves one working
ring. A staged local death captures Thokk, and removing the ring keeps
her soul. This checks one stock sequence. Building.Prepare can replace
a shop item during restocking, so this route cannot guarantee recovery.

### Wave 64 • overland comparisons (FOE-22, FOE-23 and GOD-42)

The Conjurer now walks to Oldman through the original terrain. Neutral
actors stay in place. One moving Fume replaces the hostile pack. Each
branch checks refusal before clearance, the actual kill and DemonBane.

| Fume start | Return with 16 arrows purchased | Return with 33 purchased | Restock outcome |
| --- | ---: | ---: | --- |
| East (69,8) | 336 | 437 | Six arrows left, all Ice charges saved, 4 XP |
| West (14,11) | 306 | 398 | No arrows left, three Ice charges spent, 0 XP |

Both shorter routes spent three Ice charges. All four ended with 20 HP.
These are two seeded routes with different pursuit and travel times.

The castle extension adds Strength 55 at the village and delays reading
Time Stop. After retreating the Viking re-enters on the same potion,
waits for Phase to end and defeats Gymir with the starting mace. In
11 unseeded runs the fight took 12–14 swings. The Viking crossed the
south door and tree and reached Gioll (47,0) on turns 253–274 with
38–41 HP. Reload preserves the dead guardian, one Mimming in inventory
and the remaining Time Stop. Harbard and Freyr are beyond this test.

A separate trial at (42,2) exposed [#141](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/141).
The Fume crossed the north edge on turn 338, alive with 3 HP. The field
was clear and Oldman rewarded the Conjurer on turn 343. The dialogue
claims every monster is dead. No kill XP was awarded.

### Wave 64 • a paid route to Eitri (GOD-44)

Slot 8, seed 11. Pay 12 for an anvil, sell the starting soul ring for
5,000 and spend 840 on Invisibility and 3,240 on three Phasing doses.
That leaves 1,908 coins. Two transfers skip travel to the Deep Caves
and to the field north of Nidavellir. No gear is granted.

1. Walk into the Great Caves, drink the first potion with seed 10,
   recover the scroll and enchant the anvil on turn 190. Let Phase expire.
2. Cross the inward wall on the second dose. Wait on the Armory stairs
   for Phase to expire. Exchange the platinum anvil on turn 301.
3. Reload and use the third potion to leave. On turn 362 the Viking
   is back north with 30 HP, one Dwarven Arm and Uorik alive.

### Wave 65 • the Blacksmith, Harbard and the returning Fume

**GOD-45.** The slot 8 Blacksmith (kit seed 69, route seed 2) buys
Invisibility and Phasing with the starting 2,000 coins, eats a ration
and walks the three known stair routes. Caves on turn 461, Deep Caves
on 580 and Great Caves on 681. The long Phasing roll (seed 10) permits
pickup on turn 695. Reload and climb one flight to the Deep Caves on
708 with 30 HP, 80 coins and the starting soul ring. No travel skips
or added supplies. The driver uses stock, map, trap and actor knowledge.

**GOD-42.** The village setup now also supplies a second blessed Time
Stop and Insulation. After the Gioll reload, seed 65 controls the fight.
The ordinary mace leaves Harbard at 458 HP. The recovered Mimming kills
him in 17 attacks while time is stopped. The Viking wears Insulation and
descends. Seven runs reached Niflheim on turns 295–315 with 47–51 HP.
A fresh load preserves one wielded Mimming and the dead guard. This
does not measure retaliation or a delivery to Freyr.

**FOE-24.** The earlier escape now has a regression. The first crossing
is natural. Directing the Fume one step south disables the reward and
one step north restores eligibility. Reloading and repeating the handoff
leaves one sword. See #141 for the unresolved dialogue.

**GOD-44.** The Viking now walks to the Caves on turn 305, Deep Caves
on 442 and Great Caves on 554. The anvil becomes platinum on turn 583.
A direct return died on turn 666. Avoiding swordsmen and archmages
brings the Viking back to the forest on 802 with 57 HP. One transfer
remains to field (4,5) at (23,17) across the mountain barrier. From
there the Viking trades with Eitri on 872 and returns on 920 with 57 HP.

### Wave 66 • mountain crossing and quest handoffs

**GOD-44.** All transfers have been removed from the paid Viking route.
After enchanting the anvil, detour for Knowledge at Deep Caves (2,0),
tile (34,17), on turn 679. Reach the surface on 822. The mountain blocks
the hero until a selected Knowledge roll (seed 28) teaches Levitation.
Cross the mountain on 838, trade with Eitri on 990 and reload. Return
north with the Dwarven Arm and 67 HP on 1,060. The earlier route uses
seed 11, first potion seed 10, a sold soul ring, known stock, terrain,
traps and actors, and the old slot 8 loot. Delivery to Tyr is separate.

**GOD-46.** The Blacksmith can retain the soul ring and still afford
the anvil, one Phasing potion and Invisibility. With kit seed 69 and
route seed 11, pay 12, 1,080 and 840 on turns 13, 22 and 135. Remove
the soul ring after the first purchase. Wait three turns after equipping
Invisibility. Leaving immediately or waiting twice led to a lethal
swordsman. With the selected departure and first potion seed 10, recover
the scroll on 560, climb one flight on 573, enchant the anvil and reload.
The Blacksmith keeps 68 coins. Two more Phasing doses are outside that budget.

**GOD-42.** Add a normal Recall scroll and Ring of Ashes to the supplied
village kit. Continue the Gioll random stream. Recall to the village,
reload with Mimming wielded, wear Ashes and cross Bifrost. Freyr receives
the same sword. Reload confirms one sword with Freyr, a completed quest,
collapsed bridge and expired Time Stop. Seven runs delivered on turns
389–439 with 57–74 HP. No other gifts or final battle in this route.

**FOE-25.** Walk the Viking to Oldman, replace the hostile pack with
one Fume and supply both items. Displacement leaves the enemy on the
same field and blocks the reward. The Imprisoning Orb sends the Fume
to Vanaheim alive and hostile with 8 HP. Reload confirms one DemonBane
after the handoff and no kill XP. Both cases support the field-based
condition in [#141](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/141).

### Wave 67 • targeted fixes

- **#124.** Three pre-fix saves with +7 leather, chain and plate changed
  from AC 4, 8 and 10 to 11, 15 and 17. All returned to 2 on removal
  and regained the correct total on re-equipping and reloading. ITEM-11,
  ITEM-15 and ITEM-27 cover worn and packed gear and the old save layout.
- **#141.** The quest request, acceptance and completion now describe
  clearing hostiles. The existing conditions and reward action remain
  unchanged. FOE-24 through FOE-26 cover re-entry, removal and wording.
- **Eitri.** Replaying a mobile topic selection could accept a trade
  without confirmation. Shared Smoke stages the anvil and Eitri. Replaying
  the opening choice or an expired offer leaves the anvil intact. A fresh
  confirmation transfers the arm once and the exchange survives reload.

### Wave 68 • Ring of Draining (#125)

ITEM-14, ITEM-20, ITEM-21 and ITEM-28–31 cover the [approved rule](gameplay-rules.md).
At Strength 8 the Viking reached 25/25 after 21 worn turns, then 25/30
after removal and reload. Two rings stopped at 8 of 15 normal maximum HP.
Removing either restored capacity to 10, then removing the other restored
15 without healing. The mobile smoke test checks the first warning,
29/29 at equip, 28/28 on turn six and 28/30 after removal and reload.

Legacy saves start counting on the next worn turn. The item stream stores
positive timers only for worn Draining rings. Earlier builds reject the
new wear tag. Insanity snapshots have no persistent item IDs and match
worn rings in inventory order. Additional work should test that assumption
under form changes and inventory reordering.

### Wave 69 • quest deliveries and overlapping effects

- GOD-44 now follows the earned Dwarven Arm to Tyr on the same seeded
  Viking route. Back in the village on turn 1224, allow 399 turns for
  approach and restocking. Ashes costs 1560 of 1908. Bifrost collapses
  on turn 1709 and Tyr receives the arm on 1729 with the Viking at 67 HP.
  Reload confirms the handoff. This uses map and stock knowledge, the
  direct shop helper and scripted Eitri exchange. Selling the starting
  soul ring rules out using that ring for Thokk.
- FOE-27 stages Thokk in the ring and moves Hela beside the Viking.
  Supply an orb, Recall and 100 protected turns. Hela keeps the ring
  whether given it before or after imprisonment. Self-targeting follows
  her into Vanaheim. Recall works with Hela alive. FOE-28 seals Vanaheim
  with walls to force a failed landing (#143), then opens one tile.
- ITEM-32–35 supply rings and shorten effects to isolate forced turns,
  a cursed drop and lethal venom at Insanity expiry (#144). The venom
  case checks both survival state and inventory ownership. A separate
  physical hit spends Second Life. Recovery must preserve only an unused rescue.
- The private Midgard SDL check queues two waits before resuming its
  child process (#142). The saved turn changed from 2 to 3 before the
  fix and from 2 to 4 afterwards. The Conjurer separately checks five
  individual casts followed by a move.

### Wave 70 • the return journey

GOD-46 continues the seeded Blacksmith route after reloading with the
platinum anvil. Pick up Knowledge on turn 682. Reach the forest on 820
and the village on 981 with 30 HP, 1269 satiety and 68 coins. Reload and
equip the original soul ring alongside Invisibility. This uses known paths
and old cave loot, with no new purchases, transfers or reseeding.

FOE-29 stages Thokk nearby with an orb, protection and morality −10.
Thokk resists and the melee kill still fills the ring. FOE-30 starts at
the Temple and replaces 44 Vanaheim residents with a last opponent.
At morality 100, target yourself. At −10, target a rat and follow on
backfire. The original village return and morality reset were corrected in [#145](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/145).
The shared touch check supplies an orb and uses a real village guard,
rejects stale targets and confirms self-entry and reload.

ITEM-36 stages one HP and lethal poison in forest (4,4) before Insanity
ends. The desktop test host counts one ghost across five updates. The
shared mobile smoke test overlaps sleep and poison, saves the terminal
state and restores a living checkpoint. See #146.

### Wave 71 • terminal checkpoints and cave loot

The shared death fixture continues ITEM-36. Test Game over with and
without a manual save. Preserve that slot, reject gameplay and hide the
corpse timer. Check cancellation, manual load and a new Conjurer in the
[mobile clients](../project/net11/Mobile/README.md).

SHOP-11 checks 228 loose items in a fresh seed 71 Blacksmith world.
The Enchantment scroll at (67,0) in Deep Caves (1,2) weighs one unit.
The merchant pays 3750 and asks 9000. On another branch, consume the
scroll to make a platinum anvil. The test clears the cave field of
creatures, places the hero for pickup and trade, and supplies an anvil.
An old slot 8 scroll worked with zero weight and price. See [#147](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/147).

### Wave 72 • Quick start and forced movement

Only new mobile Quick start games initialize missing floor quantities
on loot-bearing land outside buildings. Of 777 affected items, 763 are
singles and 14 are ammo stacks of 2–25. The 1469 positive entries retain
their quantities. The original fixture and existing checkpoints remain
unchanged. QuickStartChecks stages the Great Caves location and trader
and supplies an anvil. After a mobile pickup the Enchantment scroll
weighs one unit, sells for 3750 or upgrades the anvil after reload.

ITEM-37–40 prevent manual movement during a forced interval and check
the last automatic step. The shared touch host uses the same scheduler
without a blocking sleep. The smoke test drinks a paralysis potion and
shortens a self-targeted Sleep wand to three ticks. Waking occurs on turn
3 and control returns on turn 4. In a cleared cave, Locus Mastery pauses
paralysis for a landing and resumes without a second action. Sleep
prevents a controlled landing. Wave 73 checks client scheduling.

### Wave 73 • forced turns on both clients

Chrome offline and Android 36 SleepTest resumed at (33,11) on turn 4.
Both paused for the forced landing on turn 5, retained the last complete
save until confirmation and reloaded at (12,9) on turn 8. The shared
test cancels an update after one step and restarts from the original save.

ITEM-41–43 supply stacks of two, stage hunger and seed the meal trigger.
Insanity moved the hero south while unconscious or halted by cursed
Time Stop before #150. The hero now stays put and hunger and effect
timers continue. Shorten the Insanity duration for recovery checks.
At 151 satiety, overlapping Hurtle and Swoon reached Done on turn 12
and accepted input on turn 13. Wave 74 checks the recovery notice.

### Wave 74 • recovery and targeting

ITEM-44–47 stage simultaneous and staggered expirations, hunger on the
last automatic step and a one-tick fatal poison. Announce movement once
when control returns. This does not verify longer venom timers (#154).
ITEM-48–49 call the desktop handlers without a live display. Keep a paid
Death wand target during paralysis and allow a Locus Mastery landing.
The shared touch test supplies a charged Restoration wand, a spare potion
and excludes both giants for the initial Ice Dragon roll. Restore giant
eligibility before reloading. Either spend one charge to return to Viking
or drink Transformation on the ground to become a giant.

### Wave 75 — Orb of imprisoning (#145)

FOE-30 now asserts return to the Temple after reload. Backfire leaves
zero orbs and morality −10. Voluntary entry leaves one orb and morality
100. FOE-31 through FOE-34 cover confirmation, escape and safe landings.
Desktop and touch checks exercise cancellation and resistant targets.
The prison and inventory are staged for these tests.

### Wave 77 — Venom (#154)

ITEM-50 through ITEM-56 cover the documented 1–200 turn clock.
Both the archived Java definition and the previous C# definition
omit the decrement flag. A normal dose with seed 14 previously
stayed at nine turns. It now reaches eight after the first turn and
kills on turn nine if uncured. Compare identical seeded rolls for
all three potion states. Repeat-dose and Insanity tests set explicit
timers. Sleep and blessed Curing use a shortened two-turn deadline.
Immunity prevents an active dose even after the ring comes off.

### Wave 79 — Earned equipment and mobile orb confirmation

GOD-42 starts from slot 8 with one transfer to Gods Fortress (33,14).
The route knows the map and stock. Thirteen blessed potions raise
Strength from 18 to 51 on seed 76. Knowledge teaches Levitation and
three wishes provide Ashes, Insulation and another Time Stop. Recall
takes the hero to the village. Both guardians fall in 18 swings each.
Freyr keeps Mimming across a reload on turn 643. This replaces the
earlier supplied abilities and kit.

GOD-46 repairs the existing Caves wand count with Quick start's
GenCount before departure. The Blacksmith collects the seven-charge
wand on foot, sells it for 2,478 and buys two Phasing potions for
1,080 each. Turn 1,808 leaves 386 coins. Both rings remain equipped
and the anvil, Knowledge and both potions survive reload.

Chrome and a disposable Android installation use the same morality −10
orb fixture. Cancellation preserves the checkpoint. Confirming uses
one turn and restarting resumes in Vanaheim.

### Wave 80 — Mimming and the Dwarven Arm

GOD-42 now starts in the village from slot 8. The Viking earns DemonBane
on turn 242, uses confused Traveling to reach Valhalla on 461 and gets to
the fortress supplies on 501. Strength rises from 18 to 53. Freyr retains
Mimming after reload on turn 1,132. No transfers or stat and equipment
grants remain. The route knows the map and stock, uses three earned
wishes, and selects seeds 69 for the forest, 58 for the route and 28
for learning Levitation.

GOD-46 continues past the purchases. The Blacksmith uses both Phasing
potions, enters the Armory on turn 1,973, trades with Eitri on 2,069 and
returns to the village on 2,289 with 30 HP, 161 satiety and 386 coins.
After reload the Dwarven Arm is in inventory, both rings are equipped
and the quest is Founded. The wand quantity repair and chosen Levitation
roll remain. This route does not yet deliver the Arm to Tyr.

### Wave 81 — Weird Fume and the save boundary (#100)

BODY-05 starts with one destroyed eye and a separate EyesMissing effect.
Blessed Curing cleared the effect while leaving the damaged eye. A Fume
produced a second functional eye while leaving the effect. The fixture
checks consistency through reload, including eleven worn rings. It does
not establish how the two representations of eye damage should interact.

BODY-06 stages 254 parts. A real Fume can add the last part representable
by the save count. Subsequent eye and finger rolls cannot wrap the count
or announce growth. An invalid 256th part injected directly into the
body prevents saving before any file opens. The original slot still
loads with the final eye. This safeguard leaves accuracy and gameplay
limits for each part type open.

### Wave 82 — The Blacksmith reaches Tyr

GOD-46 continues after the village reload. The Blacksmith eats Strange
Herb, sells a recovered Fire wand and a starting Curing potion, then
pays 1,560 coins for Ashes. He removes the soul ring to wear Ashes,
crosses Bifrost on turn 3,021 and delivers the Arm on 3,053. Reload
confirms Tyr holds one Arm and the quest is complete. The Blacksmith
has 30 HP, 2,295 satiety and 70 coins. This extension uses seed 80 and
repairs two more legacy floor item counts before travel. It supplies
no extra items, money or transfers.

### Wave 83 — Thrown black gem rewards (#122)

ITEM-13 and ITEM-57–59 use supplied gems. A wounded hero at 10/30
reaches 11/31 on a qualifying kill, then 17/31 after the world step.
A second kill with the recovered gem raises the maximum to 32. The
ordinary impact breakage roll is unchanged. Emanon cannot be trapped,
so the worn ring keeps its prior soul and the hero earns HP. A level 20
fixture isolates the reward from leveling up. A protected Thokk blocks
replacement through the current action. The next chosen throw can
replace her if the ring is still worn. Directed use is unchanged.

### Wave 84 — Stair travel on touch devices (#131)

The shared test starts the hero on an existing forest staircase and
uses Actions to descend and return. It rejects stale choices, forced
turns and immobility. Offline Chrome verifies both destination layers
after reload and preserves the manual slot. Android verifies the
coordinates and turn count, then restarts on the original staircase.
Holes and wells are outside this check.

### Wave 85 — Reading scrolls on touch devices (#131)

The supplied shared checkpoint includes Scrolls of Knowledge, Cartography,
Time Stop, Recall and Enchantment. The first four use the engine's item
action. Enchantment is an unsupported control. Unknown names remain
masked. Both mobile clients check cancellation, Recall consumption and
the destination after restart. The shared check shortens confused Time
Stop to 120 ticks, cancels after three, then runs through recovery.
Use the test harness's scoped random engine to keep later NPC movement
independent of the time jump.

### Wave 86 — Directed black gems (#155)

ITEM-12 and ITEM-60–61 cover inventory aiming, actual HP loss, the
effective cap, soul eligibility and reload. Desktop Escape spends no
turn. A map click fires once. The throw remains covered under #122.

### Wave 87 — Conjurer spellbook (#91)

The shared mobile smoke test stages exact skill and MP thresholds for
Draw Life, Infravision, Reflect and Entomb. Opening the target panel is
free. Losing either requirement hides the choice and invalidates an
already selected cast. A valid cast spends its listed MP and one turn.
These checks do not establish natural spell acquisition.

### Wave 88 — Movement and learned spellcasting (#131, #91)

Shared mobile tests exercise eight open-field destinations, recentering,
terrain inspection and a reload after step two. Each ordinary action
spends one turn. These tests use the current directional commands.

SPELL-09 stages the trip to the fortress, two lesson rolls and the
potions. A fresh Conjurer reads two generated scrolls, gains two
Spellcasting levels, raises and restores MP, then reloads and spends
all six MP creating a matching illusion.

### Wave 89 — Pit escape (#156)

TRAP-40–42 compare empty hands, mace, shield and both. After a failed
climb, waiting or reloading used to add a second restraint. A successful
climb left the hero trapped on grass. Rechecking the tile now preserves
one active effect. Waiting advances its timer and reloading preserves it.
A return to the pit after escape still triggers a fresh fall.

### Generated Blacksmith supplies

SHOP-12 uses seeds 71, 91, 69 and 11 for world generation, forest links,
the starting kit and shopping.
The Blacksmith buys the anvil, Invisibility and Phasing by turn 967
without moving or repairing items. Reload preserves both rings and 68
coins. Four Fire wands on the first cave layer quote 2,272 coins, enough
for two more doses. The tested trip uses a different combination.
After eating a forest herb, the Blacksmith collects Armoring, Ice and
Fire on cave seed 92. Sales bring in 2,347 coins. Two Phasing doses
cost 1,080 each. After reload on turn 2,025 the hero has three doses,
both rings, the anvil and 255 coins.

From the village the Blacksmith returns to the caves. The Deep Caves
contain a generated Enchantment scroll at (67, 0) in field (1, 2).
The route uses known traps and creature positions to wait out blocked
passages. With approach seeds 93 and 91 the hero upgrades the anvil on
turn 2,576. Reload preserves the Platinum Anvil, both rings, three
Phasing doses and 255 coins. No item repairs or transfers are required.

On return seed 94 and Phasing seed 10, one dose opens the escape
route. The hero exits the Deep Caves on turn 2,820, retrieves the moved
Knowledge scroll on 2,956 and resurfaces on 3,011. Reload preserves
the scroll, upgraded anvil, two Phasing doses, both rings and 255 coins.

The route then selects Levitation with lesson seed 28. On route seed
95 the Blacksmith enters Nidavellir on turn 3,059 and trades on turn
3,136. Reload confirms Eitri has the Platinum Anvil and the hero has
one Dwarven Arm. With seed 95 restarted after reload, the hero leaves the Armory and reaches the forest
on turn 3,185 with both rings and 255 coins. No Phasing remains.
On return seed 96 the hero detours past the cave entrance to avoid a
Fire Giant and returns to the village with both rings, 255 coins and
the arm.

With seed 97 the Blacksmith eats a Strange Herb and returns to the
caves for a Stoning wand. Selling it for 2,681 coins funds a Ring of
Ashes costing 1,560. The hero crosses Bifrost on turn 3,941 and delivers
the arm on turn 3,963. Reload confirms Tyr owns the arm, the quest is
complete and the Blacksmith retains both original rings and 1,376 coins.

### Ground route to Eitri

A save after resurfacing on turn 3,011 tests a second way through the
mountains. With seed 98 the Blacksmith sells Curing for 250 coins,
buys a pick axe for 480 and has 25 left. A single horizontal swing
clears (23,17) in forest field (4,4). This uses the ordinary pick
action. Vertical shafts still take multiple swings.

The hero trades with Eitri on turn 3,464 and returns through the same
opening on turn 3,545. After reload the passage remains clear. The hero
has the Dwarven Arm, both rings, the pick and the unread Knowledge
scroll, with no Levitation or Phasing. The hero reaches the forest
with 515 satiety and 25 coins.

The same herb and Stoning wand fund the rest of the trip. After buying
Ashes, the Blacksmith spends 540 coins on Relocation and uses the pick
to open a western passage. Seed 99 gives a landing across Vid within
the wait limit. The hero removes Relocation, opens the approach to
Bifrost and delivers the arm. Observed finishes include turns 4,201
and 4,328. Reload confirms completion,
606 coins, both original rings, unread Knowledge and no Levitation.
This route still depends on the shop and landing rolls.

### Crypt recovery with purchased supplies

A separate save before the Deep Caves exit preserves both remaining
Phasing doses and the Platinum Anvil. On this branch the Blacksmith
uses one dose, pursues the Vampire that picked up the Knowledge Helm,
kills it and collects the drop. Reload in Midgard confirms ownership
of the helm, anvil and last dose. The Tyr delivery stays in its own slot.

The cave builder resets the random stream. For repeatable combat the
test regenerates the inhabitants of all three adjoining Crypt fields
with one sequence seeded at 91. Creatures can cross field boundaries.
The original population can leave the unique Ghost marked as created
even after clearing the fields. The replay always reserves that unique
slot before generating inhabitants. Allowing a new Ghost on the same
rolls changes the roster and removes the expected Vampire encounter.
The engine then places gates and artifacts. The hero follows known
coordinates and the carrier’s movements. This tests recovery and travel costs,
without measuring the odds of discovering the route.

SHOP-14 builds three Bazaar tool shops in isolation. Each has 75 items.
Seeds 2 and 69 offer one black gem for 9,600 coins, while seed 91 has
none. The shared mobile `--all-heroes` test also checks six complete
worlds before and after reload. It compares each gem’s square and checks
the merchant’s quote against starting cash. One run found zero to three
gems per shop, all priced at 9,600. These examples do not establish a
stock rate or a difference between professions.

### Fortress scrolls and the Bazaar black gem

SHOP-13 starts from slot 8. The Viking sells three Enchantments for
11,250 coins and pays 9,600 for a black gem. Aiming after reload kills
a Wight without consuming the gem or increasing full health.

GOD-47 uses the same journey through the forest and confused Traveling.
With no new seed for Knowledge, the three fortress scrolls teach
Ironworking, Animation and Golem Creation. The Viking can still return
to the village after reload. This route does not cross the mountain.

### Throwing a purchased black gem

ITEM-62 follows the Bazaar route with six extra Strength potions.
From the same arrival in Grynr Halls, a throw against a Fire Dragon
earns 55 XP and raises 21/50 HP to 22/51 before ordinary recovery.
The Viking picks the gem back up. The alternate throw misses and
breaks the gem without a reward.

### Swimming and shipboard artifact recovery

LOST-11 stages the Viking’s trip to the fortress and the ship, selects a
Swimming lesson, removes sea creatures and supplies Time Stop. Swimming
reaches the War Vest, but the depth warning prevents pickup. Sailing to
the same tile permits pickup and return to the forest. The vest and
ship survive reload.

LOST-12 starts a Blacksmith in a generated village and pays for
Invisibility. World seed 71 and link seed 1 put the destination vortex
on the ship’s island. With hero seed 69, shopping seed 11 and travel
seed 105, the hero walks to the vortex, collects Skidbladnir and sails
to the Amulet of Might. Reload on turn 182 preserves sailing. A second
reload in the village confirms one ship and one amulet. The return
turn varies with the encounters on the way back.
The route uses known locations and retains the generated creatures.
Landings on other islands remain untested.
The [touch replay](../project/net11/Mobile/README.md#slaeters-sea-through-touch-controls)
starts from the turn-zero village and checks both reloads, including
the active ship and unique ownership of the amulet.

### Wasteland summit from the village

LOST-13 spends 1,938 of the Blacksmith’s 2,000 coins on a pick axe
and scrolls of Recall, Blessing and Traveling. The hero blesses Traveling
and takes the red Crossroads exit. On trip seed 6 the hero lands in
the Wasteland, reaches the volcano, opens the cone with a single
horizontal swing and takes the War Vest. Recall returns the hero to
the village. Reload confirms one vest and no remaining Recall scroll.

This test selects shop refreshes and a favorable exit and uses known
coordinates. The same exit can lead to Muspelheim. The eruption
advances through ordinary turns, so a distant landing can be fatal.
The [touch replay](../project/net11/Mobile/README.md#wasteland-expedition-through-touch-controls)
starts from the first merchant on turn 103. It verifies the purchase
prices, Crossroads, summit and cargo after reload on turn 180.

### Muspelheim by glass ocarina

LOST-14 stages a Viking at the fortress. The hero reads the generated
Knowledge scroll with lesson seed 28 for Levitation, blesses Time Stop,
uses a wishing wand for the ocarina and reads Recall. From the village
the hero stops time and plays the instrument without music training.
The trip grants Musical Acuity. The hero flies to the generated relic,
picks it up and reloads in Muspelheim with time still stopped.

The second performance targets the visited village. Reload verifies a
living hero with one relic and one ocarina and no relic left at the
source. This uses known locations and a selected lesson. It leaves the
Muspelheim terrain and inhabitants intact.

LOST-16 takes the same fortress route but plays home before picking
anything up in Muspelheim. After a village reload, the Viking uses the
new skill to return to a different landing. Time Stop is still active.
The relic remains on its original tile. After the retreat, pickup and
final homecoming, each reload checks the same four artifact types across
fields, creatures and containers. A missing relic, a duplicate or a
stack of two fails the test.

LOST-17 starts a new Viking with 1,000 gold. The Viking pays 60 for
Mead and 258 for Traveling, drinks the Mead and reads the scroll while
confused. A selected landing in Asgard lets the Viking drink Curing,
walk to the stairs and climb into the fortress. From there the route
uses the same generated supplies as LOST-14. The final reload checks
the returned relic, the original four artifact types and 682 gold.
The test selects village generation, shopping and travel rolls. It
does not supply items, grant abilities or transfer the Viking.

### Sale against an outstanding purchase

SHOP-15 loads an unpaid Iron Shield purchase and stages three remaining
balances with the smith. The 125-coin sale reduces 126 owed to one.
With 125 owed the sale settles the account. With 124 owed the hero
receives one coin from the smith’s till. Another merchant’s balance
stays unchanged. Before the fix the sale paid 125 cash and left all
126 owed because the two sides of the trade used different names for
the smith.

### Returning from an island without the ship

LOST-15 keeps the Blacksmith’s 840-gold Invisibility purchase and
changes the forest link seed from 1 to 2. The vortex lands at (4, 7).
Even ignoring occupants, the hero cannot walk to Skidbladnir at (26, 6).
After reload the hero steps east, then west through the vortex to the
forest. A second reload confirms both ship and treasure remain at sea.
The route uses known coordinates and leaves creatures active.

### Returning from the forest with Thokk’s soul

GOD-48 starts the slot 8 Viking in the village with the original mace,
armor and soul ring. The route tracks Thokk’s position each turn without
moving her or clearing the forest. It saves immediately after the kill,
removes the ring on the first action after reload and walks back to the
starting square. A second reload checks that the ring still holds Thokk
and Balder has yet to appear.

The same Viking spends 60 gold on Mead and takes Traveling from a
defeated Kobold. Reading while confused leads to Asgard. The Viking
enters the fortress, finds another Traveling scroll, a cure and a wishing
wand, then wishes for Insulation, Mead and Invulnerability. The second
confused journey reaches Hela in Niflheim. She takes the ring as the
Viking drinks the cure on turn 601. Reload confirms Balder is free,
940 gold remains and the wand has one charge left.

The two destination rolls (393 and 368) were selected to bypass Gioll.
This tests a possible route and its costs. It does not estimate a typical
player’s chances of reaching Hela.

### Returning from opposite banks of the Vid River

LAND-23 uses the Blacksmith’s purchases from LOST-13 and saves at the
Crossroads. Two selected rolls at the blue disk reach field (3, 7) on
turn 122. Each trip uses one 600-gold Recall scroll and leaves 62 gold.

| Landing | Access to the Strange Herb at (34, 16) | Turn back home | Satiety |
| --- | --- | --- | --- |
| (14, 17) | No walking route. Read Recall immediately. | 123 | 2,127 |
| (63, 16) | A Bandit collects it before the Blacksmith arrives. | 170 | 2,080 |

The route uses known positions. The extra 47 turns cost 47 satiety.
These examples show that Recall works on both banks. They do not
establish how often either landing occurs or whether Recall is necessary.

### Completing a second delivery in the same world

GOD-48 continues from the reload after Balder’s release. The Viking
spends the last wish on a glass ocarina. The first performance teaches
Musical Acuity in Niflheim. The replay checks that each later destination
appears on the visited lands menu before playing.

At the fortress the Viking blesses Time Stop and six Strength potions.
Strength rises from 18 to 33. Levitation and Phasing give access to
Gymir’s castle. With Time Stop active, the starting mace defeats Gymir
in 47 swings. The Viking recovers Mimming on turn 814, delivers it to
Freyr on turn 840 and walks back to the village starting square on
turn 844. Reload checks both deliveries, the spent wand, consumed
supplies and intact Bifrost. The route uses selected landing rolls,
a selected Levitation lesson and known supply locations.

### Recharging the wand for Tyr’s delivery

After the second delivery in GOD-48, the Viking returns to the fortress.
Two Recharging scrolls give the empty wand one wish each. The Viking
asks for a platinum anvil and a ring of invisibility. Levitation from
the previous trip still works, and a Phasing potion lets the Viking
cross the wall around the Armory stairs. Eitri takes the platinum anvil
on turn 1,016. Tyr receives the Dwarven Arm on turn 1,027.

Back in the village on turn 1,031, the Viking has 57 HP and 940 gold.
The third reload at home checks all three deliveries in the same world.
The route uses known positions and selected ocarina landings.

### Resolving wish names

WISH-05 checks that an exact localized item name takes priority over
a partial match. Previously, asking for an anvil gave a platinum anvil
because that name appeared first. The same overlap affected diamond,
shield and sword. Database order still breaks ties among identical
names. Without an exact match the existing partial lookup still runs.
Quest substitutions and charge costs are unchanged.

### Taking Mjollnir to Thor after Tyr’s delivery

GOD-48 resumes with Fever. The Viking reaches a cure in the fortress
before the deadline and packs another dose. Selling Enchantment at the
Bazaar raises 3,750 gold. Three Eyes cost 3,600 gold, leaving 1,090.
Four Recharging scrolls pay for two more Eyes and two Invulnerability
potions. The Viking uses all five Eyes in Grynr Halls and reloads during
the puzzle. Thor receives Mjollnir on turn 1,305. The spare cure clears
another infection before the Viking returns home. Reload on turn 1,310
confirms four deliveries, no Fever and 1,090 gold.

### Crediting a fatal monster attack

During a separate ocarina landing in Niflheim, an Elle giant’s boulder
killed the Viking but Hela remained the recorded attacker. FOE-35 and
FOE-36 check that the fatal attack receives credit. A hit survived
through Second Life or an ordinary wound preserves earlier credit.
On touch devices the killer’s name appears in Recent messages.

### Taking Gungnir to Odin after Thor’s delivery

In GOD-48 the Viking collects one more Phasing potion from the fortress
and plays the ocarina to the Bazaar. A selected landing at (3, 8) and
a selected potion duration allow 18 steps west into the Temple. After
the three sacrifices, the Viking picks up Gungnir without active
Invulnerability. The route uses no additional wishes.

Odin accepts the spear on turn 1,462. Playing back to the village
leaves Bifrost intact. Reload on turn 1,466 confirms five deliveries,
68 HP and 1,090 gold. Neither crossing Bifrost nor sounding Gjall is
required for this delivery.

### Recovering Gjall and winning after six deliveries

GOD-48 continues from the village on turn 1,466. The Viking takes a
Death wand from the fortress and levitates over the water in Mimer’s
Well. Moving around the rocks opens a diagonal shot at Aspenth. One
charge kills him on turn 1,566. The Viking picks up Gjall and leaves
the well without sounding it.

One fortress wish buys a ring of ashes for the crossing of Bifrost.
Heimdall accepts Gjall on turn 1,693 and the battle begins. Slot 15
preserves all six deliveries, 1,090 gold, eight Death charges and
three wishes. After 26 more turns the engine reports victory with the
Viking alive and all five attackers destroyed. The route uses selected
rolls and map knowledge. It demonstrates a possible win, without
estimating how often a player will win.

### Six deliveries through the shared touch controls

Run `./dev_info/check-touch-routes.sh` for the engine tests and shared
replays. The [Viking replay](../project/net11/Mobile/README.md#thokk-through-touch-controls)
uses the same starting hero and a different sequence of moves. It uses
map knowledge and selected rolls. It supplies no items or casualties.

After delivering Gungnir, the Viking returns home on turn 1,388.
In Mimer’s Well, six waits yield a clear shot south at Aspenth. The
Viking retrieves Gjall on turn 1,491 and delivers it to Heimdall on
turn 1,660. Reload checks the six quest owners, Balder’s presence,
the captured soul, the ring of ashes and the remaining charges.
The Viking wins on turn 1,689. All five attackers are destroyed.
Both the status message and Character retain the result on restart.
The optional turn 1,688 export exercises the last action separately
from the staged victory and defeat checks.

### Returning from the Crypt through touch controls

The SHOP-12 Blacksmith takes the Deep Caves checkpoint on turn 2,819.
The generated Vampire carrying the Knowledge Helm is undead. The melee
menu must include it when adjacent and visible. When it leaves sight,
the replay waits. The Blacksmith picks up the helm on turn 2,879 and
returns to Midgard. Two runs reached the surface on turns 3,011 and
3,044. Reload preserves the helm, Platinum
Anvil and one unused Phasing dose. The replay uses selected rolls and
map knowledge. No items or transfers are supplied.

### Buying five Eyes without wishes

SHOP-16 selects a Bazaar with five Eyes of Sertrud in stock. The Viking
reaches the fortress as in LOST-17, takes two Enchantment scrolls,
Traveling, Curing and Recall, and returns to the village. Another Mead
and confused Traveling lead to the Bazaar with 622 gold. Selling the
two scrolls for 7,500 pays for five Eyes at 1,200 each.

Reload checks all five Eyes, 2,122 gold, no debt, no Eyes left on the
shop floor and the soul ring still equipped. This proves acquisition
in a favorable world. It does not prove a safe exit from the Bazaar
or guarantee sufficient stock in other worlds.

SHOP-17 selects a Bazaar with only two Eyes. The Viking sells the
scrolls in the village, buys one Eye and waits outside for fresh stock.
Reload after each of the three village purchases checks the number of
Eyes and the remaining purse. The final two purchases leave the same
five Eyes and 2,122 gold as SHOP-16. Neither route uses wishes.
Stock timing and Recall landings are selected for these examples.

SHOP-18 tests a smith returning from outside while a shield remains
unpaid. He can enter, but both intact doors close again before the next
player move. The mixed touch route also checks the Conjurer's return
while the Viking owes 1,200 gold for the first Eye.

SHOP-19 reserves the fortress Transport scroll for the journey home.
After the five-Eye Bazaar purchase and reload, reading Transport costs
one turn. The engine and touch drivers verify the village landing,
five Eyes, 2,122 gold, no debt and the equipped soul ring after reload.
The scroll is consumed. Recall inside the Bazaar would kill the Viking.
The trip depends on finding both the scroll and sufficient stock.

GOD-50 continues from the paid return in SHOP-19. The Viking buys Mead
and Traveling, revisits the fortress and brings a blessed Time Stop
scroll and an ordinary reserve into Grynr Halls. Place one Eye in each pit, reloading partway
through. Recover Mjollnir and return to Thor. After another reload,
Thor must hold the hammer. The Viking keeps one ordinary Time Stop
and one Blessing scroll. Engine and touch use selected shop and
travel rolls and knowledge of pit and trap locations. It requires no
wishes or supplied equipment.

### Illusory Self after reload (#158)

SPELL-10 uses a generated Conjurer and selected lesson and travel rolls.
It reaches the fortress with purchased supplies, keeps the starting
Knowledge scroll and uses two found scrolls and two found potions.
The touch replay checks that the copy still counts as an illusion after
reload. RecallTests also checks two consecutive saves, an empty clone
inventory and an escort goal pointing to the player outside the party.

Before the gear fix, class initialization equipped an invisibility item
and discarded it without clearing its effect. The copy could be invisible
until reload despite carrying nothing. SPELL-10 checks for empty body
slots and no invisibility from starting gear. SPELL-11 compares the
illusion with an ordinary clone on death. SPELL-12 and SPELL-13 exercise
temporary forms, flooding and named ghosts in the same save format.

Terrain saves with illusions use RGT 1.29. Earlier saves have no marker
for an illusion, so loading them cannot identify a previously lost copy.
The player file and saves without illusions keep their existing formats.

## Returning weapons and field boundaries

ITEM-66 through ITEM-69 stage level and Strength around the thresholds on
pages 21–22. They measure melee and thrown damage, the cost of direct item
use, and return after a hit, miss or wall impact. The differences in #160
remain open. Across a field edge, verify that Mjollnir and Gungnir stay with
the thrower and a flint knife lands in the next field. Count each weapon
again after reload to catch duplicate ownership (#159).

## Projectile range and inventory

ITEM-98 through ITEM-101 compare actual contact at the limit and one tile
farther at Strength 18. A single arrow or bolt reaches 14 tiles. With 24
rounds, arrows reach 11 and bolts reach 8. A single spear reaches 7 and a
single knife reaches 9. Stacks of ten reduce these to 3 and 6. Every attempt
uses one projectile and one turn. The thrower is recorded as the last
attacker even when the accuracy roll misses.

These comparisons retain the [Java stack weight rule](fixtures/ab/README.txt)
pending [#166](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/166).
ITEM-94 through ITEM-96 check training and damage separately.

## Next milestones

1. Check alternate artifact landings and routes back to the village.
2. The [human Midgard checklist](playability-acceptance.txt) remains deferred. Audio quality, content and soundtrack review are also deferred.
