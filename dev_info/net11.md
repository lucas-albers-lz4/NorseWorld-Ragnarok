# .NET 11 build and validation

The desktop game, shared engine and test tools use .NET 11. This is the
only supported runtime. [Issue #129](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/129)
tracks migration evidence and desktop review.

## Linux quick start

Install the .NET 11 SDK, Python 3.8+, Git and the SDL2 runtime libraries
(core, image, mixer and ttf). The tested SDK is 11.0.101. The SDK selection
in `project/net11/global.json` permits later stable patches in the same feature
band. Put `dotnet` on PATH. If absent, the launchers check DOTNET_ROOT and
then `~/.local/share/nwr-dotnet/11.0.101`. For direct commands with a private
installation, add its directory to PATH first.

From the game checkout, launch the desktop game with existing local saves.

```sh
./play-cs.sh --normal-play
```

The launcher fetches missing sibling libraries, builds Release incrementally
and stages the runtime next to the resources. Use `NWR_FORCE_BUILD=1` for
a full rebuild. To build all six projects without launching the game, use
the SDK solution.

```sh
./dev_info/ensure-sibling-libs.sh
(cd project/net11 && dotnet build NWR.slnx -c Release --disable-build-servers)
```

## Private sessions and tests

See [test-harness.txt](test-harness.txt) for the Java and SDL test
prerequisites. Each command below uses a fresh private directory. The
play launcher prints a relaunch command. Keep that directory to resume.
The audio pack generator discovers UI sounds from staged C# sources.

```sh
python3 dev_info/play_session.py
python3 dev_info/validate_gameplay.py --fixtures WorldStateTests
python3 dev_info/check_runtime.py
./dev_info/fetch-java-dist.sh
python3 dev_info/validate_gameplay.py --all-heroes --extra-fuzz-seed 10045
```

Set `RESULTS` to the validation directory printed by the last command
for the guide report and replay of the six turn-zero saves.

```sh
python3 dev_info/guide_cases.py --report "$RESULTS/headless.log"
python3 dev_info/validate_gameplay.py --replay-starts "$RESULTS"
```

Use `python3 dev_info/check_runtime.py --reference "$REFERENCE"` for an
exact comparison to an earlier retained runtime check directory. Keep the
input captures, hero logs and snapshots together. A matching pass count
alone cannot establish identical state. Compare the first affected turn
before updating expectations. Never run fixture generation on local saves.

### English and Russian resources

Run `python3 dev_info/check_localization.py` offline with Python 3.8+.
Use `--root PATH` to inspect another checkout. The command reads source
files and XML without building the game or touching saves.

A nonzero exit indicates a missing or invalid resource, ID, text, name,
placeholder or required Russian dialogue. The expected text IDs include
diary and prefix ranges from `RS.cs`. The database excludes event handlers.
Prayer and sacrifice use position-dependent grammatical tokens in Russian.

Review warnings separately. They flag possible English text in Russian,
placeholder descriptions, missing English dialogue files and numeric tokens
in desktop grammar messages. Check actual wording, inflection, screen fit
and dialogue actions in the game. The static check cannot verify them.

## Historical control

Reproduce the [Phase 1 Mono control](phase1-reference.md) at
`4bf34c738143dd862de838ade9b91b42879e3158` in a separate checkout.
The last dual-runtime revision is `0b12def`. Its `check_runtime.py`
produces the reference directory for the pre-cutover comparison. Use
the instructions at that revision for historical runs.

## What changed

- [Phase 1 control](phase1-reference.md) at `4bf34c738143dd862de838ade9b91b42879e3158`.
  The existing sibling setup script fetches missing BSLib at
  `30a4d1f241de0bf2d5192c67d2afcf09d443c87d` and ZRLib at
  `ea2d16d88a9312a9f9b14c9ea723017643ef8002`. Check its warnings for
  existing checkouts and verify clean sources before comparing results.
- Six SDK projects under `project/net11` compile both siblings, engine, desktop,
  test runner and fixture harness. C# 13 preserves the existing meaning of
  `field` in property accessors. Keep the original assembly metadata.
- Use the checked-in Jint and NUnit assemblies. The runtime supplies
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

Run `python3 -B dev_info/check_runtime.py` to capture slot 8 for each case.
Fresh processes reload it, play forward, save to slot 9 and reopen.
A second trial uses a copy of the captured input or the retained reference
when supplied. The driver keeps the original inputs,
logs and output files in the printed directory. It compares the state traces,
a post-action RNG sample and all three files for both slots byte for byte.

The old slot 8 fixture lacks unidentified item names. Its startup shuffle
uses a separate random generator. The first raw difference was the wand
prefix at byte 899 of the nested inventory capture. Set the four prefix
groups in database order **only when staging the old fixture**. Reopening
uses the persisted mapping. No production random generator changes.

The Linux comparison passed on both runtimes and on .NET 11 using the Mono captures. Two nested Red Bags retained the torch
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

## Cutover validation on 2026-12-30

The .NET 11 default passed all 11 Linux jobs after removing the Framework
projects and compatibility assemblies. The same 386 engine methods, 197
guide checks, 19 integration scenarios, 138 Java comparisons and 1,100
fuzz sequences passed. The reference run retained the same 21 known Java
differences. Save continuations and the 315-turn route matched the retained
dual-runtime evidence. All 14 standalone harness checks passed.

The first private desktop run missed inventory audio because the effects
generator scans C# files for sound names. Restoring those inputs fixed
the missing pack. The full rerun verified silence at volume 0 and signal
at 255. The tooling suite now includes a check for the inventory effect.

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

### Regression comparison through the upstream merge

The wave 82 trial ran `check_runtime.py` on fork master `7074f83` and
on pre-merge validation `f9779ee`. Each run supplied a separate
`--reference` directory for the integrated build. The pack, credit and
roof replays matched both references. Against the pre-merge build the
shop and forest route and all nine save files also matched exactly.

The strict master comparison stopped at the forest trace. All 4,107
lines aligned. On 130 lines only the equipped soul ring's bonus differed
under the approved soul capture rule (#136). Slots 11 and 12 each
differed by one byte in the player file, corresponding to the new soul
IDs 59 and 98. The other seven files matched. The strict comparator
continues to report this gameplay difference.
