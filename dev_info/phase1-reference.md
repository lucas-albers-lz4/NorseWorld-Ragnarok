# Phase 1 desktop reference

Use [`4bf34c738143dd862de838ade9b91b42879e3158`](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/commit/4bf34c738143dd862de838ade9b91b42879e3158) for the [Phase 1](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/130) Mono baseline. The follow-up that records these results changes documentation only. The reference covers automated Linux play and same-build saves. Human acceptance [#69](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/69) and an unassisted victory remain open.

## Reproduce the checks

Use the pinned revision above in a separate checkout. The active branch supports .NET 11 only.

Use Mono 6.8.0.105, xbuild 14.0, OpenJDK 21.0.13.1 and Java v0.11 locally. Pin sibling BSLib to `30a4d1f241de0bf2d5192c67d2afcf09d443c87d` and ZRLib to `ea2d16d88a9312a9f9b14c9ea723017643ef8002`. Follow the [harness setup](test-harness.txt) for SDL, Xvfb and Java. Keep `ldconfig` on PATH. Run from the game root. Substitute the printed validation directory in the last command.

```sh
python3 dev_info/validate_gameplay.py --compact --fixtures VerticalTravelControlsTests StairRecoveryTests MimerWellTests TravelTests ShopTests
python3 dev_info/validate_gameplay.py --compact --all-heroes --extra-fuzz-seed 10045
python3 dev_info/guide_cases.py --report /path/to/validation/directory/headless.log
```

All 74 focused tests passed. The combined run passed 386 engine tests, 19 scenarios, ten SDL routes and 197 linked guide methods. All 138 Java comparisons passed with 21 known differences. Fuzzing passed 1,000 sequences at seed 15 and 100 at seed 10045. Ten additional SDL sessions exercised travel and key bindings separately.

## Getting through the route

- **[Vertical travel](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/121).** Page Down descends and Page Up climbs or surfaces. Period waits and comma picks up. Inside the pick and Tunneling prompts, use the displayed direction keys, normally period for Up and comma for Down. See [keyboard overrides](test-harness.txt). The pinned SDL backend can miss a single Shift modifier. The legacy rope description still mentions `<`. Follow Options → Keyboard for ordinary travel.
- **Stairs and holes.** Real SDL input took a staged Viking from forest (4,4) at (37,2) through the original stairs to Caves 1 (1,2) and back after F3. The replacement hole went to (1,0). Declining the warning was free. Climbing without a rope cost a turn. A loose rope enabled return after reload. Occupied stair and shaft tests check both actors, room for the guard and refusal when blocked. The smithy route checks door access after payment and reload. [SHOP-06/07](guide-cases.md) cover debt and deliberate breaches.
- **Mimer’s Well.** Two SDL checks used earned saves from the Wave 44 replay. From route slot 60 (SDL slot 8), Svein dived with Page Down on turn 3,272. After F2 and F3 he surfaced with Page Up at the original well (36,4). From route slot 37 (SDL slot 9), afloat with Gjall, he returned there on 3,305. Reloading and waiting preserved Gjall and 69 HP.
- **Continuation.** [Water traps](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/127) flood successive borders on both room types. The staged dry center stays safe until submerged. A save on the trigger retains 19 ticks across slot changes. The next wait floods the center. [ITEM-24](guide-cases.md) checks two [cave-in timers](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/126) alongside a flood. Terrain files before RGT 1.28 lack flood records. Equipment, restored movement and the [#119](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/119) overlap guards passed reload checks. Combining Switch Bodies with potion forms remains a design question.

## Assisted victory

The [Wave 39 Viking route](gameplay-test-matrix.md#wave-39--recognizing-the-return-route-and-finding-freyr) delivered Gungnir to Odin on turn 2,771 and Mimming to Freyr on 3,477. Svein sounded Gjall on 3,479 and won on 3,514 with 78 HP. A fresh load preserved both deliveries and all five attacker deaths. Waiting to 3,515 produced no second outcome. Both logs and all 123 save components matched the Wave 44 runs.

This script drives the engine directly. It checks that the GUI change left quest and save behavior intact. The separate SDL sessions test keyboard dispatch. The route used a selected turn-zero world, seed 69, scripted actions, direct trade and prior map, target and stock knowledge. No wishes, supplied gear or mid-route restarts. An earlier alternative froze in Niflheim before the second delivery.

To repeat with the private evidence, run `bash replay.sh 4bf34c738143dd862de838ade9b91b42879e3158 repeat` from Wave 45’s `route/` with a fresh label and the retained Wave 44 inputs, drivers and reference saves. The public suite uses staged delivery and battle controls.

## Residual risks

**[Startup](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92).** Equipment, Recall and locale/resource checks passed in suite order and in the [earlier focused run](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/blob/d0c6e3745fba3d7ad51add36e28ef4f2e87fc794/dev_info/phase1-reference.md). The XML handle leak was fixed in `2d43481`. The original intermittent cause remains uncertain. On recurrence retain the first stack, harness log, session and test order before the next initialization. Compare the affected fixtures alone and in suite order.

**[Shutdown](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/112).** Q and Exit returned zero in ten travel sessions. The combined run recorded 15 normal exits and relaunches across fresh heroes and loaded worlds. The harness stops each last process separately. An earlier dummy-video probe skipped the event loop and crashed once in SDL_FreeSurface after reload. Native surface ownership and leak freedom remain unverified. Compare the same move, save, preview and two sight-mode loads on dummy video and X11 through Run and direct disposal. Retain the first native stack.

Existing development saves have no compatibility guarantee. The [release policy](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/129) requires loading earlier public saves starting with the first public mobile release.
