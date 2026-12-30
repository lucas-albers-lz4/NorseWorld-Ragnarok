# Phase 2 — .NET 11 desktop and test build

[Migration issue #129](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/129)
tracks acceptance. Mono remains the default. Both builds use the same gameplay
sources, resources and test inputs. Keep changes to game rules out of this work.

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
- Five SDK projects under `project/net11` compile the two siblings, game,
  test runner and fixture harness. C# 13 preserves the existing meaning of
  `field` in property accessors. Keep the original assembly metadata.
- Use the checked-in Jint, NVorbis and NUnit assemblies. The runtime supplies
  buffers, memory and unsafe helpers. No package upgrade is part of this step.
- `NWR/Platform.cs` registers legacy code pages and resolves ZRLib's SDL2,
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

One build exited early without a compiler diagnostic. Rebuilding in the same
directory succeeded, as did a fresh build under the same temporary parent.
Keep the build output on recurrence. The cause remains unknown.

## Remaining acceptance work

Start host isolation with the prompt and targeting calls in
`project/Game/INwrHost.cs`. Inventory, dialogue and screen changes still
refer to GUI types and synchronous callbacks. Audio exposes ZRLib reverb.
Audit initialization, current-directory paths and save ownership before
choosing browser or Android adapters in #128.

Compare random draws and gameplay state per turn for combat, charged items,
effects, quests, map edits and delayed events. Exercise nested containers,
timed effects, pending cave-ins and outstanding debt through exit, reload
and continued play. Record desktop review and the accepted revision for #128.

Development saves may change. Starting with the first public mobile release,
preserve saves from every supported public format, including skipped upgrades.
Use an explicit public format version. Archive each release's three save files,
build revision, commands and expected state. In a disposable copy, load each
format, play further, save and reopen. Preserve the original until validation
succeeds and reject newer unknown formats safely. Trial this procedure with a
sample before release.
