# Strategy guide coverage

[Tracking issue #111](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/111) · [Test groups](#test-groups) · [Chapter review](#chapter-review) · [Named entries](#named-entries) · [Catalog reconciliation](#catalog-reconciliation)

Use this page to find the next untested interaction and record what the C# remake supports. The [case register](guide-cases.md) holds individual experiments and their test methods. The [gameplay matrix](gameplay-test-matrix.md) records integration and route evidence. The [gameplay rules](gameplay-rules.md) record decisions about how the remake should play.

The source is Boyd and Vawter’s *Ragnarok Strategy Guide*. Use printed pages throughout. Add two for the PDF viewer. See [guide notes](strategy-guide-tests.md) for the local edition and checksum. Page 1 is introductory. Evaluate the guide’s claims under the [test policy](test-oracle-policy.txt).

## How to update this page

1. Start with a progression blocker or a risk to saves and items. Pick the first open group that fits the work. Inspect nearby cases and unlinked fixtures before writing another test.
2. Give each distinct behavior a stable case ID in the [case register](guide-cases.md). Record an action, a contrasting control, the expected state change and its cost. Check reloads where state persists. Split independent claims even when they share a guide heading.
3. Update the relevant row here with the case IDs, status and any issue or decision. Keep the **whole heading** open until all its claims have a disposition. For mixed outcomes, list exceptions alongside the relevant IDs.
4. Run `python3 dev_info/guide_cases.py --check` and use `python3 dev_info/guide_cases.py --report PATH/TO/headless.log` on the combined run. Verify each claimed outcome against the published build. A passing test may demonstrate a known defect.
5. Check a group in #111 when all its comparisons have evidence or a documented disposition. Use separate tickets only for actionable defects, missing features worth implementing, owner decisions or substantial multi-wave work. Reuse existing tickets.

| Status | Meaning |
|---|---|
| Unreviewed | The full scope still needs review, even if related tests exist. |
| Planned | A comparison is defined and awaits evidence. |
| Verified | Linked tests demonstrate the intended result on the published branch. |
| Defect | A reproducible failure has a linked issue. |
| Decision needed | Evidence leaves a rule for the owner to decide. |
| Intentional difference | An approved remake rule explains a difference from the guide. Link the rule and its evidence. |
| Deferred | Record why and when to revisit. |
| Unsupported | Inspection confirms the mechanic is absent. A missing name match alone is insufficient. |

## Test groups

Continue with G23 unless a more urgent case fits the current route. G01–G24 correspond to the issue checklist. The last column points to related cases or tickets to inspect first. Those references may cover only the control. Add new groups as the chapter review uncovers them.

### Progression and irreversible outcomes

| ID | Pages | Comparison | Status | Starting points |
|---|---|---|---|---|
| G01 | 57, 59 | **Mixed Temple choices.** Release one captive and sacrifice two, then reverse the order. Compare with the two all-or-nothing routes. Track each captive, count obtainable spears and check the hand-in and journal after reload. | Verified | [GOD-14 and GOD-15](strategy-guide-tests.md) with GOD-04 and GOD-05. The first release summons Vidur immediately. Both mixed routes deliver one spear to Odin. The [Java comparison](fixtures/ab/README.txt) covers decision order and drops. |
| G02 | 41, 57 | **Balder and Thokk.** Keep the soul ring on through a second kill versus taking it off. Check which soul survives and whether Hela can still accept the ring. | Verified | [GOD-01 and GOD-16](strategy-guide-tests.md). Removing the ring before killing the rat frees Balder. Removing it afterward preserves the rat soul and Hela refuses. Both states survive reload. |
| G03 | 43, 57–59 | **Quest items in a red bag.** Extend the existing packed hammer control to the horn, spear, arm, sword and occupied soul ring. Unpack each near its recipient and verify one transfer, including after a reload. | Verified | [GOD-18](strategy-guide-tests.md) and loose control GOD-10. Each recipient waits until the gift leaves the bag. All six deliveries persist, including Thokk’s soul. See the [earned hammer](../project/NWR.Tests/Quests/QuestAcquisitionTests.cs) and [Java spear](fixtures/ab/README.txt). |
| G04 | 58 | **Tyr’s arm.** Walk into Nidavellir from the previous field. Compare revealing the staircase with Cartography and finding it without the scroll. Track the guards, anvil exchange and return. | Verified | [GOD-19 and GOD-20](strategy-guide-tests.md) enter from the north. Invisibility lets the hero pass Uorik twice while Ethereality allows passage through the wall. Removing the ring on the stairs proved fatal. GOD-06 covers the separate Tyr hand-in. |
| G05 | 28–29, 44, 54–59 | **Final battle timing.** Vary entry, deliveries and the location of the hero during Time Stop. Check first damage and a single terminal event. | Verified | [GOD-21 to GOD-23](strategy-guide-tests.md) show immediate damage from Midgard and Valhalla. Only local Time Stop pauses Vigrid. The guide’s approximate 80 turns are no guarantee. [Java comparison](fixtures/ab/README.txt) and [#115](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/115). |
| G06 | 39, 43–44, 47, 64 | **Destroyed stairs.** Remove a stair in an isolated save. Compare escape up and down using a pick, tunneling, levitation or rope. Check the return link, party and inventory after crossing. | Verified | [TRAP-08 to TRAP-32](strategy-guide-tests.md) cover both directions, timing, saved work, interruption, Terraforming, Tunneling and safe travel. GOD-04 uses the original Temple rope. See [digging rules](gameplay-rules.md). |
| G07 | 27, 48 | **Switch Bodies.** Compare a stronger target, a weaker target and an empty field. Check identities, equipment, companions and XP. Distinguish this from drinking a Transformation potion. | Decision needed | [FORM-12 to FORM-17](strategy-guide-tests.md) cover the three candidate setups, Confusion, gear, XP and party. Both engines remove the target. The guide describes an exchange. See [#119](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/119) for identity and potion overlap. FORM-03 covers the potion alone. |
| G08 | 8, 43 | **Nymph theft.** Compare loose, worn and bagged valuables, armor, relocation and recovery after reload. | Unsupported | [ITEM-06](strategy-guide-tests.md) checks six adjacent encounters. Neither sex lost gear. No theft handler, stolen item or escape to pursue. See [#120](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/120). |

### Items, food and creatures

| ID | Pages | Comparison | Status | Starting points |
|---|---|---|---|---|
| G09 | 4–5, 24–25, 63 | **Petrifying corpses.** Eat basilisk and cockatrice remains with and without petrification resistance. Compare eating with the existing gaze tests. Record death, stoning, consumption and rescue options. | Verified | [FOOD-03](strategy-guide-tests.md) compares both fatal meals with Hel dragon resistance and Second Life. FOE-01, FOE-02 and CURE-06 distinguish persistent gaze stoning and clay rescue. |
| G10 | 25–26, 39–40, 63 | **Random teleportation.** Compare knilb and nymph meals with a Relocation ring. Remove the ring, reload and check which source remains. | Verified | [FOOD-04 and FOOD-05](strategy-guide-tests.md) separate both meals and the ring across removal, Curing, resistance, Locus Mastery and reload. |
| G11 | 10, 21–23 | **Ruxicon corrosion.** Compare equipped metal, leather and wooden gear with packed controls. Measure attack and armor changes after swapping and reloading. | Unsupported | [FOE-11 and FOE-12](strategy-guide-tests.md) compare real hits and a longbow shot. Gear stayed intact. No corrosion handler was found. See [#123](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/123) and the separate armor comparison in ITEM-11. |
| G12 | 22, 41, 45 | **Black gem and soul ring.** Compare lethal and nonlethal throws, with and without the ring. Check max HP, soul contents and projectile recovery. | Verified | [ITEM-13 and ITEM-57–59](strategy-guide-tests.md) cover the HP reward, capture eligibility, misses and recovery. ITEM-12 and ITEM-60–61 check directed healing and free cancellation. |
| G13 | 41, 49 | **Famine and Draining.** Measure hunger and maximum HP at equal turns before wear, during wear, after removal and after reload. Compare a neutral ring. | Verified | [ITEM-14](strategy-guide-tests.md) confirms extra hunger from Famine. Draining reduces maximum HP while worn. ITEM-20 and ITEM-21 cover lethal hits, Second Life and dropped rings. See [#125](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/125). |
| G14 | 42–43, 50–52 | **Merchant goods in bags.** Pack unpaid goods, unpack, leave the shop and pay. Compare ordinary purchases. Track debt, gold and duplicate charges across a save. | Verified | [SHOP-08](strategy-guide-tests.md) compares loose and packed shields across escape, reload and repayment. See also SHOP-02 and SHOP-04. |
| G15 | 43 | **Disruption horn.** Compare an underground chamber, doorway, outdoors and Bazaar. Check elapsed turns, trapped actors, loose items and remaining exits. | Decision needed | [ITEM-17 to ITEM-19](strategy-guide-tests.md) cover both room positions, two exclusions and reuse. ITEM-23 to ITEM-26 verify room ownership and timers across reloads ([#126](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/126)). Timing, object damage and wear still need a rule. |
| G16 | 44, 47 | **Origami.** Compare dropping and throwing the same folded figure. Verify scroll cost, creature creation, allegiance and no duplicate after reload. Check feature availability first. | Unsupported | [ITEM-22](strategy-guide-tests.md) found a wishable paper funnel. There is no folding action or eligible projectile. Scroll cost and creature allegiance cannot be tested. |

### Spells, powers and world state

| ID | Pages | Comparison | Status | Starting points |
|---|---|---|---|---|
| G17 | 2–3, 34–39 | **Ray defenses.** Send identical rays at normal, resistant, reflecting and absorbing targets. Check the caster, target, next creature, blocking terrain and charge consumption. | Planned | WAND-08 and WAND-10 exercise Death defenses and return range. GOD-24 to GOD-30 cover quest encounters. FOE-16 covers Scyld. GOD-31 to GOD-40 separate kill credit from soul capture on the validation branch. WAND-12 to WAND-14 and SPELL-05 check additional offensive rays under [the approved rules](gameplay-rules.md) in #136. |
| G18 | 34–35, 47 | **Cancellation.** Compare self and enemy targets. Track innate powers, silver mantle bonuses and special attacks after removal and reload. | Planned | WAND-09 and WAND-11 on the validation branch cover ability suppression, Wyvern breath, armor, stacked rings, reload and re-equipping (#135). Verify on master. |
| G19 | 33, 47–48 | **Spell outcomes.** Test Infravision through darkness, Reflect across consecutive rays, Entomb against blocked tiles and Draw Life with weapon or glove controls. Check the actual effect separately from MP spending. | Decision needed | [SPELL-04 to SPELL-08](strategy-guide-tests.md) cover all four costs and outcomes. Effects still need a rule under [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91) |
| G20 | 27–29 | **Extinction.** Choose an ordinary species, a protected one and the hero’s own species in throwaway worlds. Check existing creatures and later generation after reload. | Verified | SCROLL-01 through SCROLL-04 cover all three targets and confused readings. |
| G21 | 31, 58 | **Cartography.** Compare normal, blessed and cursed scrolls. Check known terrain and trap visibility independently across field transitions. | Verified | [LAND-14 and LAND-15](strategy-guide-tests.md) and [Java](fixtures/ab/README.txt). Only blessing reveals hidden traps. A curse erases distant terrain memory but preserves discovery flags. In C# a confused reader still maps this field. |
| G22 | 34, 47–48 | **Borrowed abilities.** Compare a learned skill with one supplied by a creature form. Restore the hero and test each source independently. | Verified | [SKILL-05 and FORM-03](guide-cases.md). Crush damaged a rat after reload. Restoration removed Crush. Learned Diagnosis still reported HP. Each skill cost one turn and no MP. |
| G23 | 52, 60–61 | **Artifact access.** Check placement and extraction in the Crypt, Wasteland, Slaeter’s Sea and Muspelheim. | Planned | LOST-04 and LOST-07 to LOST-10 check the [approved rule](gameplay-rules.md) on the validation branch, including retrieval and reload from staged approaches. LOST-11 tests swimming and sailing to a Sea artifact. LOST-12 completes the voyage from the village and back with a reload at sea. LOST-13 reaches the volcano from the village and escapes with the summit treasure by Recall. LOST-14 starts at the fortress and tests the ocarina trip to Muspelheim with earned supplies and a wish. SHOP-12 branches from the Deep Caves to retrieve the Knowledge Helm from a Vampire in the Crypt using purchased supplies. LAND-09 to LAND-12 and LAND-17 to LAND-19 isolate travel. Verify on master. LOST-15 retreats from a separate island. LOST-16 revisits Muspelheim from another landing and checks all four relics for duplication. LOST-17 reaches the fortress from a fresh village with two purchases, then completes the Muspelheim trip. |
| G24 | 62–64 | **Recovery and isolation.** Compare free and occupied hands when grabbed or trapped. Run a ghost level separately from a clean world and verify the original save stays intact. | Unsupported | TRAP-04 and TRAP-37 to TRAP-42 cover staged obstacles, a phase trap, two melee attackers and pit escape with four equipment setups. No creature hold occurs, so release is unverified ([#134](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/134)). [TRAP-05 to TRAP-07](strategy-guide-tests.md) cover generation, reload, removal, malformed lists and the untouched starting slot. See [save compatibility](test-harness.txt). |

## Chapter review

The initial inventory covers named lists. Review prose, numerical tables, footnotes, alternate solutions and failure branches separately. Record new mechanics in the matching section below or add a row here. A page citation alone leaves the review open.

| Pages | Remaining work | Starting points | Status |
|---|---|---|---|
| 2–17 | Reconcile creature categories and stat tables with actual attacks, immunity, allegiance and special triggers. Check exceptions in table notes. | G08, G11, G17, G18, FOE-01 to FOE-12 | Unreviewed |
| 18–26 | Check melee and throwing calculations at boundaries, equipment slots, food, corpse effects and survival. | G09–G13, FOOD-01 to FOOD-05, ITEM-11 to ITEM-14 | Unreviewed |
| 27–41 | Track blessing, curses, confusion, use costs, targeting, self-hits, cancellation and combinations across magic items. Include the cancellation targets on p. 35 and wish exceptions on p. 37. | G07, G17–G21, WISH-01 to WISH-04. Page 35 lists Ruxicon corrosion as a Cancellation target. See G11. | Unreviewed |
| 42–45 | Check tools, ownership, crafted figures, containers, quest exceptions and breakage. | GOD-18, G03, G06, G12, G14–G16, ITEM-22 to ITEM-26 | Unreviewed |
| 46–52 | Compare profession progression, innate vs learned powers, ability sources, training, XP and shop tactics. | G12 (p. 48 lists black gems for HP growth), G14, G19, G22, CLASS-02, CLASS-03, BUILD-04, SHOP-06 and SHOP-07 | Unreviewed |
| 53–56 | Test travel restrictions, demons, bridge collapse, protections and return routes. | LAND-02 to LAND-08, LAND-13, G05 and #115 | Unreviewed |
| 57–59 | Trace all six deliveries from acquisition to hand-in. Check refusal, alternative paths, order, ally deaths, journal persistence, victory and defeat. | G01–G05, GOD-01 to GOD-23 | Unreviewed |
| 60–61 | Check artifact selection, duplicates, access, extraction and safe return across world seeds. | G23 | Unreviewed |
| 62–64 | Compare cures, timing, transformations, fatal transitions, ghost levels and recovery from traps. | G06, G09, G10, G24, CURE-01 to CURE-09, TRAP-04 to TRAP-36 | Unreviewed |

### Spell outcomes

The guide mentions spellcasting on p. 47 and describes particular uses elsewhere. These six commands come from the C# [effect catalog](fixtures/catalogs/effects.json), selecting entries with both requirements below 255. SPELL-04 checks command costs across all six. Record their effects independently.

| Command | Skill / MP | Behavior | Status | Evidence or open question |
|---|---|---|---|---|
| Set Recall | 1 / 1 | Short mana preserves the earlier mark through reload. | Verified | SPELL-01 |
| Illusory Self | 3 / 6 | Crossing the MP threshold produces one escort. | Verified | SPELL-02 and SPELL-09 to SPELL-13. Check expiry separately. The generated route checks two lessons, both potions and an unequipped copy. See [#158](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/158) for the reload fix on the validation branch. |
| Infravision | 4 / 12 | Neither spell nor amulet lets the hero see Guardians farther away in the dark Temple. Check range and map visibility separately. | Decision needed | SPELL-04, SPELL-06, G19, [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91) |
| Reflect | 5 / 11 | Both Fire shots and a melee hit damage the caster. Granting RayReflect redirects both shots. | Decision needed | SPELL-05, SPELL-07, G19, [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91) |
| Entomb | 7 / 13 | Open floor, a rat on the floor and solid rock stay unchanged. | Decision needed | SPELL-08, G19, [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91) |
| Draw Life | 9 / 11 | The caster gains neither current nor maximum HP with bare hands, gloves or a mace. Only the subsequent hit hurts the target. | Decision needed | SPELL-04, G19, [#91](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/91) |

## Named entries

The initial pass indexed **485 headings**. These include uses of the same object in different contexts, such as fighting a dragon and eating its corpse. A heading can contain several claims. Do not divide the number of passing tests by the number of headings.

Each table starts with the printed heading and a candidate C# identifier. For a corpse, the identifier describes its species. Check aliases, grouped entries and special cases in play. Expand sections below to review individual rows. The last column points to related experiments, including partial checks.

<details>
<summary>Creatures (154)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 4 | Adventurer | `Adventurer` | Unreviewed | — |
| 4 | Air ghola | `AirGhola` | Unreviewed | — |
| 4 | Anssk | `Anssk` | Unreviewed | — |
| 4 | Anti-jag | Check name | Unreviewed | — |
| 4 | Anxarcule | `Anxarcule` | Unreviewed | — |
| 4 | Archer | `Archer` | Unreviewed | FOE-17, SHOP-09. The Archer can collect the player’s arrow. |
| 4 | Archmage | `Archmage` | Unreviewed | — |
| 4 | Aspenth | `Aspenth` | Unreviewed | GOD-12 |
| 4 | Bandit | `Bandit` | Unreviewed | — |
| 4 | Bartan | `Bartan` | Unreviewed | — |
| 4 | Bartok | `Bartok` | Unreviewed | — |
| 4 | Basilisk | `Basilisk` | Unreviewed | FOOD-03 covers only eating. Compare gaze, breath and mirror shield damage separately. |
| 4 | Bear | `Bear` | Unreviewed | — |
| 4 | Berserker | `Berserker` | Unreviewed | — |
| 4 | Bloodslug | `Bloodslug` | Unreviewed | — |
| 4 | Blue wisp | `BlueWisp` | Unreviewed | — |
| 5 | Blur | `Blur` | Unreviewed | — |
| 5 | Borgon vile | `BorgonVile` | Unreviewed | — |
| 5 | Breeder | `Breeder` | Unreviewed | — |
| 5 | Breleor | `Breleor` | Unreviewed | — |
| 5 | Brown bat | `BrownBat` | Unreviewed | — |
| 5 | Chameleon | `Chameleon` | Unreviewed | — |
| 5 | Cockatrice | `Cockatrice` | Decision needed | FOE-01, FOE-02 and FOOD-03 cover gaze and food. FOE-37 finds pickup safe with or without gauntlets and no equip option. Resolve corpse handling and unarmed attacks in [#177](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/177). |
| 5 | Corpse | `Corpse` | Unreviewed | — |
| 5 | Draugr | `Draugr` | Unreviewed | — |
| 5 | Dreg | `Dreg` | Unreviewed | — |
| 5 | Dwarf | `Dwarf` | Unreviewed | — |
| 5 | Edgewort | `Edgewort` | Unreviewed | — |
| 5 | Eitri | `Eitri` | Planned | GOD-06, GOD-19. Check the remaining dialogue separately. |
| 5 | Elcich | `Elcich` | Unreviewed | — |
| 5 | Elgar | `Elgar` | Unreviewed | — |
| 5 | Elle giant | `ElleGiant` | Unreviewed | FOE-13 |
| 5 | Emanon | `Emanon` | Unreviewed | — |
| 5 | Enchantress | `Enchantress` | Unreviewed | — |
| 6 | Faleryn | `Faleryn` | Unreviewed | — |
| 6 | Fire dragon | `FireDragon` | Unreviewed | — |
| 6 | Fire giant | `FireGiant` | Unreviewed | — |
| 6 | Frost bat | `FrostBat` | Unreviewed | — |
| 6 | Fyleisch | `Fyleisch` | Unreviewed | — |
| 6 | Gas ball | `GasBall` | Unreviewed | — |
| 6 | Ghost | `Ghost` | Unreviewed | — |
| 6 | Giant squid | `GiantSquid` | Unreviewed | — |
| 6 | Gibberer | `Gibberer` | Unreviewed | — |
| 6 | Glard | `Glard` | Unreviewed | — |
| 6 | Gnome | `Gnome` | Unreviewed | — |
| 6 | Gorm | `Gorm` | Unreviewed | — |
| 6 | Grange pawn | `GrangePawn` | Unreviewed | — |
| 6 | Grey terror | `GreyTerror` | Unreviewed | — |
| 6 | Guardian | `Guardian` | Unreviewed | — |
| 6 | Gulveig | `Gulveig` | Unreviewed | — |
| 6 | Gymir | `Gymir` | Unreviewed | GOD-07 |
| 6 | Halcyon | `Halcyon` | Unreviewed | — |
| 6 | Harbard | `Harbard` | Unreviewed | LAND-20 to LAND-22 compare Phasing, Invisibility and cold protection. |
| 7 | Hatchetfish | `Hatchetfish` | Unreviewed | — |
| 7 | Hel dragon | `HelDragon` | Unreviewed | — |
| 7 | Hela | `Hela` | Planned | GOD-01, GOD-16, G02 |
| 7 | Hill giant | `HillGiant` | Unreviewed | SKILL-05, FOE-09, FOE-10, [#106](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/106) |
| 7 | Homunculus | `Homunculus` | Unreviewed | — |
| 7 | Hreset | `Hreset` | Unreviewed | — |
| 7 | Hrygar | `Hrygar` | Unreviewed | — |
| 7 | Ice dragon | `IceDragon` | Unreviewed | — |
| 7 | Ice sphere | `IceSphere` | Unreviewed | — |
| 7 | Illusion | Check name | Unreviewed | — |
| 7 | Imp | `Imp` | Unreviewed | — |
| 7 | Iridorn | `Iridorn` | Unreviewed | — |
| 7 | Items | Check name | Unreviewed | — |
| 7 | Ivy creeper | `IvyCreeper` | Unreviewed | — |
| 7 | Jacchus | `Jacchus` | Unreviewed | — |
| 7 | Jagrèdin | `Jagredin` | Unreviewed | — |
| 7 | Kalvin | `Kalvin` | Unreviewed | — |
| 8 | Knell bird | `KnellBird` | Unreviewed | — |
| 8 | Knilb | `Knilb` | Unreviewed | — |
| 8 | Kobold | `Kobold` | Unreviewed | — |
| 8 | Konr Rig | `KonrRig` | Unreviewed | — |
| 8 | Lacunar | `Lacunar` | Unreviewed | — |
| 8 | Li-Krin | `LiKrin` | Unreviewed | — |
| 8 | Lorkesth | `Lorkesth` | Unreviewed | — |
| 8 | Lower dwarf | `LowerDwarf` | Unreviewed | — |
| 8 | Magician | `Magician` | Unreviewed | — |
| 8 | Migdnart | `Migdnart` | Unreviewed | — |
| 8 | Minion | `Minion` | Unreviewed | — |
| 8 | Moleman | `Moleman` | Unreviewed | — |
| 8 | Morph | `Morph` | Unreviewed | — |
| 8 | Mudman | `Mudman` | Unreviewed | — |
| 8 | Nidhogg | `Nidhogg` | Unreviewed | — |
| 8 | Nidslacr | `Nidslacr` | Unreviewed | — |
| 8 | Nymph | `Nymph` | Unsupported | G08 and ITEM-06. No charm, theft or escape handler (#120). Corpse effects remain separate. |
| 8 | Ogre | `Ogre` | Unreviewed | — |
| 8 | Orc | `Orc` | Unreviewed | — |
| 8 | Pale moss | `PaleMoss` | Unreviewed | — |
| 9 | Pelgrat | `Pelgrat` | Unreviewed | — |
| 9 | Phantom asp | `PhantomAsp` | Unreviewed | — |
| 9 | Phausq | `Phausq` | Unreviewed | — |
| 9 | Plog | `Plog` | Unreviewed | — |
| 9 | Preden | `Preden` | Unreviewed | — |
| 9 | Pyrta ath | `PyrtaAth` | Unreviewed | — |
| 9 | Qivuit | `Qivuit` | Unreviewed | — |
| 9 | Ramapith | `Ramapith` | Unreviewed | — |
| 9 | Ranger | `Ranger` | Unreviewed | — |
| 9 | Rashok | `Rashok` | Unreviewed | — |
| 9 | Rat | `Rat` | Unreviewed | — |
| 9 | Raven | `Raven` | Unreviewed | — |
| 9 | Red ooze | `RedOoze` | Unsupported | TRAP-37 checks free movement and removal of the false hold warning (#134). |
| 9 | Retchweed | `Retchweed` | Unreviewed | — |
| 9 | Roc | `Roc` | Unreviewed | TRAP-39 tests movement after melee only. |
| 9 | Rodent | Check name | Unreviewed | — |
| 10 | Rock giant | `RockGiant` | Unreviewed | — |
| 10 | Ruxicon | `Ruxicon` | Unreviewed | G11, FOE-11 and FOE-12 found no corrosion. The p. 15 combat table remains open. |
| 10 | Sandiff | `Sandiff` | Unreviewed | — |
| 10 | Scyld | `Scyld` | Unreviewed | FOE-15, FOE-16 |
| 10 | Secitt | `Secitt` | Unreviewed | — |
| 10 | Sentinel | `Sentinel` | Unreviewed | — |
| 10 | Serpent | `Serpent` | Unreviewed | — |
| 10 | Shade | `Shade` | Unreviewed | — |
| 10 | Shadow | `Shadow` | Unreviewed | — |
| 10 | Shadow dog | `ShadowDog` | Unreviewed | — |
| 10 | Slinn | `Slinn` | Unreviewed | FOE-14 |
| 10 | Sorcerer | `Sorcerer` | Unreviewed | — |
| 10 | Spirit | `Spirit` | Unreviewed | — |
| 10 | Stalker | `Stalker` | Unreviewed | — |
| 10 | Stun jelly | `StunJelly` | Unreviewed | — |
| 10 | Stun worm | `StunWorm` | Unreviewed | — |
| 10 | Summoner | `Summoner` | Unreviewed | — |
| 10 | Swordsman | `Swordsman` | Unreviewed | — |
| 11 | Terrain | Check name | Unreviewed | — |
| 11 | Thokk | `Thokk` | Planned | GOD-01, GOD-16, FORM-07, G02 |
| 11 | Timemaster | `TimeMaster` | Unreviewed | — |
| 11 | Trader | `Trader` | Unreviewed | — |
| 11 | Troll | `Troll` | Unreviewed | — |
| 11 | Ull | `Ull` | Unreviewed | — |
| 11 | Uorik | `Uorik` | Planned | GOD-19, GOD-20. Check other approaches and a fight separately. |
| 11 | Valkyrie | `Valkyrie` | Unreviewed | — |
| 11 | Vampire | `Vampire` | Unreviewed | — |
| 11 | Vanisher | `Vanisher` | Unreviewed | — |
| 11 | Vanseril | `Vanseril` | Unreviewed | LAND-08 |
| 11 | Vidur | `Vidur` | Unreviewed | GOD-05, GOD-14, GOD-15 |
| 11 | Warrior | `Warrior` | Unreviewed | — |
| 11 | Watcher | Check name | Unreviewed | — |
| 11 | Weird fume | `WeirdFume` | Unreviewed | BODY-02 to BODY-04, [#100](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/100) FOE-18 to FOE-20. |
| 12 | Werewolf | `Werewolf` | Unreviewed | FOE-04 |
| 12 | Whale | `Whale` | Unreviewed | — |
| 12 | Wier | `Wier` | Unreviewed | — |
| 12 | Wight | `Wight` | Unreviewed | — |
| 12 | Wild boar | `WildBoar` | Unreviewed | — |
| 12 | Wild dog | `WildDog` | Unreviewed | — |
| 12 | Wizard | `Wizard` | Unreviewed | — |
| 12 | Womera | `Womera` | Unreviewed | — |
| 12 | Wood dwarf | `WoodDwarf` | Unreviewed | — |
| 12 | Wraith | `Wraith` | Unreviewed | — |
| 12 | Wyvern | `Wyvern` | Unreviewed | FOE-08 |
| 12 | Xyxort | `Xyxort` | Unreviewed | — |
| 12 | Yapok | `Yapok` | Unreviewed | — |
| 12 | Yeti | `Yeti` | Unreviewed | — |
| 12 | Zardon | `Zardon` | Unreviewed | — |

</details>

<details>
<summary>Amulets (6)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 18 | Holding | `Amulet_Holding` | Unreviewed | — |
| 18 | Ethereality | `Amulet_Ethereality` | Planned | LOST-02, GOD-19, GOD-20 |
| 18 | Might | `Amulet_Might` | Unreviewed | LOST-01 |
| 18 | Eternal life | `Amulet_Eternal_Life` | Unreviewed | — |
| 18 | Quickening | `Amulet_Quickening` | Verified | ITEM-04, ITEM-07 to ITEM-10 and GOD-03 cover speed, wear, conversion, ownership, curses and the pit. |
| 18 | Eye of Sertrud | `Amulet_SertrudEye` | Verified | GOD-02 and GOD-03 compare existing and converted Eyes in the pits. SHOP-16, SHOP-17, SHOP-19 and GOD-50 cover buying five Eyes and returning with Transport. See LAND-13 and [#110](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/110) |

</details>

<details>
<summary>Weapon uses (28)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 21 | Hela's Scythe | `Scythe` | Decision needed | ITEM-80 and ITEM-87. Generated Hela carries and drops no scythe before or after the exchange. A staged copy adds 60–360. A wish yields a black sword. See [#163](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/163). |
| 21 | Mimming | `Mimming` | Decision needed | ITEM-72. Melee damage matches. Freyr accepts the equipped sword. Wielding works at 29/29. See [#161](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/161). |
| 21 | Gungnir (wielded) | `Gungnir` | Decision needed | ITEM-70 and ITEM-71. Melee damage matches. Odin accepts the equipped spear. Wielding works at 34/34. See [#161](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/161). |
| 21 | Mjollnir (wielded) | `Mjollnir` | Decision needed | ITEM-66 and ITEM-67. Base damage matches. No level or Strength gate at 19 and no lightning command. See [#160](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/160). |
| 21 | Runesword | `Runesword` | Deferred | ITEM-86. Both skill levels can forge the sword. Its base is 18–45. Revisit the master requirement when profession mastery is defined in [#101](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/101). |
| 21 | Katana | Check name | Unsupported | ITEM-84 and ITEM-85. No named katana or Weaponmaster. `Sword_4` matches 13–25. Both swords gain accuracy with training. Identity remains unconfirmed. |
| 21 | Trident | `Trident` | Planned | ITEM-81. Base 8–31 matches after reload. Verify on master. |
| 21 | War hammer | `WarHammer` | Planned | ITEM-82 and ITEM-88. Base 11–20. Plate remains intact and training reduces damage as with a mace. The description gives no armor destruction rule. Verify on master. |
| 21 | Battle axe | `BattleAxe` | Planned | ITEM-81. Base 7–22 matches after reload. Verify on master. |
| 21 | Barbed whip | `BarbedWhip` | Decision needed | ITEM-92. Recharging works. Melee consumes no charges and has no submission or surrender roll. See [#162](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/162). |
| 21 | Ivory staff | `IvoryStaff` | Decision needed | ITEM-78 and ITEM-79. Magical contact works. No extra damage against the vampire. See [#162](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/162). |
| 21 | Phaseblade | `Phaseblade` | Decision needed | ITEM-75. Phasing reduces hit chance without adding damage. See [#162](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/162). |
| 21 | Silver sword | `SilverSword` | Decision needed | ITEM-76 and ITEM-77. Only lethal physical damage kills the werewolf. See [#162](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/162). |
| 22 | Sai | `Sai` | Decision needed | ITEM-89 and ITEM-90. Spear training improves accuracy. Damage remains 4–13 plus base and the troll keeps both attacks. See [#162](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/162). |
| 22 | Spear (wielded) | `CrudeSpear` | Planned | ITEM-82. Base 5–8 matches. Verify on master. |
| 22 | Mace | `Mace` | Unreviewed | ITEM-83. Base 2–8 matches. GOD-12 and FOE-11. Described as wood with spikes, tagged `mk_None`. |
| 22 | Black sword | `BlackSword` | Decision needed | ITEM-91. The substitute is removable and adds no damage. No self-harm on either hit or miss. See [#164](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/164). |
| 22 | Long bow/arrow | `LongBow`, `Arrow` | Decision needed | ITEM-94. Arrow base 1–5. Accuracy improves with training. See #165, FOE-06, FOE-12, FOE-17 and SHOP-09. ITEM-98 checks stack range ([#166](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/166)). |
| 22 | Crossbow/bolt | `CrossBow`, `Bolt` | Decision needed | ITEM-94 and FOE-17. Same damage and higher accuracy than the long bow. See [#165](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/165). ITEM-99 checks stack range ([#166](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/166)). |
| 22 | Shuriken | — | Unsupported | Neither throwing stars nor blue stars occur among the throwable items. BlueRock has zero base damage and no equipment slot. There is no star skill or multiple-star shot. |
| 22 | Boomerang | — | Unsupported | Only Gungnir and Mjollnir carry the return flag used by Projectile. Neither matches the listed 1–7 weapon. See ITEM-69 for field crossings. |
| 22 | Spear (thrown) | `CrudeSpear` | Decision needed | ITEM-95 and FOE-07. Base 5–8. Marksman trains on hits. See #165. ITEM-100 checks stack range ([#166](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/166)). |
| 22 | Net | `Net` | Planned | ITEM-93. Zero base damage. A physical hit adds the stat bonus. Even a miss on contact holds the rat for the rolled duration. ITEM-05 checks enchantment. Verify on master. |
| 22 | Flask | `Flask` | Unsupported | ITEM-97. A flask is a container without the throw flag. No liquid-fire projectile matches the entry. |
| 22 | Black gem | `BlackGem` | Verified | G12, ITEM-12 and ITEM-13, [#122](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/122) |
| 22 | Gungnir (thrown) | `Gungnir` | Decision needed | ITEM-69, ITEM-73 and ITEM-74. Returns even across fields. Throws below 35 use melee base damage. Spear training affects accuracy. See [#161](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/161). |
| 22 | Mjollnir (thrown) | `Mjollnir` | Decision needed | ITEM-68 and ITEM-69. Returns after impact. The remake uses melee base damage and allows throws below the listed thresholds. See [#160](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/160). |
| 22 | Knife | `FlintKnife` | Decision needed | ITEM-96 and FOE-07. Base 1–5. Marksman trains on hits. See #165. ITEM-101 checks stack range ([#166](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/166)). |

</details>

<details>
<summary>Armor (26)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 23 | War vest | `WarVest` | Decision needed | ITEM-106 and ITEM-107. Adds 21 AC and accelerates healing. Poison and missing parts persist. LOST-01 See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Mithril mail | `MithrilMail` | Decision needed | ITEM-103. Adds 11 AC. Weighs one. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Plate mail | `PlateMail` | Decision needed | ITEM-103. Adds 8 AC. ITEM-11 and ITEM-15 check enchantment and recovery after transformation. See [#124](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/124). [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Banded mail | `BandedMail` | Decision needed | ITEM-103. Adds 7 AC. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Chain mail | `ChainMail` | Decision needed | ITEM-103. Adds 6 AC. ITEM-11 and ITEM-15 check enchantment and recovery after transformation. See [#124](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/124). [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Scale mail | `ScaleMail` | Decision needed | ITEM-103. Adds 4 AC. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Leather armor | `LeatherArmor` | Decision needed | ITEM-103. Adds 2 AC. ITEM-11 and ITEM-15 check enchantment and recovery after transformation. See [#124](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/124). [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Helm of knowledge | `KnowledgeHelm` | Decision needed | ITEM-109. Adds 31 AC. The same rolls teach the same lessons without the helm. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Disperser helm | `DisperserHelm` | Decision needed | ITEM-110 and ITEM-111. Distinct name before identification. No psionic resistance. See [#168](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/168). |
| 23 | Helmet | `Helmet` | Decision needed | ITEM-102, ITEM-110 and ITEM-111. Adds 2 AC. Shares artwork with the disperser helm. See #167 and #168. |
| 23 | Blazing cape | `BlazingCape` | Decision needed | ITEM-115, LOST-05 and LOST-06. Occupies the head slot and adds 1 AC. Does not light a dark cave. See #167. |
| 23 | Silver mantle | `SilverMantle` | Decision needed | ITEM-116 and G18. Adds 1 AC. Neither fire source was blocked. Native enemy magic remains open. See #167. |
| 23 | Holocaust cloak | `HolocaustCloak` | Decision needed | ITEM-116. Adds 4 AC. Prevents trap burns and damage but leaves wand damage unchanged. See #167. |
| 23 | Grey cloak | `GreyCloak` | Decision needed | ITEM-114. Camouflage works against a Hill Giant unless it has Sixth Sense. Adds 2 AC. See #167. |
| 23 | Mirror shield | `MirrorShield` | Decision needed | ITEM-113. Adds 6 AC. Basilisk poison leaves the mirror intact. See #168. Magical rays use #136. |
| 23 | Smooth shield | `SmoothShield` | Decision needed | ITEM-113. Adds 6 AC. Basilisk poison does not turn a mirror shield into a smooth one. See #168. |
| 23 | Iron shield | `IronShield` | Decision needed | ITEM-113. Adds 4 AC. Poison resistance blocks a basilisk attack that passes the shield. See #167. |
| 23 | Crystal gloves | `CrystalGloves` | Decision needed | ITEM-104 and ITEM-105. Adds 3 AC. No extra unarmed damage. LOST-01 See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Norse boots | `NorseBoots` | Decision needed | ITEM-105. Adds 1 AC. LOST-01 See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Gauntlets | `Gauntlets` | Decision needed | ITEM-102. Adds 3 AC. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Leather boots | `LeatherBoots` | Decision needed | ITEM-102. Adds 1 AC. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Greaves | `Greaves` | Decision needed | ITEM-102. Adds 2 AC. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Bracers | `Bracers` | Decision needed | ITEM-102. Adds 2 AC. See [#167](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/167). |
| 23 | Gorget | `Gorget` | Decision needed | ITEM-102 and ITEM-112. Adds 2 AC. The Iridorn beheading attack is unfinished. See #167 and #168. |
| 23 | Golden togs | `GoldenTogs` | Decision needed | ITEM-108. Named immediately. Adds 1 AC. Combat does not reveal a curse. See [#164](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/164). |
| 23 | Chin strap | `ChinStrap` | Decision needed | ITEM-108. No slot or AC. One normal dispel undoes an induced curse. See #164. |

</details>

<details>
<summary>Food (17)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 24 | Food ration | `FoodRation` | Planned | FOOD-10. Adds 200 before hunger. Verify on master. |
| 24 | Urn | `Urn` | Decision needed | FOOD-11 and FOOD-12. Food and powder effects match. The smaller urn message leaves no new urn. See [#169](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/169). |
| 24 | Clay lump | `ClayLump` | Decision needed | CURE-06 and CURE-09 cover petrification. FOOD-10 measures 15 satiety instead of zero. See [#169](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/169). |
| 24 | Strange herb | `StrangeHerb` | Planned | FOOD-10. Fills the stomach. The turn leaves 2,999 satiety. Verify on master. |
| 24 | Magic cookie | `MagicCookie` | Unsupported | FOOD-23. Mystery has no shrinking result. The cookie adds 10 food and leaves all three outcomes unchanged. |
| 24 | Speckled growth | `SpeckledGrowth` | Decision needed | FOOD-24. Insanity outlasts hallucination. Ivy Creeper clears it. See #169. |
| 24 | Gnarled root | `GnarledRoot` | Planned | FOOD-13. Heals like Curing and gives 30 satiety. Verify on master. |
| 24 | Red mushroom | `RedMushroom` | Planned | FOOD-22 and FOOD-25 through FOOD-28. Sight changes immediately and repeated doses extend a finite timer. Verify [#170](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/170) on master. |
| 24 | White mushroom | `WhiteMushroom` | Decision needed | FOOD-15. Causes withering instead of starvation. See [#169](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/169). |
| 24 | Mottled mushroom | `MottledMushroom` | Decision needed | FOOD-16. Adds five satiety. No delayed damage in 40 turns. See [#169](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/169). |
| 24 | Black mushroom | `BlackMushroom` | Decision needed | FOOD-20 and FOOD-21. Damage is 0–20. Fire Vision lasts at least 500 turns (#169). FOOD-29 and FOOD-30 check consumption on death ([#171](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/171)). |
| 24 | Yellow mushroom | `YellowMushroom` | Planned | FOOD-18 and FOOD-19. Loses one Strength even with poison resistance. Verify on master. |
| 24 | Green mushroom | `GreenMushroom` | Planned | FOOD-17. Adds one maximum HP before healing. Verify on master. |
| 24 | Spongy mass | `SpongyMass` | Planned | FOOD-22. Clears both Sixth Sense gains. Verify on master. |
| 24 | Skeleton | Check name | Unreviewed | — |
| 24 | Bleached root | `BleachedRoot` | Decision needed | FOOD-14. Normal roots give +1 Constitution, blessed +2 and cursed −1. No chance roll. See [#169](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/169). |
| 24 | Green lump | `GreenLump` | Planned | FOOD-10. Adds 400 before hunger. Verify on master. |

</details>

<details>
<summary>Corpses as food (101)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 24 | Anssk | `Anssk` | Planned | FOOD-22. Two meals give two Sixth Sense gains. Verify on master. |
| 24 | Basilisk | `Basilisk` | Verified | FOOD-03 compares immediate death with resistance from Hel dragon meat. |
| 24 | Bear | `Bear` | Planned | FOOD-31. Listed nutrition minus one turn of hunger. Verify on master. |
| 24 | Bloodslug | `Bloodslug` | Planned | FOOD-32. Costs 30 plus hunger. Verify on master. |
| 24 | Blur | `Blur` | Planned | FOOD-36 and FOOD-37. Warning at speed 50 and death at 70. Verify on master. |
| 24 | Borgon vile | `BorgonVile` | Planned | FOOD-31. Listed nutrition minus one turn of hunger. Verify on master. |
| 24 | Breleor | `Breleor` | Planned | FOOD-35. Both skills improve and travel reaches the Crossroads. Verify on master. |
| 25 | Brown bat | `BrownBat` | Decision needed | FOOD-01 and FOOD-53. Confusion lasts 5–15 turns instead of 20–40 (#169). |
| 25 | Chameleon | `Chameleon` | Planned | FOOD-31. Listed nutrition minus one turn of hunger. Verify on master. |
| 25 | Charred wraith | `AirGhola` | Planned | FOOD-52. Air Ghola remains give two food with a 30% chance of Strength loss. Verify on master. |
| 25 | Cockatrice | `Cockatrice` | Verified | FOOD-03 compares immediate death with resistance from Hel dragon meat. |
| 25 | Corpse | `Corpse` | Decision needed | FOOD-33. Disease persists without damage for 30 turns (#169). |
| 25 | Draugr | `Draugr` | Decision needed | FOOD-38. No revival observed even when left to decay (#169). |
| 25 | Dreg | `Dreg` | Planned | FOOD-34. Either acid or poison resistance prevents all three harmful effects. Verify #169 on master. |
| 25 | Dwarf | `Dwarf` | Planned | FOOD-31. Listed nutrition minus one turn of hunger. Verify on master. |
| 25 | Edgewort | `Edgewort` | Planned | FOOD-31. Listed nutrition minus one turn of hunger. Verify on master. |
| 25 | Elgar | `Elgar` | Planned | FOOD-31. Listed nutrition minus one turn of hunger. Verify on master. |
| 25 | Elle giant | `ElleGiant` | Planned | FOE-13 and FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Enchantress | `Enchantress` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Faleryn | `Faleryn` | Planned | FOOD-39, FOOD-40 and FOOD-72 through FOOD-74. Preserve progress, party and Restoration. No meal at sea. Verify #169 on master. |
| 25 | Fire dragon | `FireDragon` | Planned | FOOD-02 and FOOD-41 through FOOD-44. Heat protection stacks. Verify on master. |
| 25 | Fire giant | `FireGiant` | Planned | FOOD-41 and FOOD-42. Burns for 16–25 without protection. Verify on master. |
| 25 | Frost bat | `FrostBat` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Fyleisch | `Fyleisch` | Planned | FOOD-45. Instant death bypasses Second Life. Verify on master. |
| 25 | Gas ball | `GasBall` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Giant squid | `GiantSquid` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Gibberer | `Gibberer` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Glard | `Glard` | Planned | FOOD-45, FOOD-47 and FOOD-48. Compare fatal roll, damage and retained protection. Verify on master. |
| 25 | Gnome | `Gnome` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Gorm | `Gorm` | Planned | FOOD-45 and FOOD-46. Acid resistance prevents death. Verify on master. |
| 25 | Hatchetfish | `Hatchetfish` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Hel dragon | `HelDragon` | Verified | FOOD-03 checks 87 satiety, 1–5 Constitution, one resistance point and two protected meals after reload. |
| 25 | Hill giant | `HillGiant` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Homunculus | `Homunculus` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Hrygar | `Hrygar` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Human | Check name | Planned | FOOD-63. Norseman and Sage each give 11 food and cost 25 morality. Verify on master. |
| 25 | Ice dragon | `IceDragon` | Planned | FOOD-50. Stops ice breath after reload. Verify on master. |
| 25 | Ice sphere | `IceSphere` | Planned | FOOD-50. Stops ice breath after reload. Verify on master. |
| 25 | Imp | `Imp` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Iridorn | `Iridorn` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Ivy creeper | `IvyCreeper` | Planned | FOOD-24 and FOOD-64. Clears four mental effects while leaving blindness. Verify on master. |
| 25 | Jacchus | `Jacchus` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Jagrèdin | `Jagredin` | Planned | FOOD-55. Deals 24–109 even after Fire Dragon meat. Verify on master. |
| 25 | Kalvin | `Kalvin` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Knell bird | `KnellBird` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Knilb | `Knilb` | Verified | FOOD-04. Random jumps persist after ring removal, Curing and reload. |
| 25 | Kobold | `Kobold` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Lacunar | `Lacunar` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Lorkesth | `Lorkesth` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Lower dwarf | `LowerDwarf` | Planned | FOOD-41, FOOD-43 and FOOD-44. Clears stacked heat resistance including worn bonuses. Verify #173 on master. |
| 25 | Migdnart | `Migdnart` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Minion | `Minion` | Planned | FOOD-41 and FOOD-42. Burns for 16–25 without protection. Verify on master. |
| 25 | Moleman | `Moleman` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 25 | Morph | `Morph` | Planned | FOOD-49. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Mudman | `Mudman` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Nidslacr | `Nidslacr` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Nymph | `Nymph` | Verified | FOOD-04. Random jumps persist after ring removal, Curing and reload. |
| 26 | Ogre | `Ogre` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Orc | `Orc` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Pale moss | `PaleMoss` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Pelgrat | `Pelgrat` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Phantom asp | `PhantomAsp` | Planned | FOOD-57 and FOOD-59. Glard immunity prevents death. Verify on master. |
| 26 | Phausq | `Phausq` | Decision needed | FOOD-57 through FOOD-59. Fatal cutoff at 5% instead of 13% (#169). |
| 26 | Preden | `Preden` | Planned | FOOD-61. Gagging and 30 food lost before hunger. Verify on master. |
| 26 | Pulpy tissue | Check name | Planned | FOOD-70. Golem Creation retained the original Anssk name and meal effects. Verify on master. |
| 26 | Pyrta ath | `PyrtaAth` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Qivuit | `Qivuit` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Ramapith | `Ramapith` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Rat | `Rat` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Raven | `Raven` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Retchweed | `Retchweed` | Planned | FOOD-61. Retching and one food lost before hunger. Verify on master. |
| 26 | Rock giant | `RockGiant` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Rodent | Check name | Unreviewed | — |
| 26 | Ruxicon | `Ruxicon` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Sandiff | `Sandiff` | Planned | FOOD-66. Acid resistance blocks 0–45 damage. Verify on master. |
| 26 | Secitt | `Secitt` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Sentinel | `Sentinel` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Serpent | `Serpent` | Planned | FOOD-58 and FOOD-59. Poison resistance protects against all three effects. Verify on master. |
| 26 | Shade | `Shade` | Planned | FOOD-60. Zero food before hunger. Verify on master. |
| 26 | Shadow dog | `ShadowDog` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Slinn | `Slinn` | Decision needed | FOOD-60. Edible until normal decay despite the rot message (#169). |
| 26 | Stalker | `Stalker` | Decision needed | FOOD-62. Confusion lasts 5–15 turns and invisibility 110–210 (#169). |
| 26 | Stun jelly | `StunJelly` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Stun worm | `StunWorm` | Planned | FOOD-65. Shock deals 11–20 or heals with ray absorption. Verify on master. |
| 26 | Troll | `Troll` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Ull | `Ull` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Vanisher | `Vanisher` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Watcher | Check name | Unreviewed | — |
| 26 | Werewolf | `Werewolf` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Wier | `Wier` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Wight | `Wight` | Decision needed | FOOD-67 and FOOD-68. Halving maximum HP can heal an injured player (#169). |
| 26 | Wild boar | `WildBoar` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Wild dog | `WildDog` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Wood dwarf | `WoodDwarf` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Wraith | `Wraith` | Decision needed | FOOD-69. One XP with HP gain only at level-up (#169). |
| 26 | Wyvern | `Wyvern` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Xyxort | `Xyxort` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Yapok | `Yapok` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Yeti | `Yeti` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Zardon | `Zardon` | Planned | FOOD-56. Staged meal gives listed nutrition before hunger. Verify on master. |
| 26 | Zombie | Check name | Planned | FOOD-70. Animation retained the original Anssk name and meal effects. Verify on master. |

</details>

<details>
<summary>Scrolls (22)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 27 | Blessing | `Scroll_Blessing` | Unreviewed | — |
| 27 | Destruction | `Scroll_Destruction` | Unreviewed | — |
| 27 | Traveling | `Scroll_Traveling` | Unreviewed | FOOD-01 |
| 27 | Dispel hex | `Scroll_DispelHex` | Unreviewed | — |
| 27 | Twelve gates | `Scroll_TwelveGates` | Unreviewed | — |
| 27 | Flame | `Scroll_Flame` | Unreviewed | — |
| 27 | Switch bodies | `Scroll_BodiesSwitch` | Decision needed | G07, FORM-12 to FORM-17 and #119. FORM-18 gives a lodestone for the wish but permits rewriting at Spellcasting 75. |
| 28 | Extinction | `Scroll_Extinction` | Verified | G20, SCROLL-01 to SCROLL-04 |
| 28 | Identification | `Scroll_Identification` | Unreviewed | — |
| 28 | Knowledge | `Scroll_Knowledge` | Unreviewed | SKILL-04 |
| 28–29 | Time stop | `Scroll_TimeStop` | Decision needed | GOD-22 and GOD-23 cover remote combat and expiry. SCROLL-08 through SCROLL-10 cover durations, curses, excluded lands and a transformed reader. The reader rule differs from the guide [#178](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/178). |
| 29 | Summoning | `Scroll_Summoning` | Decision needed | SCROLL-14 through SCROLL-21 check helpers, placement, Grey Terror and collapse. Resolve allegiance and repeat summons in [#179](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/179). |
| 29 | Recharging | `Scroll_Recharging` | Unreviewed | WAND-03 to WAND-07 |
| 29 | Pure evil | `Scroll_PureEvil` | Unreviewed | — |
| 29 | Alliance | `Scroll_Alliance` | Decision needed | SCROLL-11 and SCROLL-12. Adjacent allies turn hostile under a curse. Both normal and blessed allies fight without joining the party. Decide the blessing bonus in [#179](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/179). |
| 30 | Trap generation | `Scroll_TrapGeneration` | Unreviewed | LAND-13, [last pit rule](gameplay-rules.md), [#110](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/110) |
| 30 | Enchantment | `Scroll_Enchantment` | Unreviewed | ITEM-01, ITEM-05, ITEM-11 |
| 30 | Wonder | `Scroll_Wonder` | Unreviewed | — |
| 30 | Recall | `Scroll_Recall` | Unreviewed | LAND-02, SPELL-01 |
| 31 | Cartography | `Scroll_Cartography` | Decision needed | G04, G21, LAND-14 and LAND-15. In the touch test `ScrollChecks.CompareMaps`, confusion changes the message but leaves each rendered map identical to its clear control through reload [#178](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/178). |
| 31 | Transport | `Scroll_Transport` | Unreviewed | — |
| 31 | Lava strike | `Scroll_LavaStrike` | Decision needed | SCROLL-13 checks range, corner hits, confusion and reload. The game excludes the reader from impacts. Decide whether the reader should be at risk in [#179](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/179). |

</details>

<details>
<summary>Potions (34)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 31 | Strength | `Potion_Strength` | Unreviewed | — |
| 31 | Experience | `Potion_Experience` | Unreviewed | — |
| 31 | Rejuvenation | `Potion_Rejuvenation` | Unreviewed | MIX-02, CURE-05 |
| 31 | Paralysis | `Potion_Paralysis` | Unreviewed | — |
| 31 | Speed | `Potion_Speed` | Unreviewed | — |
| 31 | Mead | `Potion_Mead` | Unreviewed | WAND-07, [return to Freyr](gameplay-test-matrix.md#two-deliveries-and-a-victory-without-wishes-in-wave-38), [travel to Vigrid](gameplay-test-matrix.md#sveins-uninterrupted-victory) |
| 32 | Curing | `Potion_Curing` | Unreviewed | CURE-01 to CURE-04 |
| 32 | Venom | `Potion_Venom` | Unreviewed | — |
| 32 | Contamination | `Potion_Contamination` | Unreviewed | — |
| 32 | Holy water | `Potion_HolyWater` | Unreviewed | — |
| 32 | Translucence | `Potion_Translucence` | Unreviewed | — |
| 32 | Phasing | `Potion_Phasing` | Unreviewed | TRAP-02 |
| 32 | Blindness | `Potion_Blindness` | Unreviewed | — |
| 32 | Constitution | `Potion_Constitution` | Unreviewed | — |
| 32 | Depredation | `Potion_Depredation` | Unreviewed | — |
| 32 | Soul seeking | `Potion_SoulSeeking` | Unreviewed | — |
| 32 | Hallucination | `Potion_Hallucination` | Unreviewed | — |
| 33 | Scaling | `Potion_Scaling` | Unreviewed | — |
| 33 | Endurance | `Potion_Endurance` | Unreviewed | MIX-01 |
| 33 | Lycanthropy | `Potion_Lycanthropy` | Unreviewed | — |
| 33 | Drinking water | `Potion_DrinkingWater` | Unreviewed | MIX-07 |
| 33 | Restore magic | `Potion_RestoreMagic` | Unreviewed | SPELL-02, SPELL-03 |
| 33 | Raise magic | `Potion_RaiseMagic` | Unreviewed | SPELL-02 |
| 33 | Geology | `Potion_Geology` | Unreviewed | SKILL-02 |
| 33 | Mystery | `Potion_Mystery` | Unreviewed | — |
| 33 | Music | `Potion_Music` | Unreviewed | SKILL-03 |
| 33 | Animation | `Potion_Animation` | Unreviewed | SKILL-06, SKILL-07 |
| 33 | Heat | `Potion_Heat` | Unreviewed | — |
| 34 | Switch dimension | `Potion_DimensionSwitch` | Unreviewed | — |
| 34 | Transformation | `Potion_Transformation` | Unreviewed | FORM-03, FORM-10, FORM-11, SKILL-05, [form rules](gameplay-rules.md), [#102](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/102) |
| 34 | Precognition | `Potion_Precognition` | Unreviewed | — |
| 34 | Diagnosis | `Potion_Diagnosis` | Unreviewed | SKILL-01, SKILL-05 |
| 34 | Invulnerability | `Potion_Invulnerability` | Unreviewed | FOE-09, FOE-10, [#106](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/106) |
| 34 | Second life | `Potion_SecondLife` | Unreviewed | MIX-03, MIX-04, FOOD-03, [#106](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/106) |

</details>

<details>
<summary>Wands (24)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 34 | Fire | `Wand_Fire` | Unreviewed | WAND-01, WAND-02, WAND-12, WAND-13, SPELL-05 |
| 34 | Displacement | `Wand_Displacement` | Unreviewed | — |
| 34 | Armoring | `Wand_Armoring` | Unreviewed | — |
| 34 | Deanimation | `Wand_Deanimation` | Unreviewed | — |
| 34 | Ice | `Wand_Ice` | Unreviewed | WAND-12 tests absorption only. FOE-18 to FOE-20 include thaw and arrow recovery. |
| 34 | Cancellation | `Wand_Cancellation` | Planned | G18, WAND-09, WAND-11 and #135 |
| 35 | Evocation | `Wand_Evocation` | Unreviewed | — |
| 35 | Death | `Wand_Death` | Planned | WAND-08, WAND-10, GOD-24 to GOD-30, #136 and #137. Verify on master. |
| 36 | Hastening | `Wand_Hastening` | Unreviewed | WAND-06 |
| 36 | Polymorph | `Wand_Polymorph` | Unreviewed | FORM-01 to FORM-03, FORM-09 |
| 36 | Wands | `Wand_Wands` | Unreviewed | — |
| 36 | Annihilation | `Wand_Annihilation` | Unreviewed | — |
| 36 | Wishing | `Wand_Wishing` | Unreviewed | WISH-01 to WISH-04, ITEM-22 and FORM-18 |
| 38 | Healing | `Wand_Healing` | Unreviewed | — |
| 38 | Transmutation | `Wand_Transmutation` | Unreviewed | — |
| 38 | Stoning | `Wand_Stoning` | Unreviewed | WAND-12 tests absorption only. |
| 38 | Flaying | `Wand_Flaying` | Unreviewed | WAND-12 tests absorption only. |
| 38 | Restoration | `Wand_Restoration` | Unreviewed | FORM-03, FORM-10, FORM-11, SKILL-05, [#102](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/102) |
| 38 | Chaos | `Wand_Chaos` | Unreviewed | — |
| 39 | Light | `Wand_Light` | Unreviewed | — |
| 39 | Sleep | `Wand_Sleep` | Unreviewed | — |
| 39 | Trap detection | `Wand_TrapDetection` | Unreviewed | — |
| 39 | Amusement | `Wand_Amusement` | Unreviewed | — |
| 39 | Tunneling | `Wand_Tunneling` | Planned | G06, TRAP-12 to TRAP-17. Vertical use, planar wall control and a deliberate breach in SHOP-07. |

</details>

<details>
<summary>Rings (17)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 39 | Protection | `Ring_Protection` | Unreviewed | — |
| 39 | Agility | `Ring_Agility` | Unreviewed | — |
| 39 | Relocation | `Ring_Relocation` | Unreviewed | G10 verifies random jumps, removal and persistence. FOOD-07 and FOOD-08 check phase holes. FOOD-09 verifies escape from solid rock after Phasing expires. |
| 40 | Locus mastery | `Ring_LocusMastery` | Planned | FOOD-04, FOOD-05 and FOOD-08 cover ordinary and blocked choices. FOOD-06 checks restricted regions, sleep and waking on the validation branch ([#140](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/140)). |
| 40 | Ashes | `Ring_Ashes` | Unreviewed | LAND-05, LAND-06 |
| 40 | Immunity | `Ring_Immunity` | Unreviewed | — |
| 40 | Insulation | `Ring_Insulation` | Unreviewed | LAND-04 |
| 40 | Regeneration | `Ring_Regeneration` | Unreviewed | BUILD-01 |
| 40 | Third sight | `Ring_ThirdSight` | Unreviewed | — |
| 41 | Crystal skin | `Ring_CrystalSkin` | Unreviewed | — |
| 41 | Invisibility | `Ring_Invisibility` | Planned | GOD-19, GOD-20 |
| 41 | Soul trapping | `Ring_SoulTrapping` | Planned | GOD-01, GOD-16 to GOD-18, G02, G03, G12, ITEM-12. GOD-17 and GOD-35 to GOD-38 check local capture, the opportunity to remove the ring and reload. |
| 41 | Genesis | `Ring_Genesis` | Unreviewed | — |
| 41 | Famine | `Ring_Famine` | Verified | G13, ITEM-14. Five worn turns cost 50 extra satiety across reload. |
| 41 | Draining | `Ring_Draining` | Verified | G13, ITEM-14, [#125](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/125) |
| 41 | Purity and luck | `Ring_Luck` | Unreviewed | — |
| 41 | Delusion | `Ring_Delusion` | Unreviewed | FOOD-07. Forty waits in a phase hole gave no escape. FOOD-09 also checks solid rock. |

</details>

<details>
<summary>Tools and other objects (23)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 42 | Orb of imprisoning | `ImprisoningOrb` | Unreviewed | — |
| 42 | Wooden flute | `WoodenFlute` | Unreviewed | — |
| 42 | Tongs | `Tongs` | Unreviewed | — |
| 42 | Empty vial | `Vial` | Unreviewed | MIX-07 |
| 42 | Ocarina | `Ocarina` | Unreviewed | LAND-09, LAND-12, LAND-18 (glass variant) |
| 42 | Anvil | `Anvil` | Planned | GOD-06, GOD-19, ITEM-05 |
| 43 | Green stone | `GreenStone` | Unreviewed | FOE-15 |
| 43 | Pick axe | `PickAxe` | Planned | TRAP-08 and TRAP-10 remove entrances. TRAP-22 to TRAP-32 cover vertical work and SHOP-07 breaches a door. ITEM-63 to ITEM-65 check tree felling, cross-field hits and world-edge misses with a supplied pick. SHOP-12 and LOST-13 use purchased picks on mountains and the volcano. |
| 43 | Disruption horn | `DisruptionHorn` | Decision needed | G15, ITEM-17 to ITEM-19 and ITEM-23 to ITEM-26. The delay, loose items and horn wear differ from the guide. |
| 43 | Statues, boulders, blue rocks | `Boulder`, `BlueRock` | Unreviewed | — |
| 43 | Dwarven arm | `DwarvenArm` | Planned | GOD-06, GOD-18, GOD-19, G03, G04 |
| 43 | Skidbladnir | `Skidbladnir` | Unreviewed | — |
| 43 | Red bag | `RedBag` | Planned | GOD-18 checks hand-ins and SHOP-08 checks debt. Compare the 127-item limit, weight, stacking and gold separately. See ITEM-03, G03, G14. |
| 43 | Lodestone | `Lodestone` | Unreviewed | — |
| 44 | Grappling hook | `GrapplingHook` | Unreviewed | TRAP-01 |
| 44 | Diamond needle | `DiamondNeedle` | Unreviewed | — |
| 44 | Gjall | `Gjall` | Planned | GOD-08 to GOD-10, GOD-18 and GOD-21 to GOD-23. Heimdall also starts the fight immediately. See G05 and #115 for Valhalla. |
| 44 | Stylus | `Stylus` | Unreviewed | SHOP-03, BUILD-03 |
| 44 | Origami figures | `PaperFunnel` | Unsupported | G16, ITEM-22 and SHOP-05. The inert tool can be wished for and dropped. |
| 44 | Cubes | `BlueCube`, `GreyCube`, `OrangeCube` | Unreviewed | — |
| 44 | Lazlul's rope | `LazlulRope` | Verified | G06, TRAP-09 and GOD-04. Pick up in the Temple and carry loose to climb |
| 45 | Black gem | `BlackGem` | Verified | G12, ITEM-12 and ITEM-13, [#122](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/122) |
| 45 | Ingot | `Ingot` | Unreviewed | — |

</details>

<details>
<summary>Skills and powers (33)</summary>

| Page | Entry | Candidate identifier | Status | Related work |
|---:|---|---|---|---|
| 47 | Acute senses | Check name | Unreviewed | — |
| 47 | Alchemy | `Sk_Alchemy` | Unreviewed | MIX-01 to MIX-09 |
| 47 | Animation | `Sk_Animation` | Unreviewed | SKILL-06, SKILL-07 |
| 47 | Cartography | `Sk_Cartography` | Verified | LAND-16, G04. Both learned routes need a separate skill turn. |
| 47 | Diagnosis | `Sk_Diagnosis` | Unreviewed | SKILL-01, SKILL-05 |
| 47 | Dimension travel | `Sk_DimensionTravel` | Unreviewed | — |
| 47 | Embalming | `Sk_Embalming` | Unreviewed | — |
| 47 | Fennling | `Sk_Fennling` | Unreviewed | — |
| 47 | Fire vision | `Sk_FireVision` | Unreviewed | — |
| 47 | Fletching | `Sk_ArrowMake` | Unreviewed | — |
| 47 | Golem shaping | `Sk_GolemCreation` | Unreviewed | — |
| 47 | Heat radiation | `Sk_HeatRadiation` | Unreviewed | — |
| 47 | Husbandry | `Sk_Husbandry` | Unreviewed | — |
| 47 | Identification | `Ab_Identification` | Unreviewed | — |
| 47 | Ironworking | `Sk_Ironworking` | Unreviewed | — |
| 47 | Levitation | `Ab_Levitation` | Planned | G06 covers ascent in TRAP-08 to TRAP-10. Check how the hero obtains it |
| 47 | Master of weaponry | Check name | Unreviewed | — |
| 47 | Mind control | `Sk_MindControl` | Unreviewed | — |
| 47 | Musical acuity | `Ab_MusicalAcuity` | Unreviewed | SKILL-03 |
| 47 | Origami | No skill | Unsupported | G16. No entry in Knowledge or the swordsman’s skills. Writing and Animation have different targets. |
| 47 | Precognition | `Sk_Precognition` | Unreviewed | — |
| 47 | Psionics | `Sk_PsiBlast` | Unreviewed | — |
| 47 | Relocation | `Sk_Relocation` | Unreviewed | — |
| 47 | Sixth sense | `Ab_SixthSense` | Unreviewed | — |
| 47 | Slave usage | `Sk_SlaveUse` | Unreviewed | — |
| 47 | Spellcasting | `Sk_Spellcasting` | Planned | SPELL-01 to SPELL-04, G19 |
| 47 | Swimming | `Ab_Swimming` | Unreviewed | SKILL-04 |
| 47 | Taming | `Sk_Taming` | Unreviewed | — |
| 47 | Telepathy | `Ab_Telepathy` | Unreviewed | — |
| 47 | Terraforming | `Sk_Terraforming` | Unreviewed | SKILL-02 |
| 47 | Throwing skills | Check name | Unreviewed | — |
| 47 | Ventriloquism | `Sk_Ventriloquism` | Unreviewed | — |
| 47 | Writing | `Sk_Writing` | Unreviewed | SHOP-03, BUILD-03 |

</details>

## Catalog reconciliation

A match by name is provisional. Verify aliases against the [items](fixtures/catalogs/items.json), [creatures](fixtures/catalogs/creatures.json), [skills](../project/Game/Types/SkillID.cs) and [abilities](../project/Game/Types/AbilityID.cs). Treat a corpse and a living creature separately. Compare the [effect catalog](fixtures/catalogs/effects.json) against actual actions, including effects without a corresponding item.

These entries have no candidate in the initial heading lists. Search prose, alternate spellings and grouped entries before classifying anything as unique to the remake. Remove a name below when it has a row or an explicit disposition. Random generation placeholders are excluded.

### Inline references

| Printed pages | Catalog entries | Evidence and remaining checks |
|---|---|---|
| 41, 57 | `Balder` | GOD-01 and GOD-16 check his presence in Asgard after an offer to Hela. His role in the final battle needs a separate check. |
| 57, 59 | `Agnar`, `Haddingr`, `Ketill`, `Norseman`, `Odin` | The guide describes three captive adventurers. GOD-04, GOD-05, GOD-14 and GOD-15 connect their C# identities to sacrifices, recruitment and the spear hand-in. Recruitment after release is distinct from long-term escort survival. |
| 39, 43, 51, 63–64 | `Wand_Tunneling`, `PickAxe` | Vertical wand use and reciprocal exits are covered by TRAP-12 to TRAP-17. TRAP-22 to TRAP-32 cover pick timing, interruptions and persistence. SHOP-07 separates tool effects on closed shop doors from a moving trader. TRAP-28 compares a flood during vertical work with waiting. Check planar digging separately. |
| 24–26, 63 | `DeadBody` | The food entries use the creature’s name. FOOD-01 to FOOD-04 check the stored species, meal effects and persistence. CURE-09 verifies SDL access to clay and a self-directed Polymorph wand while stoned. |
| 6, 9, 12, 37, 44, 47, 49, 56 | `PaperFunnel`, `Funnel`, `Roc`, `Halcyon`, `Whale` | The guide groups four figures under Origami and suggests throwing two of them on Bifrost. G16 distinguishes the one tool from four creature entries. No figure creation path was found. Luck, attacks and survival in water remain separate checks. |
| 27, 37, 50 | `Scroll_BodiesSwitch` | FORM-12 to FORM-17 cover targeting, Confusion, identity and inventories. FORM-18 compares the restricted wish with writing in both directions. |
| 57 | `Amulet_Infravision` | The guide places this amulet beside the rope at the Temple entrance. SPELL-06 picks it up and compares Guardian visibility with the spell. Both leave the observed range unchanged. See #91. |
| 43, 57–59 | `Freyr`, `Heimdall`, `Thor`, `Tyr` | GOD-10 and GOD-18 compare Mimming, Gjall, Mjollnir and the arm in loose inventory and a red bag. GOD-21 to GOD-23 record survivors after the horn. Check individual combat skills and travel separately. |
| 30, 42–43, 58 | `PlatinumAnvil` | The enchanted anvil in the guide corresponds to this item. ITEM-05 checks the weight change. GOD-06 and GOD-19 trace a purchased anvil through enchantment and Eitri’s exchange. |
| 23 | `Shield_1`, `Shield_2`, `Shield_3` | The guide names mirror, smooth and iron shields. Each has a separate database sign. These three additional shields have base defenses 7, 5 and 6. FOE-11 uses the steel first variant and ITEM-01 enchants the third. The second is untested here. |

### Items

`Clover`, `Coin`, `DemonBane`, `DragonSlay`, `Gem_Diamond`, `Gem_Emerald`, `Gem_Ruby`, `Gem_Sapphire`, `GlassOcarina`, `Gypsum`, `Mint`, `Mummy`, `Phosphor`, `RingMail_1`, `RingMail_2`, `Salt`, `Scroll_Diary`, `SerpentSword`, `Sulphur`, `Sword_1`, `Sword_2`, `Sword_3`, `Sword_4`, `Torch`, `WayBread`

### Creatures

`Alchemist`, `Blacksmith`, `Conjurer`, `Denizen`, `Fenrir`, `Garm`, `Guardsman`, `Hobjoi`, `Jarl`, `Jormungand`, `LavaFlow`, `LiveRock`, `Loki`, `Merchant`, `MudFlow`, `Oldman`, `Sage`, `SandForm`, `ShopKeeper`, `Slywert`, `Snake`, `Surtr`, `Thorgrim`, `Viking`, `WateryForm`, `Woodsman`

### Linked effects

These comparisons cover particular uses of each [effect](fixtures/catalogs/effects.json). Other sources and targets need their own controls.

| ID | Effect | Observed comparison |
|---|---|---|
| 3 | `eid_Invulnerable` | FOE-09 and FOE-10 cover direct and adjacent Crush, expiry and Second Life. LAND-08 compares one tick with two. |
| 32 | `eid_Immortal` | ITEM-20 checks a single rescue with one or two worn rings before and after reload. |
| 35 | `eid_Draining` | ITEM-14, ITEM-20 and ITEM-21 compare a normal wait, a protected lethal hit and death dropping worn gear. |
| 36 | `eid_Relocation` | FOOD-04 compares a ring with two meals. Resistance stops the jumps while the effect remains. FOOD-07 and FOOD-08 test successful and failed escapes. |
| 37 | `eid_Famine` | ITEM-14 records the extra hunger. ITEM-21 checks that removing the ring during the turn prevents its pending tick. |
| 49 | `eid_Speedup` | ITEM-04 and ITEM-08 separate the saved equipment roll from potion duration, including conversion into an Eye. |
| 52 | `eid_WaterTrap` | TRAP-33 and TRAP-36 compare stepping onto the trap with loading on it and waiting there. |
| 60 | `eid_PhaseTrap` | FOOD-07 and FOOD-08 check the first move after a ring jump and a second trap. TRAP-02 uses Phasing instead. |
| 65 | `eid_LocusMastery` | FOOD-04 and FOOD-05 exercise destination choice and a blocked landing. |
| 72 | `eid_Enchantment` | ITEM-01, ITEM-05 and ITEM-11 compare shield defense, identification, anvil conversion and torso bonuses. |
| 80 | `eid_TimeStop` | GOD-22 and GOD-23 check consumption, crossing, persistence and expiry. Vigrid keeps fighting from Valhalla and the village. See G05. |
| 82 | `eid_TrapGeneration` | LAND-13 covers the last Grynr pit, a second replacement, two ways to reveal the pit and the final Eye cost. |
| 92 | `eid_Transformation` | FORM-03 and FORM-11 compare a dose from the pack with one on the restricted hero’s tile. Each consumes a turn and leaves a vial. |
| 105 | `eid_Restoration` | FORM-10 spends one charge after multiple changes. Manual pickup is required even after reload. |
| 106 | `eid_Stoning` | FOE-01, FOE-02 and FOOD-03 compare the cockatrice gaze with and without resistance. CURE-06 and CURE-09 check clay, a wand and movement. A fatal meal skips this effect. |
| 116 | `eid_Tunneling` | TRAP-12 to TRAP-17 cover vertical directions, boundaries, charge and reload. SHOP-07 checks a planar breach. |
| 123 | `eid_Reflect` | SPELL-04, SPELL-05 and SPELL-07 compare the cast with innate ray reflection and an ordinary melee attack. See #91. |
| 124 | `eid_Entomb` | SPELL-08 checks terrain and occupancy before the next world tick. See #91. |
| 125 | `eid_DrawLife` | SPELL-04 checks current and maximum HP at targeting and after a hit. See #91. |
| 126 | `eid_Infravision` | SPELL-06 checks three Guardians against the spell and amulet with the same field of view. See #91. |
| 149 | `eid_Hillgiant_Crush` | SKILL-05 checks the hero’s borrowed attack. FOE-09 and FOE-10 check the [protection rule](gameplay-rules.md) for an enemy attack. |
| 185 | `eid_Writing` | FORM-18 contrasts rewriting Switch Bodies with the wish substitution. SHOP-05 checks the paper funnel and missing stylus. |
| 187 | `eid_PickAxeUse` | TRAP-08, TRAP-10 and SHOP-07 use the pick on the same level. TRAP-22 to TRAP-32 cover vertical work and saved progress. |
| 198 | `eid_FoodEat` | FOOD-03 checks fatal meals and Hel dragon protection. FOOD-04 checks knilb and nymph meat. Compare clay and a green lump in CURE-06. |
| 199 | `eid_DisruptionHornUse` | ITEM-17 and ITEM-18 isolate room detection from the turn cost. |
| 201 | `eid_GjallUse` | GOD-09 and GOD-21 distinguish using the horn personally from completing the quest. Both trigger the battle. |
| 202 | `eid_BlackGemUse` | ITEM-12 uses a direction and retains the gem. ITEM-13 tracks a thrown impact that lacks targeting data. |
| 206 | `eid_CrushRoof` | ITEM-19 follows the same countdown with and without a fresh load. ITEM-23 to ITEM-26 cover pending timers, regeneration and slot changes. The separate ceiling trap has no horn delay. |
| 207 | `eid_Flood` | TRAP-28 covers a single occupied tile. [TRAP-33 to TRAP-36](strategy-guide-tests.md) cover empty tiles, drowning across fields, the last border and saved timers. ITEM-24 includes two concurrent roof collapses. |

### Remaining effect review

Match each effect ID to the command, item, creature or terrain that triggers it. Record the effect ID next to the relevant comparison. Check source, target, immunity, resource cost and persistence. Record unused IDs or effects without a guide counterpart separately.
