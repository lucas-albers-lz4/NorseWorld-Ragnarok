# Phase 1 desktop reference

[Phase 1](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/130) remains open. **The default SDL keys for ordinary vertical travel trigger other actions.** Use this snapshot to check a travel fix against the same flood, startup and quest tests.

## Reproduce the checks

Game source `00b94357cdf758bd9fdca4898489a6e11b2c949a` on Linux with Mono 6.8.0.105, xbuild 14.0, OpenJDK 21.0.13.1 and the local Java v0.11 distribution. Use sibling BSLib `30a4d1f241de0bf2d5192c67d2afcf09d443c87d` and ZRLib `ea2d16d88a9312a9f9b14c9ea723017643ef8002`. See the [harness](test-harness.txt) for SDL, Xvfb and Java setup. Make sure `ldconfig` is on the launcher's PATH. Run from the repository root with the accompanying guide register. The runner makes private copies.

```sh
python3 dev_info/validate_gameplay.py --compact --fixtures WaterTrapTests DisruptionHornTests EquipmentSlotTests RecallTests LocaleLoadsAndDisposesTests SwitchBodiesTests TransformationTests
python3 dev_info/validate_gameplay.py --compact --all-heroes --extra-fuzz-seed 10044
python3 dev_info/guide_cases.py --report /path/to/printed/validation/directory/headless.log
```

All 65 focused tests passed. The first combined command ended with status 143 before completion. A fresh run at the same revision passed 378 engine tests, 19 scenarios, ten SDL routes and 197 linked guide methods. The 138 Java comparisons included 21 known differences. Seed 15 passed 1,000 sequences and seed 10044 passed 100. The separate Java water-trap reproduction is outside that comparison count.

## Continuation checks

- [Water traps](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/127) now flood the next border without drowning actors on dry ground. [TRAP-28 and TRAP-33 to TRAP-36](strategy-guide-tests.md) use staged chambers. Saving on the trigger preserves 19 ticks through fresh load and slot switches. The next wait floods the center and kills the Viking. ITEM-24 checks a flood alongside two Disruption timers. Terrain files before [RGT 1.28](test-harness.txt) lack active flood records.
- Staged tests check equipment after reload, a guard traveling through an occupied shaft, refusal when the party cannot fit, and movement after Restoration. [Switch Bodies](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/119) still refuses an overlapping potion form in either order and keeps the unused item. The design question remains open.
- The [Wave 39 Viking route](gameplay-test-matrix.md#wave-39--recognizing-the-return-route-and-finding-freyr) matched the pre-fix replay at `9324ee5` through both deliveries and victory. Odin took Gungnir on turn 2,771 and Freyr took Mimming on 3,477. Svein sounded Gjall on 3,479 and won on 3,514 with 78 HP. After a fresh load, both deliveries remained complete and all five attackers stayed destroyed. Waiting to turn 3,515 produced no second outcome.

The earned route used a selected turn-zero world, seed 69, scripted commands, direct trade and map, target and stock knowledge. It used no wishes, supplied gear or mid-route restarts. An earlier branch froze in Niflheim before the second delivery. To repeat the earned route with the private Wave 44 evidence, run `bash replay.sh 00b94357cdf758bd9fdca4898489a6e11b2c949a repeat-candidate` in its `route/` directory with a fresh label. It needs the retained Wave 39 inputs and drivers. The public suite includes separate staged delivery and outcome controls. An unassisted victory remains open.

## Open risks and reproduction

**[Default controls](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/121).** In a staged slot 8 world on the forest stair at (37,2) in field (4,4), comma triggers Pickup All. Shifted period and comma also spent turns without traveling. The main panel has no stair button. On a replacement hole with a loose rope on the ground, comma took the rope and period waited. At the Tunneling prompt, comma spent one charge and one turn without moving the hero.

In a private options file at `9324ee5`, setting `MoveDown=D` and `MoveUp=U` allowed descent to Caves 1 field (1,2) and return after F3. On the replacement shaft to (1,0), N declined at zero cost. Picking up the rope allowed descent and return after F3. Retest with untouched defaults, existing options, conflicting custom keys, a bare floor, ground items, tool targeting and surfacing from Mimer’s Well. The automated quest driver sends movement directly and bypasses key dispatch.

**[Startup](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/92).** The previously affected equipment and Recall fixtures and all 12 locale and resource checks passed in a focused run and in suite order. The XML handle leak was fixed in `2d43481`. The original intermittent cause remains uncertain. On recurrence retain the first stack, harness log, session and test order before the next initialization. Compare the two affected fixtures in a fresh process against their position in the full run.

**[Shutdown](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/112).** Q and Exit returned zero after both private travel sessions. The combined run recorded 15 successful menu exits and relaunches under Xvfb across six fresh heroes and loaded worlds. The driver stops the last process separately. The original dummy-video probe skipped the event loop and crashed once in SDL_FreeSurface after reload. Pinned SDL2Screen creates a renderer and frees a window-owned surface. Native ownership and leak freedom remain unverified. Compare the same move, save, preview and two sight-mode loads on dummy video and X11, first through Run and then with the original direct lifecycle. Retain the native stack on failure. No dependency changes or human desktop acceptance.
