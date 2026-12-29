# Combat resolution checklist

Issue [#7](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/7). Baseline: `./dev_info/run-tests.sh` all passed on `audit/combat-resolution` (2026-07-30).

Reconciled against `b0d64c2` for [#65](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/65). The original findings in notes 07–09 describe the audit baseline. **FIXED** means a merged change is present in the code. **OK** and **DEFER** retain the audit assessment.

| Area | Location | Status | Summary |
|------|----------|--------|---------|
| Call graph / entry points | NWMainWindow → NWGameSpace → AttackTo | OK | Documented in 07 |
| Melee hit vs AC | CalcAttackInfo, no projectile | FIXED | [#31][31] · [PR #36][36] subtracts twice the defender's ArmorClass from ToHit. |
| Projectile hit vs AC | CalcAttackInfo, projectile | OK | Higher AC reduces hit chance. The armor term uses floating-point multiplication. |
| Hit chance bounds | CalcAttackInfo → ClampHitChance | FIXED | [#32][32] · [PR #36][36] clamps chance to 0–100. Negative chances become zero. |
| Parry on miss | AttackTo | FIXED | [#33][33] · [PR #36][36] checks the defender's Parry ability before training it on a miss. |
| Damage floor / Fragile / Invuln | CalcAttackInfo | OK | Clamps and flags applied |
| Weapon damage order | RDatabase Runesword vs WarHammer | OK | Runesword 18–45 &gt; WarHammer 11–20; no Katana entry |
| Armor equip Defense | Item.InUse | OK | Adds to ArmorClass, including the +1 from GetAttribute. |
| ApplyDamage / Immortal | ApplyDamage | OK | Death vs second life |
| Death / DropAll | Death, DropAll | OK | Drops and state |
| Nidhogg PostDeath | NWCreature.PostDeath | FIXED | [#34][34] · [PR #36][36] checks for a non-null LastAttacker before comparing it to the player. |
| GS PostDeath | NWGameSpace.PostDeath | OK | Null creature guarded |
| GetAttackExp | NWCreature.GetAttackExp | OK | Min 1 XP |
| Speed Raud-10 | Viking/Woodsman Speed=10 | OK | Matches manual |
| Speed above 100 | NWCreature.Speed | DEFER | The getter logs a warning and returns the uncapped value. |
| HP after death | ApplyDamage → Death | DEFER | Lethal damage can set Dead while leaving positive HP. Check the creature state when recording a kill. |
| Integer overflow | damage/HP path | DEFER | Damage and HP arithmetic remain unchecked. The audit found no overflow at ordinary database values. |
| DOS AC-10 naming | manual vs DB AC=0 | DEFER | Remake higher-is-better defense rating |
| Armor skill on damage | CalcAttackInfo | FIXED | [#60][60] · [PR #63][63] subtracts `Round(armor skill / 10)` from melee and projectile damage, floors at zero, then applies Fragile and Invulnerable. This is a remake rule absent in Java v0.11. |
| AttackSpecialEffect stubs | AttackSpecialEffect | DEFER | Many special attacks still use ExStub. Cockatrice gaze and the separate werewolf hit effect have dedicated tests. |

## Evidence for the closed fixes

[PR #36][36] closed [#20](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/20) and [#31][31]–[#34][34]. [PR #63][63] closed [#60][60] separately.

- [CombatAttackInfoTests](../../project/NWR.Tests/Combat/CombatAttackInfoTests.cs) covers melee AC, equipping plate, hit chance bounds and melee armor skill. With fixed base damage of 20, HeavyArmor 50 reduces damage to 15.
- [NumericRoundtripTests](../../project/NWR.Tests/NumericRoundtripTests.cs) checks projectile hit chance at ordinary and extreme AC.
- The Parry training check, Nidhogg guard and projectile armor skill reduction were verified in [NWCreature.cs](../../project/Creatures/NWCreature.cs). No dedicated regression tests were found for those three paths.

[31]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/31
[32]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/32
[33]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/33
[34]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/34
[36]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/pull/36
[60]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/60
[63]: https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/pull/63
