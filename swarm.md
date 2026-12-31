# Gameplay validation swarm

## Goal

Validate gameplay on the shared C# engine. Support separate Android and
web builds with the same rules, retaining the desktop harness as a reference.
Keep platform storage, input and lifecycle tests separate from the gameplay
matrix. Preserve the headless `INwrHost` boundary.

The immediate scope is [Phase 7, issues #64–#69](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/64), followed by focused mechanics investigations guided by actual failures. Keep the current remake behavior distinct from Java and DOS behavior unless the owner decides which rule should govern a particular case.

## How we work on this fork

Push only to the owner's [fork](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok). Leave upstream submissions to the owner. Keep a discrete mechanics fix and its regression test together so the commit can be cherry-picked. Keep unrelated test infrastructure and planning changes separate.

Check remaining quota after each wave. Stop and checkpoint at 10% remaining or less. Above 10%, start the next wave once integration passes. Choose the highest priority from the [gameplay matrix](dev_info/gameplay-test-matrix.md) and continue without waiting for approval. File a fork issue for a new finding we defer, with the first failed step or the evidence still needed. Link existing issues instead of duplicating them. Prioritize save integrity, quest blockers and tests that can distinguish real progress from a success message. Reorder or revise the plan as evidence changes.

Run selected classes during development with `python3 dev_info/validate_gameplay.py --fixtures QuestValidationTests WorldStateTests`. Use the full matrix for integration. Keep agents in independent game directories and assign one writer per shared file.

Choose independent guide experiments from the [case register](dev_info/guide-cases.md) with `python3 dev_info/guide_cases.py --next`. Prioritize a useful combination or progression blocker alongside the current route. Let the integrator update the shared register with each verified method, run `--check` and use `--report PATH/TO/headless.log` on the existing integration log. Preserve discoverable combinations and track differences from the guide separately.

## Handoff for the next session

The [four audits](dev_info/audit/README.md), [14 deferred findings](dev_info/remake-policy.txt), [test oracle policy](dev_info/test-oracle-policy.txt) and [follow-ups](dev_info/follow-ups.txt) cover #65–#68 locally. Review the policy with the owner before adopting any disputed rules. The owner deferred the [human Midgard run](dev_info/playability-acceptance.txt) for #69 and audio quality review. Continue automated gameplay validation independently. The upstream cleanup commits are outside this validation branch.

Run `python3 dev_info/validate_gameplay.py --all-heroes` after fetching the Java reference. The [gameplay test matrix](dev_info/gameplay-test-matrix.md) records class coverage, controlled quest setups and the next routes. Use the forest route as a working example of replacing staged encounters with real movement and melee. Assign independent routes to workers, keeping travel, item acquisition and victory assertions separate until they can run in one world. The lead owns the shared runner and integration. Use the [harness guide](dev_info/test-harness.txt) to replay inputs and share checkpoints. Keep screenshots, commands and the three starting save files together.

The village save exposed repeated equipment bonuses. Before the fix, armor rose from the stored 4 to 8 on first load and 12 on reload. Damage changed from 17–33 to 19–41 and then 21–49. The C# regression checks the stored totals, removal and restoration of equipment, and removal of a ring effect alongside a timed effect. The fix preserves stored totals. A save that already contains inflated values needs separate investigation.

## Swarm roles and limits

Use one lead and up to three workers. The owner requested these assignments. Check model availability before spawning. Give each worker a concrete task, a private workspace and a bounded test command. Only the lead integrates shared files.

| Role | Model | Reasoning |
| --- | --- | --- |
| Lead, integration and independent review of risky changes | `gpt-6.3-astra` | high |
| Complex mechanics or save integrity | `gpt-6.3-astra` | high |
| Independent gameplay routes or Java comparisons | `gpt-6.2-sol` | high |
| Routine regression tests | `gpt-6.2-sol` | medium |
| Standalone documentation or evidence gathering | `gpt-6-luna` | medium |
| Unusually difficult root-cause investigation | `gpt-6.3-astra` | xhigh |

Full-history workers inherit the lead model and effort. To change either, explicitly pass `fork_turns="none"`, `model` and `reasoning_effort` to `spawn_agent`. Include the repo path, relevant evidence, expected result, isolation requirements and fork-only restrictions in the standalone brief. Record assignments and any fallback in the handoff. Have a second agent review high-risk changes and verify them with tests.

Use focused fixtures and saved-start replays during development. The lead runs one full integration on the combined changes per wave. Repeat for high-risk changes or fixes after a failed integration. Reuse the same build for 100 additional sequences with a different seed each wave. For wave 9, run `python3 dev_info/validate_gameplay.py --compact --all-heroes --extra-fuzz-seed 10009`. Increment the extra seed for each new wave. Keep the default 1,000 sequences at seed 15 as the comparison baseline. Report both outcomes and replay any failures separately.

## Baseline and isolation

- Baseline fork revision at planning: `b0d64c2`. Record the actual fork and dependency revisions on every run.
- Use the [.NET 11 build](dev_info/net11.md). The [Mono baseline](dev_info/phase1-reference.md) is historical.
- Tested dependency revisions: BSLib `30a4d1f241de0bf2d5192c67d2afcf09d443c87d`; ZRLib `ea2d16d88a9312a9f9b14c9ea723017643ef8002`. The CI workflow pins these revisions.
- Give each headless worker a separate git worktree **and separate sibling BSLib and ZRLib checkouts and build outputs**. The solution resolves these libraries relative to the game checkout. Tests share slot 8, binaries, logs and generated reports. Wait for the game to exit before rebuilding or restaging binaries. Replacing a running test executable coincided with a native Mono crash during validation.
- `run-tests.sh` creates a private TMPDIR for fixed journal and ghost filenames. For direct `dotnet` invocations, set a separate TMPDIR per worker. The play session tool creates its own game and library copies.
- Share only immutable reference inputs, or copy them per worker. Do not alter existing player saves. Check generated fixture diffs and do not commit regenerated timestamps or logs unless a task explicitly calls for updated fixtures.
- Build and run `./dev_info/run-tests.sh` in the isolated workspace. Record .NET SDK, Java, dependency revisions, test exits, skipped checks, fuzz seed, and report locations. Run targeted tests while developing, then Tier B and Tier C for integration.

### Baseline recorded 2026-12-28

An isolated worktree at fork revision `b0d64c2` with the test launcher corrected to stage Jint, the pinned libraries above, Mono 6.8.0.105 and OpenJDK 21 built successfully. Tier B and Tier C passed, including all 1,000 fuzz sequences with seed 15 and the Java comparison. An explicit `ab-diff` run passed all 12 checks, including two existing `KNOWN_DIFF` text-file comparisons. The baseline log was written to temporary storage. The updated GitHub Actions workflow still needs a remote run.

After the equipment and effect fixes, `./dev_info/run-tests.sh` passed 68 Tier B tests and 18 Tier C scenarios, including 1,000 sequences with seed 15. Both `mono NWR.Harness.exe save-load-roundtrip` and `mono NWR.Tests.exe ab-diff` passed separately. The three bundled saves passed `--smoke`. Replaying the documented village commands with `--fast` produced the same final screenshot of the guardsman's dialogue on turn 2.

## Optional MCP tools

Use the local commands while all workers have shell access. If agents need a shared tool interface, wrap the play harness in a local MCP server with one isolated session per worker. Expose start, step with screenshot, checkpoint, replay and named headless scenarios. Keep file access within the session and use explicit fixture names. For workers without `gh`, [GitHub's official MCP server](https://github.com/github/github-mcp-server) can provide read-only access to issues, pull requests and Actions logs. Neither server is required for local testing.

## Upstream review

Wave 76 integrates all six commits through `186de5a` into validation.
The fork keeps .NET 11, pinned sibling libraries, engine type namespaces
and existing save and gameplay contracts. Keep the retired Framework
project, config files and NWR.exe launcher out of the build.

| Commit | Integration |
| --- | --- |
| `fd429e8` | Retain compatible C# cleanup. Keep fork item initialization, targeting, trader behavior and pinned library helpers. |
| `eedb133` | Keep all 323 effects. Stage desktop effects and generate only missing paths. No upstream songs. |
| `f46ec65` | Preserve the upstream notice unchanged with the recordings. Original licenses remain unverified. |
| `00abbaf` | Support optional desktop fullscreen with 800×600 logical mouse coordinates. Default stays windowed. |
| `118a281` | Take equivalent deanimation ray cases and compatible type moves. Preserve shared engine type boundaries. |
| `186de5a` | Retain compatible cleanup and preserve disposal for fork-owned attributes, journal, targets, effects and save lists. |

## Java comparison: enabled baseline and limits

The Java v0.11 distribution is installed locally under the gitignored `nwr-dist-v0.11.0-win/`; `./dev_info/fetch-java-dist.sh` prepares it in another checkout. The local JDK supports `./dev_info/ab-java-constants.sh`. CI fetches the Java reference, verifies the game and library JAR hashes, and requires the `OK  ab-diff` marker in the headless log so a missing reference cannot silently skip the comparison.

The automated `ab-diff` now runs seven creature turn-eligibility cases in both runtimes and compares language files and save headers. Four other checks exercise C# alone. Two text files allow `KNOWN_DIFF` results. Review their actual changes because the allowance covers each entire file. `--all` otherwise skips `ab-diff` if the JAR is absent.

Extend the isolated Java comparison one operation at a time with equivalent preconditions and observable results. Record the Java release, input fixture, game state, random seed where applicable, result, and any known differences. Java world generation and random number behavior may differ; identical seeds alone are not a valid oracle. The existing manual Java/C# Oldman protocol is in `dev_info/ab-test-java-vs-cs.txt`.

## Execution waves

1. **Verify the baseline.** Build with the pinned sibling libraries; run Tier B, Tier C, and `ab-diff`. Record failures separately from environment problems and investigate flaky results before assigning mechanics fixes.
2. **Reconcile [#65](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/65).** Assign combat, effects, AI, and serialization checklists independently, at most three workers at once. For each BUG/ASYMMETRY row, cite the issue, merged fix, and applicable evidence; identify genuine `DEFER` rows. The lead owns shared README changes and integration.
3. **Write policies in order.** Use the reconciled DEFER list for [#66](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/66), then write the Java/remake/DOS oracle policy for [#67](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/67), then refresh operational notes for [#68](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/68). Workers may collect evidence in parallel, but dependent conclusions require the preceding output.
4. **Exercise playable routes.** Follow the matrix from fresh starts through combat and travel to earned quest rewards. Checkpoint and reload at each boundary. Reproduce blockers with smaller tests before changing mechanics.
5. **Keep [#69](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/69) deferred.** Only a human observation can complete the manual checklist. Limit automated audio checks to whether a game action produces a signal under the expected volume settings.

## Evidence and review gates

- Distinguish no-crash smoke tests, characterization tests, save round-trips, invariants, Java comparisons, and human play observations. A pass in one category is not proof of the others.
- For each suspected bug, record reproduction steps, expected behavior and its source, actual behavior, fixture and seed, and a test that fails for the defect. Do not silently decide ambiguous game design questions.
- Have a different agent review meaningful changes; the lead checks the final diff and reruns appropriate tests after integration. Respect the existing owner-approval and review rules for the CodeQL track; do not merge or close issues automatically on green CI alone.
- The open CodeQL umbrellas [#73](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/73) and [#81](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/81) have status tables that lag closed child issues. Reconcile separately from the gameplay track.
- Commit each verified change locally as work progresses. Separate fixes, tests and planning where they can stand alone. Keep generated reports and the local strategy guide PDF out of commits.
- Leave findings, incomplete checks, exact commands, revisions, and artifacts in the handoff so the next agent can continue without repeating completed work.

## December 31 mobile checkpoint

Maintain separate Android and Pages deliverables on the shared engine.
See [build and test instructions](project/net11/Mobile/README.md). Android and
browser workers implemented local diagnostic export, the lead integrated
the shared report and stale-tab guard, and a third worker reviewed both.
The previous browser build allowed turn 2 in a stale tab to replace turn 3.

At `9cc8667`, the shared six-class smoke run, staged browser route,
damaged startup export and stale-tab regression passed. The API 36 x64
test passed picker cancellation, spellcasting, restart and restore.
After updating the test APK, exporting to Downloads reported the restored
turn 2 Viking at (32, 11). Local evidence is under
`~/.local/state/nwr-validation/midgard36/reports-native` and packages are in
`~/Downloads/NorseWorld-Midgard-9cc8667`. The ARM64 build is untested on
hardware. The public Pages preview is still at `58aa461`.

### Recovery, inspection and manual export

The Android and browser workers added recovery and map taps. The gameplay
worker compared professions and caught a journal error during review.
The lead integrated terrain inspection and stricter mobile journal checks.
A manual save with one byte missing from the journal used to pass a full
load and render. The mobile clients now reject it. The desktop default
is unchanged. The first combined run at `f31bcb6` passed all 11 jobs
with extra seed 10052. The second at `314729c` passed all 11 jobs, including
396 engine tests and 203 linked guide methods. Reproduce the guide fixtures
and strict checkpoint handling using the commands below.

```sh
python3 dev_info/validate_gameplay.py --compact --all-heroes --extra-fuzz-seed 10053
python3 dev_info/guide_cases.py --report /tmp/nwr-validation-nx0orgpl/headless.log
```

The three gameplay workers contributed death rays, restraint comparisons
and a staged six-profession Balder rescue. #134 tracks the Red Ooze warning.
Private validation directories isolate game data. Concurrent fixture
compilation in one checkout briefly coupled the builds. Use independent
worktrees including the sibling libraries for subsequent waves.

Both clients at `866b4a8` exported the earlier manual ZIP with the current
game further ahead. Packages are in `~/Downloads/NorseWorld-Midgard-866b4a8`.
The browser reproduced the turn 522 Halcyon over a mountain offline in both
orientations. The x64 emulator used a guard and a controlled pair of saves.
Evidence is under `~/.local/state/nwr-validation/midgard36`. Keep the saved
games and screenshots private. See the mobile README for the repeatable
tests. External ZIP import, physical phone acceptance and public deployment
of this build are pending.

### Ray policy and additional guide comparisons

Separate worktrees covered Cancellation, Extinction and soul credit. The lead
compared learned Cartography with scrolls. On `b2e0123` the same full command
with extra seed 10054 passed 11/11 runs, 403 engine tests, 19 scenarios,
138 Java comparisons including existing differences and all 210 linked
guide methods in `/tmp/nwr-validation-9sg_7s0t/headless.log`. The remaining
eight comparisons include artifact access (G23) and class switching (#101).
A confused Extinction reading now handles an empty list. See #134 and #135
for the restraint warning and cancellation penalty. Before implementing
Death ray changes, reconcile the pending choices in #136 and update the
[gameplay policy](dev_info/gameplay-rules.md) with the final decisions.

### Wave 55 — Death and quest credit

The soul, equipment and melee workers handled #137, #135 and #134 in
independent worktrees. The lead integrated #136 and the guide evidence.
Review added rejection of unknown wear bytes. The first run exposed XP
healing and bystanders in a test lane. The corrected run on `edc8084`
passed all 11 jobs on .NET 11.0.101 and the pinned libraries, with 414
engine tests, 19 scenarios, 138 differential checks including known
differences, 220 linked methods and 1,000 + 100 sequences. All nine seeded
battle rows matched the prior run. The ten SDL routes passed. No mobile
deployment. Quota remaining was 82%.

```sh
python3 dev_info/validate_gameplay.py --compact --all-heroes --extra-fuzz-seed 10055
python3 dev_info/guide_cases.py --report /tmp/nwr-validation-7kprjhso/headless.log
```

Continue G23 and the other offensive rays. #136 retains the open
reflected-credit question. #138 is deferred. The guide register on
master remains unchanged until publication.

### Wave 56 — artifact survey, travel and offensive wands

Three workers checked generation, Slaeter’s Sea and the Wasteland. The
lead covered the ocarina, escort landings and offensive ray defenses.
See #139 for missing artifact placement and #136 for credit on rebounds.
Muspelheim is the ocarina destination called chaos in the English text.
The guide has 230 linked checks. FOOD-06, FOOD-09 and the two #101
comparisons remain open. The owner has not yet settled #139.

The initial escort failure led to LAND-19 and a 32-seed replay of the
return from a save. All 32 passed after the fix. The full run with
extra seed 10056 on a49795e passed 423 engine tests, 19 scenarios,
138 differential checks, both fuzz runs and 230/230 linked methods
in /tmp/nwr-validation-hd47zcii/headless.log. One of ten desktop jobs
captured the map before the spell menu. After the harness-only change
in 290ff35, all ten passed with --gui-only --all-heroes in
/tmp/nwr-validation-scc486pj. Same pinned libraries, .NET 11.0.101
and JDK 21.0.13.1. Quota remaining was 81%.

### Wave 57 — Scyld, soul attribution and ring escapes

At bc2e3d1 the full command with extra seed 10057 passed 11/11 jobs,
433 engine tests, 19 scenarios, 138 Java comparisons, 1,000 + 100
sequences and all 240 linked guide methods. See
/tmp/nwr-validation-wgz7or_y/headless.log. Same SDK and dependencies.
The three workers covered lethal elemental attribution, meal jumps,
rock escape and Scyld’s stone. The lead covered Scyld's eye beam,
Slinn and Elle giant. See #140 for the Locus Mastery discrepancy.
Only CLASS-02 and BUILD-04 remain in the current comparison queue.
They need the training mechanism in #101. Continue #133 while those
decisions are pending. Quota remaining was 80%.

### Wave 58 — occupied terrain on both clients (#133)

Map sprites keep their proportions and leave room for the mountain peak.
The original Halcyon left 3/37 snow pixels, the first trial 2/37 and
the lower placement 26/37. Restoring the lost outline left 18/37 and
separated the wing from the rock. Portrait artwork is unchanged.
All six shared mobile starts, the release browser checks and separate
Android smoke and terrain checks passed. Android lost its emulator
connection during the combined test. On a fresh test AVD, waiting for
the map between taps also removed an inspection race. See the
[mobile instructions](project/net11/Mobile/README.md) and local
screenshots in ~/.local/state/nwr-validation/wave58. The creature is
still small in landscape. Tap to read both names.

All ten SDL jobs and 433 engine tests passed, including all 240 linked
guide methods. The runner was terminated during fuzz. Repeating Tier C
on the same build passed 19 scenarios, 138 Java comparisons and 1,000
sequences, followed by 100 on seed 10058. See headless.log, resume.log
and fuzz-10058.log under /tmp/nwr-validation-63qzwt9x. Quota remaining
was 78%. Next compare Gioll access, ranged attacks and restocking.

### Wave 59 — Gioll, ranged pursuit and Ice

642dcae passed 11/11 with seed 10059, 441 engine tests, 248 linked
methods, 19 scenarios, 138 Java comparisons and 1,100 fuzz sequences.
The validation temporary directory used /dev/shm. Logs are retained in
~/.local/state/nwr-validation/wave59. The Ice regression reproduced
on a rat and Weird Fume before the thaw fix. The Sage’s second purchase
exposed a test assumption about stack identity. The game merged the
arrows correctly. See LAND-20 to LAND-22, FOE-17 to FOE-20 and SHOP-09.
77% quota remained. Both #139 decisions are approved. #136 and #140
remain open for discussion.

### Wave 60 — four recoverable lost artifacts (#139)

501f918 passed all 11 jobs with extra seed 10060, 445 engine tests,
252 linked methods, 19 scenarios, 138 Java comparisons and 1,100
sequences. Shared mobile Smoke passed all six starts. Logs retained in
~/.local/state/nwr-validation/wave60. LOST-04 and LOST-07 to LOST-10
cover new games and controlled recovery. Old saves retain their original
contents. 76% quota remained. Next apply the approved ring restrictions
in #140. The scope of reflected kills and soul replacement is under review.

### Wave 61 — Locus Mastery (#140)

All ten SDL starts passed. The initial headless run found a missing
wake-up step in the test and an assumption that a random summit had
a clear retreat tile. The generated case now recalls from the summit.
Slot 8 still checks the retreat. Rerun passed 445 tests, 252 linked
methods, 19 scenarios, 138 Java comparisons and 1,000 + 100 sequences
(seed 10061). Shared Smoke, offline Chrome and a disposable Android
AVD confirmed a landing with no extra cost or premature save.
See ~/.local/state/nwr-validation/wave61. Quota remaining 75%.

### Wave 62 — Reflected kill credit and soul capture (#136)

The reflector earns lethal impact XP once. The worn ring takes eligible
deaths on the same map. Thokk survives until the next voluntary action.
Both beam orders led to Balder's release after reload. Shared mobile
Smoke verified the warning across reload and one-action removal.
Older builds reject saves while the new protection bit is active.

All ten SDL starts passed. The first headless run flagged only the
English and Russian ring descriptions in the Java comparisons. Verified
the changes were limited to item 360 and pinned both file pairs.
Rerun passed 451 tests, 258 linked methods, 19 scenarios, 138 Java
comparisons including known differences and 1,000 + 100 sequences
(seeds 15 and 10062). See ~/.local/state/nwr-validation/wave62.
Quota remaining 74%. Master verification remains open.

### Wave 63 — Quest routes and shopping (#111)

GOD-41–43 and FOE-21 passed. See the matrix for the seeded horn victory,
staged village and cave approaches, sold soul ring and paired Fume costs.
All ten SDL jobs, 451 engine methods, 262 linked methods, 19 scenarios
and 1,000 + 100 sequences (15 and 10063) passed. Count method names only.
The five extra OK lines are nested DemonBane milestones. The same issue
inflated earlier raw counts (Wave 62 had 447 methods and four milestones).
Logs in ~/.local/state/nwr-validation/wave63. Quota remaining 73%.

### Wave 64 — Eitri, Gymir, forest pursuit and ring buyback (#111)

See GOD-42, GOD-44, FOE-22/23 and SHOP-10. The separate (42,2) escape
exposed #141. Track a returning hostile before and after reward and reload.
No policy changes. All ten SDL jobs, 455 engine methods, 266 guide methods,
19 scenarios and 1,000 + 100 sequences (15 and 10064) passed. Logs in
~/.local/state/nwr-validation/wave64. Quota remaining 72%.

### Wave 65 — From village to caves and back (#111, #141)

GOD-44 now walks the cave legs. GOD-45 retains the ring with a Blacksmith.
GOD-42 reaches Niflheim. FOE-24 confirms the live reward condition.
All ten SDL runs, 457 engine methods, 268 guide methods, 19 scenarios
and 1,000 + 100 sequences (15 and 10065) passed. See the matrix for
assists and ~/.local/state/nwr-validation/wave65 for logs. Quota 71%.

### Wave 66 — Continuous Armory route, Freyr and the Orb

GOD-44, GOD-46, GOD-42 and FOE-25 passed. All ten SDL jobs, 459 engine
methods, 270 guide methods, 19 scenarios and 1,000 + 100 sequences
(15 and 10066) passed. Logs in ~/.local/state/nwr-validation/wave66.
Quota remaining 70%. Owner approved #141 drive out or defeat. Make wave
67 a focused bug-fix pass, then integrate clear fixes as regressions appear.

### Wave 67 — Fixes and validation throughput

Fixed #141, #124 and #112, and reproduced and fixed a stale mobile reply
that accepted Eitri's trade. The shared mobile host and a local Chrome
Pages preview passed. See the matrix for limits. No deployment yet.

Initial serial headless passed but a bear killed the Conjurer on turn 96.
Freeze NPCs only during the 100 mana waits. The isolated runner exposed
a stale shooter lane, an unintended gate, a Hel dragon kill and variable
escort returns. Guard separation was not reproduced independently. Pin
the ocarina returns. Clearing stale actors removed the Ice sidestep. A
roaming ranger killed the Viking on turn 132. The castle route now uses
one seed (65) from the village through delivery on 417 with 74 HP.

The optional --parallel-headless run preserved the method set in a paired
benchmark. Full rerun took 122 s with all ten SDL jobs, 461 engine methods,
272 guide methods, 19 scenarios and 1,000 + 100 sequences (15 and 10067).
Keep serial order as a release check. Logs in ~/.local/state/nwr-validation/wave67.
Quota remaining 67%. Next approved fix is reversible maximum HP drain (#125).

### Wave 68 — Ring of Draining (#125)

Each worn ring costs one maximum HP on turns 1, 6, 11 and so on.
Combined floor is half rounded up. Removal restores capacity without
healing. Legacy builds cannot load an active new timer. Both languages,
the shared mobile smoke and the deliberate Java difference were checked.

The first desktop run spent four MP by turn three. Preserve that evidence
in nwr-w68.QZY1JR.zip and investigate rapid input in #142. The paced test
now observes each turn before reopening Skills. All 11 jobs passed in
121 s, including 465 engine methods, 276 linked guide tests, 19 scenarios,
138 Java comparisons and 1,000 + 100 sequences (15 and 10068). Evidence in
~/.local/state/nwr-validation/wave68. Quota remaining 66%.

### Wave 69 — Queued inputs, last-turn death and quest deliveries

Two waits in one SDL poll now cost two turns (#142). An orb needs a
legal landing even for an NPC (#143). Ending Insanity no longer revives
a dead hero, duplicates dropped gear or refunds spent lives (#144).
GOD-44 delivered the earned arm to Tyr on turn 1729. FOE-27 supplies
Thokk in a ring and tests Hela on both sides of a trip to Vanaheim.

11/11 jobs passed in 123 s, 471 engine methods, 282 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10069). Evidence in
~/.local/state/nwr-validation/wave69. Quota remaining 65%. Investigate
the orb's automatic return and backfire without changing policy.

### Wave 70 — Vanaheim, terminal saves and the Blacksmith

An early forced death now generates a single ghost and saves without
leaving a live occupant (#146). Real Thokk resisted the orb and her soul
was captured after reload. Leave backfire and release rules open (#145).
The Blacksmith made it home with the anvil and starting ring on turn 981.
Local Chrome offline and disposable Android 36 OrbTest both canceled the
orb, banished a guard, confirmed self-entry and resumed at turn 2 at
bdd3d84. Combined mobile smoke passed after #146, including all six starts.

11/11 jobs passed in 131 s. 474 engine methods, 285 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10070). Evidence in
~/.local/state/nwr-validation/wave70. Quota remaining 65%. Next check
the death screen and recovery on touch clients. No deployment yet.

### Wave 71 — Game over and recovery

Shared death checkpoint checks passed with and without a manual save.
Offline Chrome at 69e7aa3 and disposable Android 36 DeathTest with the
same shared code exercised cancellation, loading and creating a new
Conjurer. Android also resumed the recovered turn after a process stop.
SHOP-11 checks fresh cave loot and a real sale. Quick start still uses
the old zero-count loot (#147).

11/11 jobs passed in 124 s, 475 engine methods, 286 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10071). Evidence in
~/.local/state/nwr-validation/wave71. Quota remaining 64%. Next isolate
the Quick start fix and investigate forced turns on touch clients.

### Wave 72 — Quick start and forced turns

Repair missing floor quantities on new Viking Quick starts only (#147).
Reject manual movement during forced turns and preserve both orders of
Insanity overlap (#149). The shared touch scheduler now exposes
ForcedTurnPending and AdvanceForcedTurn without a blocking desktop delay.
Shared Smoke passed for all starts, real paralysis, three-tick sleep,
a pending landing, Insanity and the repaired loot. Wire both clients
next under #148. Leave orb policy #145 open.

11/11 jobs passed in 124 s, 479 engine methods, 290 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10072). Evidence in
~/.local/state/nwr-validation/wave72. Quota remaining 63%.

### Wave 73 — Forced turns on Android and web

#148 advances forced turns asynchronously. Local offline Chrome at
3b73b13 and Android 36 SleepTest on the matching Android changes
recovered from sleep on turn 4 and stopped for a turn 5 landing before
reloading on turn 8. The shared smoke also interrupted and resumed
sleep. #150 blocks involuntary movement during Swoon and Hurtle.
Keep #151 open for premature messages and #145 pending a decision.

11/11 jobs passed in 119 s, 482 engine methods, 293 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10073). Evidence in
~/.local/state/nwr-validation/wave73. Quota remaining 62%.

### Wave 74 — Restore control and transformation options

#151 movement notices wait until control returns. #153 retains the paid
wand target during paralysis and permits landing decisions, tested via
desktop handlers without live SDL. #152 shared touch tests restored
the Ice Dragon via one held wand charge or a Transformation potion
on its tile. Platform-specific tests remain useful.

11/11 jobs passed in 125 s, 488 engine methods, 299 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10074). Evidence in
~/.local/state/nwr-validation/wave74. Quota remaining 62%. Owner approved
both #145 orb decisions including Recall. Prioritize them before #154.

### Wave 75 — Orb of imprisoning (#145)

Confirm risky banishment, spend only the triggering orb and keep
voluntary entry separate. Preserve morality, safe return and Recall.
The first integrated check caught missing consumption. Restored it
and asserted both routes across reloads. Shared touch passed all heroes.
11/11 jobs passed in 137 s, 496 engine methods, 303 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10075). Evidence in
~/.local/state/nwr-validation/wave75. Quota remaining 60%.

### Wave 76 — Upstream catch-up through 186de5a

All six commits are ancestors. The sfx tree matches upstream byte for
byte. The forest load stalled with the managed decoder and passed with
SDL2_mixer. All 323 supplied clips decoded in a local mixer probe.
The driver now waits for the actual end of world restoration.
Fullscreen input passed at 1280×720 and 1280×1024 under Openbox.
Browser offline and recovery checks passed. Both Android debug APKs
built at df3c71d before the desktop-only decoder and driver fixes.

11/11 jobs passed in 132 s, 496 engine methods, 303 linked checks with
the updated index, 19 scenarios and 1,000 + 100 sequences (15 and 10076).
Evidence in ~/.local/state/nwr-validation/wave76. Quota remaining 59%.

### Wave 77 — Venom (#154)

An unresisted dose now counts down on the drinking turn, through
reload and during Insanity. Another dose cannot postpone the deadline.
The owner approved a flat 1–200 turns, independent of item state.
11/11 jobs passed in 135 s, 503 engine methods, 310 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10077). Evidence in
~/.local/state/nwr-validation/wave77. Quota remaining 59%.

### Wave 78 — Black gem impact coverage (#122)

A miss stops at the first body. Second Life absorbs a lethal blow.
Neither event drains HP, awards XP, captures a soul or hits the rat
behind the target. Reloading after pickup retains one projectile.
The permanent reward for a successful kill remains a separate decision.
11/11 jobs passed in 163 s, 505 engine methods, 312 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10078). Evidence in
~/.local/state/nwr-validation/wave78. Quota remaining 59%.

### Wave 79 — Earned quest supplies and mobile orb checks

GOD-42 uses fortress stock in place of staged kit and Strength.
GOD-46 buys two Phasing potions from the proceeds of a cave wand.
Chrome and a fresh OrbTest emulator passed backfire cancellation,
acceptance and restart. See the matrix for fixture limitations.
11/11 jobs passed in 127 s, 505 engine methods, 312 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10079). Evidence in
~/.local/state/nwr-validation/wave79. Quota remaining 58%.

### Wave 80 — From the village to Freyr and back from Eitri

The Viking earns DemonBane and uses confused Traveling to reach
Valhalla. The Blacksmith brings the Dwarven Arm home. GOD-42 and
GOD-46 retain their selected seeds and map knowledge. For #92 two
simultaneous isolated equipment and Recall checks passed 29/29 each.
The Mono trigger remains unknown. Keep the recurrence procedure.
11/11 jobs passed in 140 s, 505 engine methods, 312 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10080). Evidence in
~/.local/state/nwr-validation/wave80. Quota remaining 58%.

### Wave 81 — Weird Fume and save limits (#100)

The 255th part survives reload. A direct invalid 256th part cannot
overwrite the good slot. Eye status and anatomical recovery remain
separate questions. BODY-05 and BODY-06 document the staged cases.
11/11 jobs passed in 138 s, 507 engine methods, 314 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10081). Evidence in
~/.local/state/nwr-validation/wave81. Quota remaining 57%.

### Wave 82 — The Blacksmith delivers the Arm to Tyr

GOD-46 uses a foraged herb and shop proceeds to cross Bifrost.
Reload confirms one delivery. See dev_info/net11.md for the exact
pre-merge parity check and the separate master soul-ring difference.
11/11 jobs passed in 126 s, 507 engine methods, 314 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10082). Evidence in
~/.local/state/nwr-validation/wave82. Quota remaining 57%.

### Wave 83 — Thrown black gems (#122)

Award one maximum and current HP per qualifying kill. A worn ring
diverts eligible souls, including repeated species. An ineligible
victim still grants HP. Existing Thokk protection and breakage remain.
The recovered gem gave a second reward on a second kill.
11/11 jobs passed in 133 s, 508 engine methods, 315 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10083). Evidence in
~/.local/state/nwr-validation/wave83. Quota remaining 56%.

### Wave 84 — Mobile stairs (#131)

Actions now exposes Go down or Go up on supported stairs. Chrome and
a disposable Android emulator confirmed a round trip and restart.
All six shared hero starts passed. See wave84/platform for evidence.
11/11 jobs passed in 134 s, 508 engine methods, 315 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10084). Evidence in
~/.local/state/nwr-validation/wave84. Quota remaining 56%.

### Wave 85 — Touch scroll reading (#131)

Four scrolls use the existing engine commands. Android and Chrome
confirmed Recall cancellation, consumption and restoration. The
shared 120-tick time jump check now isolates its RNG after an unrelated
wall walk diverged at turn 14. The game still rolls the full duration.
11/11 jobs passed in 128 s, 508 engine methods, 315 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10085). Evidence in
~/.local/state/nwr-validation/wave85. Quota remaining 55%.

