# Phase 2 — .NET 11 desktop and test build

[Migration issue #129](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/129)
tracks acceptance. Mono remains the default. Both builds use the same gameplay
sources, resources and test inputs. Keep changes to game rules out of this work.

## Approved cutover

After behavioral parity and desktop review, support only .NET 11. Replace
the default launcher and validation commands, retire the Framework 4.5.2
solution and Mono-specific staging, and keep the same-build regression tests.
Preserve the historical control through the pinned revision and instructions.
Run the clean build and full suite again before starting #128.

## Linux quick start

Install the .NET 11 SDK and put its directory on PATH. The tested version is
11.0.101. The SDK selection in `project/net11/global.json` permits later stable
patches in the same feature band. Run these commands from the game checkout.
See [test-harness.txt](test-harness.txt) for the existing Java and SDL test
prerequisites. An interactive game needs a desktop display.

```sh
(cd project/net11 && dotnet --version)
python3 dev_info/validate_gameplay.py --net11 --fixtures WorldStateTests
python3 dev_info/play_session.py --net11
```

Each invocation builds Release into a fresh temporary directory. The launcher
prints a private session path and a command for reopening that session with
its saves. Keep that directory if you want to resume. Use a writable, executable
temporary filesystem with room for the game copies. For the comparison suite
fetch the Java reference once, then run the following commands.

```sh
./dev_info/fetch-java-dist.sh
python3 dev_info/validate_gameplay.py --net11 --all-heroes --extra-fuzz-seed 10045
python3 dev_info/guide_cases.py --report "$RESULTS/headless.log"
```

Set `RESULTS` to the printed validation directory before the guide report.
Leave off `--net11` for the Mono control. Retain both logs and the unmodified
inputs. To compare the same six turn-zero saves across processes, use one
uncompacted all-heroes run as input for both commands.

```sh
python3 dev_info/validate_gameplay.py --replay-starts "$RESULTS"
python3 dev_info/validate_gameplay.py --net11 --replay-starts "$RESULTS"
```

Compare each pair of `start-*/source.txt` paths and hero logs. A matching pass
count alone cannot establish identical state. When output differs, compare
the starting state and the first affected turn before updating expectations.
Use disposable copies for fixture generation. The harness can overwrite saves.

## What changed

- [Phase 1 control](phase1-reference.md) at `4bf34c738143dd862de838ade9b91b42879e3158`.
  The existing sibling setup script fetches missing BSLib at
  `30a4d1f241de0bf2d5192c67d2afcf09d443c87d` and ZRLib at
  `ea2d16d88a9312a9f9b14c9ea723017643ef8002`. Check its warnings for
  existing checkouts and verify clean sources before comparing results.
- Six SDK projects under `project/net11` compile both siblings, engine, desktop,
  test runner and fixture harness. C# 13 preserves the existing meaning of
  `field` in property accessors. Keep the original assembly metadata.
- Use the checked-in Jint, NVorbis and NUnit assemblies. The runtime supplies
  buffers, memory and unsafe helpers. No package upgrade is part of this step.
- `NWR.Engine/LegacyEncoding.cs` registers legacy code pages before game
  data loads. `NWR/Platform.cs` resolves the desktop ZRLib SDL2,
  image, mixer and ttf imports on Linux. CoreCLR does not apply Mono's dllmap.
  SDL loads on demand. The game still expects resources beside its binaries.
- Review SDK warnings before expanding platform support, particularly
  BSLib's unsupported Thread.Abort call, obsolete WebClient use, byte counts
  and partial reads. Successful desktop tests cover only the paths exercised.

## Initial Linux comparison on 2026-12-30

The .NET 11 run passed all 11 jobs. Against the retained Phase 1 Mono run,
the same 386 engine methods passed in a different order. All 197 selected
guide methods are included in that count. All 19 integration scenarios
passed in the same order. Both fuzz reports matched after removing timestamps
for seeds 15 (1,000 sequences) and 10045 (100 sequences).

All 138 Java comparisons passed with the same 21 known differences. Only
three lines changed. Java drew a different confusion renewal duration and
different starting wands for Sage and Conjurer. The C# values agreed.
The standalone .NET harness passed 14 checks in a disposable checkout.

The ten Xvfb jobs covered Midgard, Oldman, temple, shops and six new heroes.
They exercised SDL input, audio signal with a dummy driver, saving and
relaunching. Both runtimes then replayed the same six .NET turn-zero
starts. All six hero action logs and all 18 resulting slot 10 files
(`.rgp`, `.rgt`, `.rgj`) matched byte for byte. This sample covers melee,
archery, forging, identification, effect expiry and waiting with a marker.
It does not establish general save compatibility or full route parity.

Several clean builds exited during compilation without a compiler diagnostic.
A traced successful build left an MSBuild server holding the validation lock
after the CLI returned. Isolated builds now disable build servers to keep
their lifetime inside the session. This removes a source of interference.
The cause of the intermittent exit remains unconfirmed. Keep the output
and temporary directory on recurrence. The first three clean builds with
servers disabled passed, including the continuation driver and two repeats
of the 17 vertical control and world state checks.

## Save continuation trial

Run `python3 -B dev_info/check_runtime.py` with both toolchains available.
Each case captures slot 8 independently on each runtime. Fresh processes
reload it, play forward, save to slot 9 and reopen. A third trial gives
.NET 11 a copy of the Mono capture. The driver keeps the original inputs,
logs and output files in the printed directory. It compares the state traces,
a post-action RNG sample and all three files for both slots byte for byte.

The old slot 8 fixture lacks unidentified item names. Its startup shuffle
uses a separate random generator. The first raw difference was the wand
prefix at byte 899 of the nested inventory capture. Set the four prefix
groups in database order **only when staging the old fixture**. Reopening
uses the persisted mapping. No production random generator changes.

The first trial passed on Linux. Two nested Red Bags retained the torch
and both ownership links while a three-turn protection effect expired.
The smithy retained 300 in debt and both closed doors through equipping.
Payment and a simulated inventory refresh restored the doors and balances.
Two cave-ins with two and five ticks left expired separately alongside a
20-turn flood. This exercises a disposable upgrade sample with the same
format. No public format migration or pre-release compatibility is implied.

## Extended comparison

Engine candidate `c68da198f49393f888121cf85848067500156379` passed all 11
Linux jobs with the same test counts, guide coverage, Java classifications
and two fuzz summaries as the Phase 1 control. The instrumentation in
`check_runtime.py` also runs the seeded Viking armor and forest route.
The first comparison recorded identical player snapshots for every turn
from 1 through 315 and all 3,782 traced BSLib draws. The Viking paid 300
for an Iron Shield, met Oldman on turn 126, made 26 melee attacks and
earned DemonBane with 167 XP. All nine files for the purchase, meeting and
reward checkpoints matched byte for byte. This comparison covers one fixed
route. The test driver knows the map. It does not establish unassisted play
or cover randomness outside the instrumented generator.

## Shared engine and desktop review

The `NWR.Engine` project compiles the game without GUI sources, SoundEngine
or OggChunkLoader. The desktop project references the engine and retains
access to internal gameplay helpers for inventory and targeting. The harness
references only the engine. The comparison driver exercises its standalone
output in a private game with no desktop assembly, Jint or NVorbis. All 14
harness checks passed in this configuration. Desktop dialogue still uses
Jint. ZRLib itself still contains native bindings.

- **Controls and audio.** The main window owns the live desktop buttons
  and its current instance. Shared data retains the control descriptions.
  The input delegate, graphics styles, sound kinds and reverb settings live
  beside `INwrHost`. Check the classic and modern views, target selection,
  cancellation and audible sound during desktop review.
- **Prompts.** `NWMainWindow.ShowInput` installs a callback for the Wish
  and Extinction prompts. `InitTarget` holds a pending request. NPC dialogue
  reports whether it opened. A touch host must keep the same pending state
  until a choice or cancellation and prevent duplicate submissions.
- **Storage.** `NWResourceManager.GetAppPath` derives the root from the
  executing assembly. `NWGameSpace.GetSaveFile` and `CheckPath` assume
  writable storage under that root. Separate packaged resources from
  writable, durable saves. Android needs private app storage. The browser
  prototype needs persistent storage and a test after closing the tab.
- **Lifecycle.** `GlobalVars` holds the active host, world and database.
  Keep one active game per process during these checks. Test suspension
  at a completed turn and recovery after interruption during a write.
  Check resource loading and script execution on each target before
  relying on trimming or ahead-of-time compilation.

The Mono desktop smoke run passed the save and relaunch display checks
and the equipment interaction. All 26 selected Mono shop, disruption horn
and vertical control tests passed.

## Remaining acceptance work

Record human desktop review and the verified engine revision for both
prototypes. Keep the comparison evidence with the review.

Development saves may change. Starting with the first public mobile release,
preserve saves from every supported public format, including skipped upgrades.
Use an explicit public format version. Archive each release's three save files,
build revision, commands and expected state. In a disposable copy, load each
format, play further, save and reopen. Preserve the original until validation
succeeds and reject newer unknown formats safely. Trial this procedure with a
sample before release.
