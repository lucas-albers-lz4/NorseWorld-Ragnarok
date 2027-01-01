# Midgard for Android and web

Keep two independently deliverable previews under [#128](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/128).
The web deliverable is the static Pages tree. Android uses an ARM64 APK
for phones and an x64 APK for emulator testing. Build from a committed
revision and record it with each artifact. A web deployment does not update
the APK. Android installation does not migrate a browser save.

Keep gameplay, action costs and shared controls in the C# engine and
Shared. Each client owns its input, storage, file export and lifecycle.
Test shared changes on both clients. A client-only fix can ship after that
client passes its checks. Keep physical phone acceptance open under #131.
Both clients build the C# engine from the same checkout
with one host override for locating data. The desktop default is unchanged.
Each app unpacks its own copy of the Viking slot 8 fixture and static game
data into a writable sandbox. Nothing reads or replaces desktop saves.
Fresh Viking quick starts fill missing loot quantities and place four
distinct lost artifacts using the regular world generator. The Crypt,
Wasteland, Slaeter’s Sea and Muspelheim each receive one. Existing
checkpoints keep their contents, including older games without relics.

Tap the map to move. Gold corners mark the player. Dim terrain is explored
but out of sight. Both clients fit an odd number of rows and columns to
the available screen and keep the player centered. Resizing changes only
the viewport. The game still controls visibility. Both use classic 32×30 sprites. The shared renderer reads the bundled TGA
files directly and draws terrain, visible items and creatures in order.
A missing creature sprite gets cyan corners. A missing barrier sprite
gets coral corners. Rendering uses static frames. Audio, recruitment, training
and general item targeting are still pending. Some item and dialogue prompts remain unavailable.
Clearing app or site data discards both saves.

## First session

Open the link in an up-to-date browser. The .NET 11 runtime needs WebAssembly
exception references. Chrome 133 lacks this feature. A first download and
new world generation can take time. Keep the tab open.

English is the default. Select **Русский** on the start screen or choose
**Menu → Русский** during play. Use **Меню → English** to switch back.
The preference stays on this device or browser even if you load another
hero. Finish any forced movement or landing choice before switching.

Чтобы играть на русском языке, выберите **Русский** на начальном экране
или откройте **Menu → Русский** во время игры. Чтобы вернуться к английскому,
выберите **Меню → English**. Выбор языка сохраняется отдельно от игры.

Select **Quick start · Viking** for the repeatable village route. Use
**Actions → Talk** to greet the guard beside you. Try **Menu → Save game**
before **Menu → New game**. Pick **Conjurer** and enter a name to generate
a world. Use **Spells → Set recall → Cast** and check the MP counter.
An existing save resumes automatically.

## Touch controls

- Tap a neighboring tile for one step. Tap farther away to start walking
  immediately along a visible route. Each step uses the normal movement
  action and saves the completed turn. Tap again to stop at no extra cost.
  Automatic walking stops for danger and worsening hunger. Use
  **Actions → Move** for single steps in any of the eight directions.
- Hold and release a tile to inspect it for free. Tap the hero for character
  details. **Actions → Inspect terrain** also lists visible occupants.
- **Shoot** marks visible targets within range and clear of cover. Tap a
  marked creature to shoot, including at an angle. Use **List** to return
  to directional shooting. With no targets the direction picker opens directly.
- When aiming a ray, tap a highlighted tile or creature to fire down that
  line. Lines show possible reach. Range, obstacles and defenses still
  determine the result. **List** offers all directions. **Cancel** is free.
- **Food** shows satiety. A persistent warning appears at 300, becomes
  urgent at 200 and warns of fainting at 150. Tap it to open the bag.
  These are display thresholds. Food use and starvation rules are unchanged.
- In **Bag** or **Spells**, tap the name for details or the action button
  for immediate use or aiming. A star pins one shortcut until a new game,
  load or restart. The default shortcut selects food if available.
- **Bag** opens **Inventory**, which shows equipped gear, pack contents, carrying weight and
  items underfoot. Select an item to equip, remove, drop, eat or drink.
  Remove equipped gear before dropping it. For an Orb of imprisoning,
  choose **Use orb** and a visible creature. **Yourself** asks before you
  enter Vanaheim. At morality −10 or lower, confirm before banishing
  a vulnerable target. Backfire consumes the selected orb and takes
  you along. Voluntary entry keeps it. Close the prompt to cancel without spending a turn.
  As an Ice Dragon, select the equipped Wand of Restoration and tap
  **Use wand** to change back. If a Transformation potion lies on your
  tile, **Actions → Pick up** also offers **Drink** for that potion.
- For a black gem in your pack or hand, choose **Inventory → black gem →
  Aim ray**. Pick a direction to fire and keep the gem, or close the
  panel for free. **Actions → Shoot** throws the equipped gem instead.
- In **Inventory**, choose a scroll and tap **Read**. Knowledge,
  Cartography, Recall, Traveling, Transport, Blessing, Enchantment,
  Identification, Recharging and Time Stop are supported. Transport takes you to the Bazaar. Reading
  it on the Bazaar’s layer takes you back to the village.
  For Blessing, Enchantment, Identification or Recharging, choose an
  item in your pack or equipped gear. Identification keeps unknown
  names hidden until you choose a target. To make a Platinum Anvil,
  read Enchantment and select an ordinary anvil.
  Close to cancel for free. Choosing a target spends the scroll and
  one turn, even if the item stays unchanged.
  Ordinary Traveling teleports you locally. Blessed Traveling sends you
  to the Crossroads. Move between disks with the usual controls. Unsupported scrolls
  stay in your pack and cost no turn. Reading while confused can have
  dangerous consequences, including a long jump through time.
- Select an identified, charged wand of wishing in **Inventory** and
  tap **Make a wish**. Type an item name and choose **Wish**. Closing
  before submission is free. A failed wish still uses a charge and turn.
- Use **Actions → Go down** at Mimer’s Well and **Go up** from inside.
- Select an identified, charged Death, Fire, Ice, Flaying or Stoning
  wand in **Inventory** and tap
  **Aim wand**. Pick one of eight directions to fire. Reflected rays
  can hit you. Close the compass to cancel for free.
- To start Ragnarök yourself, select Gjall in **Inventory** and tap
  **Sound Gjall**. Choose **Start Ragnarök** to spend one turn or close
  the confirmation for free. Sounding it yourself keeps the horn.
- When Ragnarök ends, look in **Messages** or **Character** for victory
  or defeat. Reloading keeps the recorded result. Older saves without a
  recorded result leave the winner unspecified.
- Choose **Play ocarina** on the glass ocarina. Without Musical Acuity,
  confirm with **Play anyway** to travel without picking the destination.
  Once trained, choose a land you have visited.
- In a shop, open **Actions → Shop** to see prices. Buying on credit
  closes the doors. Choose **Pay** to settle as much as you can. The
  doors reopen when you owe that merchant nothing. Selling from
  **Inventory** pays down that shop’s debt first. Trading takes no turn.
- On shore, choose **Inventory → Skidbladnir → Launch ship** and aim
  at adjacent water. Closing the prompt is free. Aiming at land spends
  a turn. You can pick up items afloat. Move onto land to disembark.
- In **Inventory**, choose a pick axe, tap **Swing pickaxe** and choose
  a direction to clear adjacent terrain. Closing the direction panel
  cancels for free. A swing takes one turn and leaves you in place.
- Choose a pick axe or an identified, charged Wand of Tunneling from
  **Inventory**, then **Dig up** or **Dig down**. A wand opens a passage
  in one turn. A pick works one swing at a time. On the same tile, choose
  **Actions → Continue digging down** or **Continue digging up** for
  another swing, even after reloading. With several picks, select one
  in **Inventory**. You stay in place when the passage opens.
- At a staircase or hole, open **Actions** and choose **Go down** or
  **Go up**. Before a descent without a way back, choose **Descend
  anyway** or close the warning for free. To climb a hole, fly,
  levitate or carry Lazlul’s rope outside a bag. Wells are separate.
- **Actions → Melee attack** lets you deliberately strike a visible
  adjacent creature, including a neutral one. Select the creature, then
  confirm by name. Close either panel to cancel for free. Moving into a
  creature still follows the normal combat and passage rules.
- **Actions** offers pickup, shooting, conversation, waiting and recent
  messages. Stand adjacent to a visible speaker, select Talk and choose
  a topic. Replies can change quest state and are saved automatically.
  Four English village dialogues follow the existing Russian trees.
- **Spells** lists spells allowed by skill and mana. Pick a direction,
  target or Cast. Close before confirming to spend no mana or turns.
- **Character** shows health, magic, experience, attributes and load.
  Scroll down for active effects, abilities and skills. As on desktop,
  effects show names only. Abilities and skills show positive values.
  Checking the sheet costs no turns, so you can check whether Phase
  has ended and Time Stop is still active before attacking.
- Sleep, paralysis and other forced turns advance automatically. Wait for
  control to return. If Locus Mastery asks for a landing, choose a tile or
  use Actions to select coordinates. Closing that picker leaves the choice
  pending. If interrupted, the last completed checkpoint remains available.
- **Game over** keeps Menu available. Load an existing manual save or
  choose New game. Neither action replaces the manual slot. Closing a
  confirmation returns to Game over. Recent messages last only for
  the current session. The separate diagnostics report remains available.
- **Menu** offers help, a separate manual save and a confirmed restart.
  New game offers six classes and an optional name. Load game appears
  after a manual save. Both restart and load replace the autosave only.
  Save game asks before overwriting a previous manual save.
  **Export manual save** copies the manual slot to a ZIP file. It excludes
  later autosaved turns. Keep it private since the character and journal
  are included. The clients do not yet import external backups.
  If startup cannot load the autosave, choose recovery from a manual save
  and confirm **Replace autosave**. Canceling or failing to load the manual
  save leaves both files unchanged. A successful recovery replaces the
  autosave with the manual checkpoint. Later progress is lost.
- **Menu → Diagnostics → Export report** writes a local text file through
  the Android document picker or browser download. It contains the build,
  location, status, movement feedback and up to 12 recent messages. Review
  them for names before sharing. A stopped session can export a smaller
  report with the error type even if the game cannot load. Reports omit
  save files and stack traces. Nothing is sent automatically.

Browsing costs no turns. Item commands use the engine action loop.
Manual and automatic saves stay on the current device and browser origin.

## Build and test

From the repository root with the .NET 11 SDK on PATH, run the following.

```sh
./dev_info/ensure-sibling-libs.sh
cd project/net11/Mobile
dotnet run --project Smoke --disable-build-servers
```

### Test strategy for #128, #131 and #132

Keep rule and quest permutations in NWR.Tests and the existing #111 matrix.
The shared mobile checks reuse HarnessBootstrap, HeadlessHost, TestWorld
and DialogScript. They exercise presentation choices and engine commands,
including invalid targets, guard dialogue, the elder quest, equipment,
magic costs and new game recovery. Use `--all-heroes` for all six classes.
The first section of the browser and Android routes uses the same starting
save, so no randomized world navigation is needed.

The optional environment variables below write checkpoints for the
browser and Android tests. These fixtures never ship with the site.

```sh
evidence=$(mktemp -d)
export MIDGARD_TEST_FIXTURE="$evidence/elder.zip"
export MIDGARD_SLEEP_FIXTURE="$evidence/sleep.zip"
export MIDGARD_FORCED_LANDING_FIXTURE="$evidence/forced-landing.zip"
export MIDGARD_DEATH_FIXTURE="$evidence/dead.zip"
export MIDGARD_RECOVERY_FIXTURE="$evidence/turn2.zip"
export MIDGARD_ORB_FIXTURE="$evidence/orb.zip"
export MIDGARD_BACKFIRE_FIXTURE="$evidence/backfire.zip"
export MIDGARD_STAIRS_FIXTURE="$evidence/stairs.zip"
export MIDGARD_GEM_FIXTURE="$evidence/gem.zip"
export MIDGARD_RECHARGE_FIXTURE="$evidence/recharge.zip"
export MIDGARD_WISH_FIXTURE="$evidence/wish.zip"
export MIDGARD_OCARINA_FIXTURE="$evidence/ocarina.zip"
export MIDGARD_SHOP_FIXTURE="$evidence/shop.zip"
export MIDGARD_BLESSING_FIXTURE="$evidence/blessing.zip"
export MIDGARD_TRAVEL_FIXTURE="$evidence/travel.zip"
export MIDGARD_CROSSROADS_FIXTURE="$evidence/crossroads.zip"
export MIDGARD_SAIL_FIXTURE="$evidence/sail.zip"
export MIDGARD_DIG_FIXTURE="$evidence/dig.zip"
export MIDGARD_SCROLL_FIXTURE="$evidence/scroll.zip"
export MIDGARD_LOCUS_FIXTURE="$evidence/locus.zip"
export MIDGARD_TERRAIN_FIXTURE="$evidence/terrain.zip"
export MIDGARD_TERRAIN_GALLERY="$evidence/terrain.ppm"
dotnet run --project Smoke --disable-build-servers -- --all-heroes
```

Run one browser and one native test per candidate. These check the actual
touch controls and storage behavior. The browser also tests offline reloads
and landscape. The native test uses Android accessibility labels and a
force-stop. Install a fresh x64 APK on a disposable emulator before running
the following command with its serial. The test refuses existing saves.

```sh
python3 check-android.py emulator-5556 "$evidence/android"
```

### English and Russian

From this directory, run the resource audit and the shared checks first.
The browser check needs a published build with a service worker and the
same Chrome setup as the main browser test. The Android check requires
a fresh, disposable AVD named `LanguageTest` with the debug APK installed.
Use its actual serial in place of the example.

```sh
python3 ../../../dev_info/check_localization.py
dotnet run --project Smoke/Smoke.csproj -c Release -- --languages
node check-browser-language.cjs "$url"
python3 check-android.py emulator-5556 "$evidence/languages" --languages
```

The desktop and touch clients use the same English and Russian resources
in `languages/`, including the four village conversations in each language.
Changing language leaves the current world and previous messages intact.
The browser check covers Cyrillic names, compact screens, offline startup
and stale tabs. The Android check covers cold restarts and both save slots.

### Run all touch journeys

Run `./dev_info/check-touch-routes.sh` from the repository root to run
the nine engine fixtures and all fourteen shared replays. It builds Smoke once,
isolates each replay in its own process and deletes temporary checkpoint
exports on success. On failure it prints the directory containing the
generated saves and expected results. Reuse those files to reproduce the
same world, then delete that temporary directory when finished.

The river and Wasteland routes share the same starting
save. For each return, both drivers buy the same supplies from turn 103
and compare turn, position, health, gold and satiety after reload.
The village-to-Muspelheim replay compares the relic, final turn
and gold with the engine result for that same world after reload.
The Crypt replay starts both engines from the same earned save and
compares helm pickup and return turns, gold, health and satiety after reload.
Both sea routes compare the relic type, the pickup or island arrival
turn, the return turn and the remaining gold against the engine.
This optional check needs neither Chrome nor an Android emulator.
Use the individual commands below to keep exports for platform tests.

### Thokk through touch controls

Run this from the repository root. The two environment variables are
optional and export test checkpoints before the first attack and after
capturing Thokk’s soul.

```sh
route=$(mktemp -d)
MIDGARD_MELEE_FIXTURE="$route/melee.zip" MIDGARD_THOKK_FIXTURE="$route/thokk.zip" \
  dotnet run --project project/net11/Mobile/Smoke --disable-build-servers -- --thokk-route
```

The replay starts with the quick-start Viking in slot 8. It uses seed 57
and full map and creature locations to choose directions. Each step,
attack and inventory action uses the shared touch controls. After a reload,
it checks that inspecting terrain and opening the ring leave the removal
prompt active. It then removes the ring, walks home and checks that a
second reload preserves one unequipped ring holding Thokk’s soul.
The same Viking then buys mead, defeats a Kobold for a Traveling scroll
and reaches the fortress in Asgard. The replay pins shop and combat rolls
and both confused travel destinations. It collects the fortress wand,
spends three wishes on protection and mead and takes Thokk’s soul to Hela.
After another reload, the test verifies that Hela owns the ring, Balder
is back in Asgard and the quest is complete.

The Viking wishes for a Glass Ocarina with the last charge. The replay pins the first untrained
landing, later destination rolls and the Levitation lesson. The Viking
returns to the fortress for supplies, blesses Time Stop and six Strength
potions, phases into the castle and defeats Gymir in melee. Freyr receives
Gymir’s Mimming in Valhalla. Back in the village, the test verifies both
exchanges before and after reload.

On a third trip, the Viking collects two Recharging scrolls from the
fortress and uses the empty wand to wish for a platinum anvil and a ring
of invisibility, recharging once before each wish. The Viking phases
through the Armory wall, trades the anvil for Eitri’s Dwarven Arm and
delivers it to Tyr in Valhalla. The next village reload checks all three
quests and who owns each traded item.

The fourth trip uses Transport to reach the Bazaar. Selling Enchantment
funds three Eyes of Sertrud. Four fortress recharges supply two wishes
for Eyes and two for Invulnerability. The replay pins the blessed Traveling
landing and crosses the white exit to Grynr Halls. After filling two pits
it reloads, checks the three remaining pits, and fills them to recover
Mjollnir. Thor equips the hammer in Valhalla. The Viking cures Fever and
returns home with 1,090 gold and checks all four deliveries after reload.

For Gungnir the Viking collects Phasing from the fortress and crosses the
Bazaar’s west wall into the Temple. The replay chooses “Do nothing for now”
before each sacrifice, repeats each final tap and checks that only the third
sacrifice awards a spear. The Viking takes Gungnir to Odin in Valhalla and
returns home. A village reload checks all five deliveries and all three
captives’ fates.

For Gjall, the Viking collects a Death wand, descends into Mimer’s Well
and waits for Aspenth to swim into the firing lane. The Viking recovers
the horn, climbs out and wishes for a ring of ashes before crossing
Bifrost. Heimdall accepts the horn and starts Ragnarök. The replay reloads
the battle, checks all six deliveries and waits for the outcome. Victory
must appear in the status message and character sheet both live and after
a fresh start from the final save. The test supplies no items, transfers
or staged casualties.

To export the last turn before victory, also set
`MIDGARD_EARNED_VICTORY_FIXTURE="$route/earned-victory.zip"` on the
command above. This saves a checkpoint before each battle turn and keeps
only the last one. The battle is still active when the save opens.
Keep the variable set for the offline Chrome test to load turn 1,688,
wait once and verify victory on turn 1,689 before and after reload.

Pass the melee and Thokk checkpoint paths to the browser test using the same
environment variables. It cancels an attack, confirms one attack and reloads. It then
loads the captured soul, removes the ring and checks its contents offline
after another reload.

To check both checkpoints on Android, install the debug APK on a fresh
disposable AVD named `ThokkTest`. Set `serial` to that emulator’s serial
and run from the repository root after the export above.

```sh
python3 project/net11/Mobile/check-android.py "$serial" "$route/android" \
  --melee "$route/melee.zip" --thokk "$route/thokk.zip"
```

The first check cancels a deliberate attack, confirms it and restarts
on turn 187. The second loads the capture on turn 194, opens and closes
the equipped ring without losing the prompt, then removes it. A restart
on turn 195 must show Thokk in the packed ring.

For a separate visible undead melee check, set `MIDGARD_VAMPIRE_FIXTURE`
to a ZIP path outside the site during Smoke and the Chrome test. This
stages a Vampire next to the Viking. Chrome cancels for free, confirms
one attack, checks the combat message and reloads the saved turn.
Run the same check on a fresh VampireTest emulator with
`python3 check-android.py "$serial" "$evidence/vampire" --vampire "$MIDGARD_VAMPIRE_FIXTURE"`.

### Enchantment in the Deep Caves

Export the turn before the Blacksmith enchants the purchased anvil.
The replay checks cancellation and rejects a target from before reload.
The upgrade must take one turn and consume one scroll. After another
reload the Blacksmith must still own the Platinum Anvil.

```sh
route=$(mktemp -d)
MIDGARD_ENCHANT_START="$route/anvil.zip" python3 dev_info/validate_gameplay.py --fixtures GeneratedSmithTests &&
  dotnet run --project project/net11/Mobile/Smoke --disable-build-servers -- --enchant "$route/anvil.zip"
```

Set `MIDGARD_ENCHANT_START="$route/anvil.zip"` for the offline Chrome check.
On a fresh EnchantTest emulator, run
`python3 check-android.py "$serial" "$evidence/enchant" --enchant "$route/anvil.zip"`.

### Crypt through touch controls

From the repository root, export the Blacksmith’s Deep Caves save before
the climb back toward Eitri. The touch replay follows a separate path.

```sh
route=$(mktemp -d)
MIDGARD_CRYPT_START="$route/deep.zip" python3 dev_info/validate_gameplay.py --fixtures GeneratedSmithTests &&
  dotnet run --project project/net11/Mobile/Smoke --disable-build-servers -- --crypt "$route/deep.zip"
```

The engine test generates the world, buys Phasing and enchants the anvil.
It seeds the Crypt population before the game places gates and artifacts.
The replay uses known locations and seeded rolls. It spends one of the two
remaining Phasing doses and follows the Vampire carrying the Knowledge Helm.
It waits when the Vampire leaves sight and attacks through the melee menu
when visible. A reload on the surface verifies the helm, Platinum Anvil
and final dose. No items or transfers are supplied by the replay.

### Buying five Eyes of Sertrud through touch controls

Each replay starts with the same generated Viking as its engine test.
All three use map and stock knowledge, seeded travel and shop refreshes.
The Viking collects two Enchantment scrolls in the fortress and sells
them for 7,500 gold. No wishes, items or transfers are supplied.

* `--eyes` buys all five Eyes at the Bazaar.
* `--eyes-mixed` buys three in the village, reloading after each purchase
  and waiting for two restocks. It buys the final two at the Bazaar.
  The engine helper settles immediately and waits six turns for the shop
  exit to open. Touch opens it on payment, so the replay carries 1,200 gold
  of debt through the first reload, waits those six turns and then pays.
  It checks the balance and doors before and after settlement.
* `--eyes-transport` takes the fortress Transport scroll and saves it
  for the trip home. Buy five Eyes in the Bazaar and reload there.
  Read Transport to reach the village and reload again. Recall is lethal
  inside the Bazaar.

The first two routes end in the Bazaar. All check the equipped soul ring, settled
debt and five Eyes after reload. The result files compare the Eye count,
turn and remaining gold with the engine. Run from the repository root.

```sh
(
  route=$(mktemp -d)
  export MIDGARD_EYES_START="$route/eyes.zip" MIDGARD_EYES_RESULT="$route/eyes.txt"
  export MIDGARD_EYES_MIXED_START="$route/mixed.zip" MIDGARD_EYES_MIXED_RESULT="$route/mixed.txt"
  export MIDGARD_EYES_TRANSPORT_START="$route/transport.zip" MIDGARD_EYES_TRANSPORT_RESULT="$route/transport.txt"
  python3 dev_info/validate_gameplay.py --fixtures EyeAcquisitionTests &&
    dotnet run --project project/net11/Mobile/Smoke -c Release -- --eyes "$MIDGARD_EYES_START" &&
    dotnet run --project project/net11/Mobile/Smoke -c Release --no-build -- --eyes-mixed "$MIDGARD_EYES_MIXED_START" &&
    dotnet run --project project/net11/Mobile/Smoke -c Release --no-build -- --eyes-transport "$MIDGARD_EYES_TRANSPORT_START"
)
```

### Learning Illusory Self

The Conjurer buys Mead and Traveling, reaches the fortress and learns
Spellcasting from two Knowledge scrolls. Raise Magic increases capacity.
Restore Magic fills the sixth point. Casting spends all six MP. The
touch replay reloads the checkpoint and checks the illusion, spare
Knowledge scroll, skill level and MP. Both drivers compare turn and gold.

```sh
(
  route=$(mktemp -d)
  export MIDGARD_ILLUSION_FIXTURE="$route/illusion.zip"
  export MIDGARD_LESSONS_START="$route/lessons.zip" MIDGARD_LESSONS_RESULT="$route/lessons.txt"
  python3 dev_info/validate_gameplay.py --fixtures ConjurerRouteTests &&
    dotnet run --project project/net11/Mobile/Smoke -c Release -- --lessons "$MIDGARD_LESSONS_START"
)
```

For the optional offline browser check, run
`node project/net11/Mobile/check-browser.cjs "$url"` inside the same
subshell after the replay, with `url` set to the preview. The fixture
captures the Conjurer before casting. Canceling leaves the saves and turn
unchanged. Cast spends six MP and one turn. Wait spends one more turn to
look in all directions. The browser checks the escort’s name, direction
and position before and after an offline reload.

### Delivering Mjollnir without wishes

The `--hammer` replay follows a Viking from the village through the
five-Eye purchase and Transport return, then on to Grynr Halls and Thor.
The merchant opens the doors immediately after payment. Selected rolls
and a known path through the pits allow the Viking to finish with a
spare Time Stop and Blessing scroll. After reload the two drivers compare
Thor’s hammer count, turn, gold, HP and satiety.

```sh
(
  route=$(mktemp -d)
  export MIDGARD_HAMMER_START="$route/hammer.zip" MIDGARD_HAMMER_RESULT="$route/hammer.txt"
  python3 dev_info/validate_gameplay.py --fixtures EarnedHammerTests &&
    dotnet run --project project/net11/Mobile/Smoke -c Release -- --hammer "$MIDGARD_HAMMER_START"
)
```

### Muspelheim through touch controls

From the repository root, export separate turn-zero Vikings in the village
and at the staged fortress entrance. Replay both through the shared Android
and browser commands.

```sh
route=$(mktemp -d)
MIDGARD_MUSPELHEIM_VILLAGE="$route/village.zip" MIDGARD_MUSPELHEIM_START="$route/start.zip" \
  python3 dev_info/validate_gameplay.py --fixtures MuspelheimRouteTests &&
  dotnet run --project project/net11/Mobile/Smoke -c Release --disable-build-servers -- --muspelheim-village "$route/village.zip" &&
  dotnet run --project project/net11/Mobile/Smoke -c Release --no-build -- --muspelheim "$route/start.zip"
```

The village replay tracks shop stock as it refreshes. It buys Mead for 60
gold and Traveling for 258. The Viking drinks the Mead, reads Traveling
while confused, uses a starting Curing potion in Asgard and climbs to the
fortress. The replay checks that 682 gold and one relic survive the return
to the village. Stock refreshes and travel rolls are seeded. Purchase turns
can differ after loading the checkpoint.

Both starts use the fortress supplies, select the Levitation lesson, bless
Time Stop and wish for a glass ocarina. The staged start plays twice.
One trip heads straight for the artifact. The other retreats to the village,
reloads and uses the ocarina's visited lands menu to return to Muspelheim
at a different landing. Both check that the artifact,
spell duration and remaining wand charges survive the relevant reloads.
It uses known item positions. The artifact and trip length vary by world.

### Slaeter’s Sea through touch controls

From the repository root, export both generated turn-zero villages.
Each replay buys Invisibility for 840 gold and walks to a forest
vortex through the shared mobile controls.

```sh
route=$(mktemp -d)
MIDGARD_SEA_START="$route/sea.zip" MIDGARD_SEA_RETREAT_START="$route/retreat.zip" \
  python3 dev_info/validate_gameplay.py --fixtures SeaArtifactTests &&
  dotnet run --project project/net11/Mobile/Smoke --disable-build-servers -- --sea "$route/sea.zip" &&
  dotnet run --project project/net11/Mobile/Smoke --no-build -- --sea-retreat "$route/retreat.zip"
```

In `--sea`, the Blacksmith lands on the ship’s island, takes Skidbladnir
and collects the Amulet of Might afloat.
The test reloads at sea on turn 182 and again back in the village.
It uses selected random rolls and known locations with the same path
search as the engine tests. The return turn can vary.

In `--sea-retreat`, the Blacksmith lands on a separate island. The test
checks that the ship is unreachable on foot, reloads on the vortex,
steps east and then west to return to the forest, and reloads again.
The ship and treasure stay at sea. Each export variable works independently.

### Wasteland expedition through touch controls

From the repository root, run the engine test to export its Blacksmith
save, then replay the expedition with the shared mobile controls.

```sh
route=$(mktemp -d)
MIDGARD_WASTELAND_START="$route/start.zip" python3 dev_info/validate_gameplay.py --fixtures WastelandAccessTests &&
  dotnet run --project project/net11/Mobile/Smoke --disable-build-servers -- --wasteland "$route/start.zip"
```

The checkpoint starts on turn 103 before the first purchase. Reloading
on turn zero can change stock during the opening wait. The replay uses
known directions and selected shop and travel rolls. It buys and pays for
a pick and three scrolls, blesses Traveling, takes the red exit, digs
into the summit and recalls home. Reload on turn 180 must show the War
Vest, the pick, 62 gold and no remaining scrolls from those purchases.
This optional check covers the shared controls without starting a browser
or emulator.

### Vid River landings through touch controls

Reuse the Wasteland checkpoint above to compare two blue exit rolls.

```sh
dotnet run --project project/net11/Mobile/Smoke --disable-build-servers -- --river "$route/start.zip"
```

Both journeys start from the same Crossroads save on turn 117. Five taps
lead to Vid River field (3,7). The route planner knows the terrain and
the location of a Strange Herb. All moves, purchases and scroll uses go
through the shared touch controls.

* From (14,17) there is no walking path to the herb. The Blacksmith
  reads the 600-gold Recall scroll immediately and returns to the
  Village on turn 123 with 2,127 satiety.
* From (63,16) the hero walks to (34,16), but a Bandit takes the herb
  first. Recall returns the hero on turn 166 with 2,084 satiety.
  The separate engine test starts before the turn-103 export and
  records turn 170 on this branch.

Both returns reload with the pick, 62 gold and none of the three purchased
scrolls. These selected rolls compare two outcomes without estimating
the odds of each landing.

### Occupied terrain (#133)

On the map, the player and other creatures fit within 24 by 21 pixels
before outlining, leaving space above them for landmarks. Small sprites
retain their size. Character portraits use the original art.

Smoke compares bare and occupied tiles, including unseen terrain, hidden
traps and fog. The optional PPM above shows a mountain, grass, floor,
water and an open doorway with and without occupants. Keep the terrain
fixture variable exported for the browser check below. On Android use
the following as a separate check on a fresh
disposable AVD named `Wave58Test`. Substitute the actual emulator serial.

```sh
python3 check-android.py emulator-5556 "$evidence/android" --terrain "$MIDGARD_TERRAIN_FIXTURE"
```

Check the screenshots in both orientations. The snowcap should be visible
above the Halcyon immediately north of the gold marker. Hold the tile to
confirm both names without advancing a turn.

### Locus Mastery (#140)

Tap a map tile to confirm a landing. For a distant destination, open
Actions, choose the row and then the column. Closing the panel returns
to the map with the choice pending. The previous autosave stays intact
until the landing is resolved. Confirming costs no extra turn.

Keep the Locus fixture variable exported for the browser check. On a
fresh disposable AVD named `LocusTest`, run the following separately.

```sh
python3 check-android.py emulator-5556 "$evidence/locus" --locus "$MIDGARD_LOCUS_FIXTURE"
```

### Recovery

Use a separate, disposable AVD named `RecoveryTest` with a fresh APK
for destructive fixture injection. This checks map taps in portrait and
landscape, canceled recovery, two corrupt slots, a valid manual slot and
a cold restart. The test refuses an existing save.

```sh
python3 check-android-recovery.py emulator-5556 "$evidence/turn2.zip" "$evidence/recovery"
```

For #131, also check startup time, legibility, interruption and recovery
on a physical phone. For #132, keep upgrade tests, save corruption handling,
long play and the full #111 review separate from the short preview checks.

The Sleep fixture starts on turn 0. Control returns at (33,11) on turn 4.
The forced landing fixture pauses on turn 5. Pick (12,9) and verify turn 8
after restart. Leave both variables set for Chrome. For Android use the
debug APK on a fresh disposable emulator named `SleepTest` and run

```sh
python3 check-android.py "$serial" "$evidence/sleep" --sleep "$MIDGARD_SLEEP_FIXTURE" \
    --forced-landing "$MIDGARD_FORCED_LANDING_FIXTURE"
```

The optional death checkpoint comes from the shared poison and Insanity
test. Keep the variable set for the offline browser run. To test on a fresh
disposable `DeathTest` emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/death" --death "$MIDGARD_DEATH_FIXTURE" --recovery "$MIDGARD_RECOVERY_FIXTURE"`.

For the orb test, keep the fixture variable set for the browser or use a
fresh disposable Android emulator named `OrbTest` with the debug build.
Run `python3 check-android.py "$serial" "$evidence/orb" --orb "$MIDGARD_ORB_FIXTURE"`.
The test uses a supplied orb and checks cancellation, banishment, self-entry
and process restart. It refuses an installation with an existing save.

To check the low-morality warning, use another fresh `OrbTest` installation
and run `python3 check-android.py "$serial" "$evidence/backfire" --backfire "$MIDGARD_BACKFIRE_FIXTURE"`.
Closing the warning must preserve the turn and checkpoint. Accepting
takes one turn and the hero must still be in Vanaheim after restarting.
The browser checks both orb fixtures offline when both variables are set.

For the stair round trip, leave `MIDGARD_STAIRS_FIXTURE` set for Chrome.
Use a fresh disposable `StairsTest` Android emulator with the debug APK
and run `python3 check-android.py "$serial" "$evidence/stairs" --stairs "$MIDGARD_STAIRS_FIXTURE"`.
The supplied forest save starts on stairs at (37,2). Go down to the
caves at (15,13) on turn 1, then back up to the forest on turn 2.

Set `MIDGARD_IDENTIFY_FIXTURE` to a ZIP path outside the site for Smoke
and the offline Chrome check. Cancel once, identify the masked wand,
reload and wish for a ring of invisibility. After another reload the
ring should be in the pack and the wand should have one charge left.
On a fresh IdentifyTest emulator, run
`python3 check-android.py "$serial" "$evidence/identify" --identify "$MIDGARD_IDENTIFY_FIXTURE"`.

Set `MIDGARD_RECHARGE_FIXTURE` for the offline Chrome check. Read the scroll of
Recharging, close the picker without spending a turn, then read it again
and choose the empty wand of wishing. After restart the wand should have
one charge and the scroll should be gone. On a fresh disposable
`RechargeTest` emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/recharge" --recharge "$MIDGARD_RECHARGE_FIXTURE"`.

Set `MIDGARD_WISH_FIXTURE` for a two-charge wand. Cancel once, then wish
for a glass ocarina and reload with one charge left. On a fresh
disposable `WishTest` emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/wish" --wish "$MIDGARD_WISH_FIXTURE"`.

With `MIDGARD_OCARINA_FIXTURE`, the hero starts in the village under
Time Stop. Play without training, reload in Muspelheim and choose
Village after learning Musical Acuity. On a fresh disposable
`OcarinaTest` emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/ocarina" --ocarina "$MIDGARD_OCARINA_FIXTURE"`.

Set `MIDGARD_SHOP_FIXTURE` to check an offline credit purchase, stale
tab rejection, sale and payment without advancing the turn. The fixture
places a Blacksmith in the smithy. The armor costs 96 gold on credit
and sells for 40. Paying the remaining 56 leaves 1,944 gold.
For a fresh disposable `ShopTest` emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/shop" --shop "$MIDGARD_SHOP_FIXTURE"`.

Use `MIDGARD_TRAVEL_FIXTURE` for the blessed Traveling scroll and
`MIDGARD_CROSSROADS_FIXTURE` for the pressed disk at (37,7). Go northwest,
reload at (36,6), then go northwest again. The red exit leads to either
Muspelheim or the Wasteland. With `MIDGARD_BLESSING_FIXTURE`, start
with ordinary Traveling and a Blessing scroll instead.
For the blessed scroll and disk on a fresh disposable `TravelTest`
Android emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/travel" --travel "$MIDGARD_TRAVEL_FIXTURE" --crossroads "$MIDGARD_CROSSROADS_FIXTURE"`.

For Blessing on another fresh `TravelTest` installation, run
`python3 check-android.py "$serial" "$evidence/blessing" --blessing "$MIDGARD_BLESSING_FIXTURE"`.

Set `MIDGARD_SAIL_FIXTURE` to check launching, cargo pickup, offline
reload at sea and return to shore. The fixture stages the approach
and a Knowledge helm and clears creatures from the sea. For Android
use a fresh disposable `SailTest` emulator with the debug APK and run
`python3 check-android.py "$serial" "$evidence/sail" --sail "$MIDGARD_SAIL_FIXTURE"`.

With `MIDGARD_DIG_FIXTURE` set, Chrome checks cancellation, felling a tree
and walking through the opening after reload. It checks one pick swing per tap via
Actions across an offline reload. It also checks canceling the tool choice
and the descent warning, opening a shaft with one wand charge, descending
on turn 2 and attempting to return without a rope after offline reload.
Use a fresh disposable `DigTest` emulator with the debug APK for
`python3 check-android.py "$serial" "$evidence/dig" --dig "$MIDGARD_DIG_FIXTURE"`.

Set `MIDGARD_GJALL_FIXTURE` to a separate ZIP path for Smoke and Chrome
to check free cancellation and one confirmed use of Gjall after restart.
On a fresh GjallTest Android emulator, use
`python3 check-android.py "$serial" "$evidence/gjall" --gjall "$MIDGARD_GJALL_FIXTURE"`.

Set `MIDGARD_VICTORY_FIXTURE` and `MIDGARD_DEFEAT_FIXTURE` to separate
ZIP paths outside the site during Smoke and the Chrome check. These staged
battles start one turn before a result. Chrome waits once and verifies the
result in Messages and Character, including after an offline reload.
On a fresh OutcomeTest Android emulator, use
`python3 check-android.py "$serial" "$evidence/outcomes" --outcomes "$MIDGARD_VICTORY_FIXTURE" "$MIDGARD_DEFEAT_FIXTURE"`.
Use the earned Viking checkpoint in place of the first ZIP to test the
last turn of the six-delivery route instead of a staged win.

Set `MIDGARD_DEATH_WAND_FIXTURE` during Smoke and Chrome to check free
cancellation, the last charge and the restored status after firing west.
The shot can award experience, so compare the saved stats with those
immediately after firing.
On a fresh DeathWandTest emulator, use
`python3 check-android.py "$serial" "$evidence/wand" --death-wand "$MIDGARD_DEATH_WAND_FIXTURE"`.

With `MIDGARD_GEM_FIXTURE` set, Chrome checks free cancellation and a
single westward ray. The hero heals from 10 to 30 HP and retains the gem
on offline reload. The manual save stays unchanged. The target stands
two tiles away so even a minimum range ray reaches it. On a fresh
disposable GemTest emulator, check cancellation, firing and restart with
`python3 check-android.py "$serial" "$evidence/gem" --gem "$MIDGARD_GEM_FIXTURE"`.

Keep `MIDGARD_SCROLL_FIXTURE` set to replay Recall in Chrome. On a fresh
disposable `ScrollTest` emulator with the debug APK, run
`python3 check-android.py "$serial" "$evidence/scroll" --scroll "$MIDGARD_SCROLL_FIXTURE"`.
Move west once, close the item panel without reading and then read Recall.
Restarting should restore (33,11) on turn 2 without the spent scroll.

## Touch and hunger checks

From this directory, set `MIDGARD_HUNGER_FIXTURE` to an unused temporary
zip path. Run `dotnet run --project Smoke -- --touch` to generate a
low-food Viking with a charged fire wand and check map sizing, travel,
hunger, aiming and off-axis shooting. Leave the variable set when running
`check-browser.cjs` against the locally published site. On a fresh
disposable TouchTest emulator with the x64 APK, run
`python3 check-android.py "$serial" "$evidence" --touch "$MIDGARD_HUNGER_FIXTURE"`.
These checks load a test checkpoint and do not require playing to starvation.

## Offline browser

From the Mobile directory, publish the release build. Serve the contents
of wwwroot over HTTPS or on localhost. The development service worker
intentionally does not cache assets.

```sh
dotnet publish Browser/Browser.csproj -c Release --disable-build-servers -o Browser/bin/site
python3 -m http.server 48761 --bind 127.0.0.1 -d Browser/bin/site/wwwroot
```

Open http://127.0.0.1:48761/ and allow the service worker to finish installing
before going offline. Use the same profile and origin when resuming. A
phone needs its own secure origin. The desktop localhost address only
works on the computer running the server.

For the automated test use a second terminal in Mobile. Set CHROME to the
browser executable if needed. The script opens an isolated browser profile.

```sh
evidence=$(mktemp -d)
npm install --prefix "$evidence" playwright-core
cp check-browser.cjs "$evidence/"
(cd "$evidence" && node check-browser.cjs)
```

To include the Faleryn check, generate a checkpoint outside the site and
run the browser test again from Mobile with the same evidence directory.
For the Pages preview, append `/NorseWorld-Ragnarok/` to the server address.

```sh
export MIDGARD_FALERYN_FIXTURE="$evidence/faleryn.zip"
dotnet run --project Smoke --disable-build-servers
(cd "$evidence" && node check-browser.cjs http://127.0.0.1:48761/)
```

The phone layout check eats a packed Faleryn meal and reloads offline.
It uses the dropped wand from the ground, then reloads again to verify
the Viking form and one remaining charge. Closing either menu without
acting leaves both save slots unchanged.

A single IndexedDB transaction replaces the current checkpoint after an
action. The transaction checks the revision read at startup and increments
it on every save to either slot. If a second tab saved first, the stale
session stops. Reload it to resume the last completed save. Close tabs
running older builds before upgrading, since they lack this check.
The service worker caches a versioned application separately.
The browser build keeps trimming off for this first compatibility check.

## Native Android

Use Homebrew on Linux for the JDK and SDK command tools. Install the SDK
packages with Google's package manager after reviewing the license. Use
the .NET SDK that owns the Android workload. Commands assume x86-64 Linux
and the SDK layout used for this experiment.

```sh
brew install openjdk@21
brew install --cask android-commandlinetools
export JAVA_HOME="$(brew --prefix openjdk@21)/libexec"
export ANDROID_HOME="$HOME/Android/Sdk"
export PATH="$JAVA_HOME/bin:$ANDROID_HOME/platform-tools:$PATH"
sdkmanager --sdk_root="$ANDROID_HOME" 'platforms;android-37.0' 'build-tools;37.0.0' 'platform-tools'
dotnet workload install android --skip-manifest-update
for abi in android-arm64 android-x64; do
    dotnet build Android/Midgard.Android.csproj --disable-build-servers \
        -p:RuntimeIdentifier="$abi" -p:AndroidSdkDirectory="$ANDROID_HOME" \
        -p:JavaSdkDirectory="$JAVA_HOME"
done
```

Use the `*-Signed.apk` under `Android/bin/Debug/net11.0-android/android-arm64/`
for an ARM64 phone. Use `android-x64` for an x86-64 emulator. Assemblies
are embedded for sideload testing. These packages use a local debug
signature, have their own app ID and require Android API 24 or later.

The native client writes the three game files as one zip in app-private
storage, flushes a temporary file, then renames it over the prior checkpoint.
The work currently runs on the UI thread. Measure latency and interruption
recovery on hardware before deciding how to schedule saves.

### Optional Linux emulator

Use the environment from the Android build above. Check that the current
user can read and write /dev/kvm before downloading a system image. If
the kernel reports SVM disabled by BIOS on AMD, enable SVM Mode in UEFI
and reboot. See [Android's acceleration guide](https://developer.android.com/studio/run/emulator-acceleration).

Run the setup once, then use the last command for subsequent launches.

```sh
image='system-images;android-36;google_apis;x86_64'
sdkmanager --sdk_root="$ANDROID_HOME" emulator "$image"
"$ANDROID_HOME/emulator/emulator" -accel-check
# Point Homebrew's avdmanager at the SDK containing the downloaded image.
export AVDMANAGER_OPTS="-Dcom.android.sdkmanager.toolsdir=$ANDROID_HOME/cmdline-tools/latest"
avdmanager create avd --name Midgard36 --device pixel_7 --package "$image"
"$ANDROID_HOME/emulator/emulator" -avd Midgard36 -gpu host
```

After the phone boots, use `adb -e install -r /path/to/Midgard-x64.apk`
from another terminal with platform-tools on PATH and one emulator running.
Select Quick start, wait once, step west and rotate. Force stop the app in
Android settings, then reopen it and check turn 2 and position (32, 11).

## First results and next checks

On Linux the shared smoke test and Chrome touch simulation passed 30
actions. Chrome resumed offline at turns 2 and 30 in a 390×844 portrait
and 844×390 landscape test. Both Android APKs built and passed signature
and ABI inspection. The x86-64 APK passed the same route on an Android 16
Pixel 7 emulator with KVM and host graphics. After force stops at turns 2
and 30 it reopened in landscape and portrait respectively, with 30 HP at
(32, 11). At turn 30 the message reset to the village entry text on reload.
The test does not establish full state equivalence. The ARM64 build still
needs a physical phone test. No platform has been selected.

Next, use the same physical Android phone for both clients
before comparing startup, storage, touch accuracy and recovery. Add real
prompt handling and test cancellation before extending the route.

## GitHub Pages

[Play the prototype](https://lucas-albers-lz4.github.io/NorseWorld-Ragnarok/).
Open it online first and let the service worker finish caching the game.
Saves stay in this browser profile. Close all game tabs and reopen online
to pick up a deployed update. Pre-release saves may break across builds.

The fork publishes the root of the dedicated `gh-pages` branch. Only
publish a committed revision that is available on the fork. From the
repository root with the pinned SDK on PATH, prepare and test a preview.

```sh
work=$(mktemp -d)
./dev_info/build-pages.sh "$work/NorseWorld-Ragnarok"
python3 -m http.server 48761 --bind 127.0.0.1 -d "$work"
```

Run the browser check described above with
`http://127.0.0.1:48761/NorseWorld-Ragnarok/` as its URL argument.
After it passes, stop the preview and update the deployment branch
from the same shell. The separate clone contains generated files only.

```sh
git clone --single-branch --branch gh-pages "$(git remote get-url origin)" "$work/site"
rsync -a --delete --exclude='.git' "$work/NorseWorld-Ragnarok/" "$work/site/"
git -C "$work/site" add -Af
git -C "$work/site" commit -m "Publish Midgard $(git rev-parse --short HEAD)"
git -C "$work/site" push origin gh-pages
```

The commit ID in SOURCE.txt identifies the build. No tag or version
increment is needed. To roll back a deployment, revert its commit on
`gh-pages` and push that branch.