### Wave 86 — Directed black gems (#155)

Free cancellation and one click to fire passed through the desktop
controls. Healing respects actual HP lost, the effective maximum and
worn soul eligibility. 11/11 jobs passed in 130 s, 511 engine methods,
317 linked checks, 19 scenarios and 1,000 + 100 sequences (15 and
10086). Evidence in ~/.local/state/nwr-validation/wave86. Quota remaining 55%.

### Wave 87 — Spellbook eligibility (#91)

All 28 shared checks passed. A stale choice no longer qualifies when
skill or mana drops below the threshold in each of four spell checks.
11/11 jobs passed in 136 s, 511 engine methods, 317 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10087). Evidence in
~/.local/state/nwr-validation/wave87. Quota remaining 55%.

### Wave 88 — Movement and learned spells (#131, #91)

29 shared checks passed, including eight movement routes. A Conjurer
learned Spellcasting from two seeded lessons and cast after reload.
11/11 jobs passed in 144 s, 512 engine methods, 318 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10088). Evidence in
~/.local/state/nwr-validation/wave88. Quota remaining 54%.

### Wave 89 — Pit escape (#156)

Waiting and restoring preserve escape progress. Four equipment setups
passed climb, movement and reentry checks.
11/11 jobs passed in 139 s, 515 engine methods, 321 linked checks,
19 scenarios and 1,000 + 100 sequences (15 and 10089). Evidence in
~/.local/state/nwr-validation/wave89. Quota remaining 54%.
