# Creature AI checklist

Issue [#9](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/9).  
The original audit ran on 2026-07-30. Notes [13](13-ai-brain-dispatch.md), [14](14-ai-goals-priority.md) and [15](15-ai-manual-behaviors.md) describe the pre-fix behavior. This checklist reflects the fixes for [#45](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/45) merged in [PR #50](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/pull/50).

| Area | Status | Summary |
|------|--------|---------|
| Brain dispatch mapping | OK | Documented in 13 |
| Brain Think without process abort | OK | `BrainEntity.Think` catches and logs errors. Check the log for failed turns even when the process exits successfully. |
| VictimBrain flee description | DEFER | [Note 13](13-ai-brain-dispatch.md) flags the flee description. `VictimBrain` inherits sentient behavior and adds sacrifice dialogs. |
| Goal priority / conflict | OK | Highest value wins each tick, with ties going to the first goal. |
| Friend goal | DEFER | `BeastBrain` evaluates `gk_Friend` but no code creates it. |
| Warrior travel priority | DEFER | For non-mercenaries, `WarriorBrain.EvaluateGoal` leaves travel priority unchanged when `EmitterID == 0`. |
| Goal serialization | OK | Only PointGuard and AreaGuard persist. See [note 04](04-brain-goals.md). |
| Blur speed | OK | `RDatabase.xml` sets speed to 60. |
| Blur attack count | DEFER | `RDatabase.xml` sets `Attacks=1`. The English creature description says multiple attacks. |
| Cockatrice petrify gaze | FIXED | [#46](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/46) wired stoning before the hit roll and on defensive contact, subject to resistance. |
| Werewolf bite lycanthropy | FIXED | [#47](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/47) added lycanthropy for susceptible targets in `ApplyMeleeHitSpecials` after a hit. |
| Fyleisch cloud skill | OK | `EnterFog` damages creatures without acid resistance when they enter active fog. |
| Fyleisch continuous half-HP | DEFER | The English creature description says up to half of HP per turn. `EnterFog` rolls 1–40 on entry. |
| Trader services | OK | TraderBrain + Trade |
| Missing house, enemy, leader or debtor | FIXED | [#48](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/48) guarded trader movement, shop lookup, chase, evade, escort, debt and ware return. |

## Regression evidence

[CreatureSpecialsTests](../../project/NWR.Tests/Creatures/CreatureSpecialsTests.cs) calls the gaze and bite helpers directly, checks petrification resistance and verifies goal completion with a missing enemy, house or debtor. The full attack sequence and defensive touch are visible in [NWCreature.AttackTo](../../project/Creatures/NWCreature.cs). The fixture does not exercise those paths end to end.
