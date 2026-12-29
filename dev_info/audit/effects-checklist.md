# Effects system checklist

The [#8 audit](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/8) and notes [10](10-effects-lifecycle.md), [11](11-effects-rays.md) and [12](12-effects-prowling-quit.md) describe the original behavior.
[PR #42](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/pull/42) closed [#37](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/37) and the three findings below. Both prowling regression tests are in [ProwlingEffectsTests.cs](../../project/NWR.Tests/Effects/ProwlingEffectsTests.cs).

| Area | Status | Summary |
|------|--------|---------|
| Lifecycle create → tick → expire | OK | Prowling now restores the creature after the effects loop. |
| Stacking `ef_Cumulative` | OK | `Effect.Assign` adds duration and magnitude when both sources are null. |
| Persist `Source == null` | OK | `effect-persist` compares effect counts across save/load. |
| Skip `Source != null` | OK | `Effect.SerializeKind` excludes source-backed effects. `EquippedItemsRestoreOnceAndCanBeRemoved` checks that reloading restores the ring source and removing the ring leaves timed effects intact. |
| Ray TileProc null guards | OK | most rays |
| EffectRay null Field | FIXED | [#40](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/40) [`EffectRay.Exec`](../../project/Effects/Rays/EffectRay.cs) logs and returns when `CurrentField` is null. Verified in source only. |
| ProwlingEnd mid-Execute | FIXED | [#38](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/38) `NWCreature.DoTurn` handles the pending restore after `EffectsList.Execute`. Covered by `ProwlingLastTick_DoesNotThrowDuringEffectsExecute`. |
| ProwlingEnd null ProwlImage | FIXED | [#39](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/39) `ProwlingEnd` clears the prowling flag and returns if the image is missing. Covered by `ProwlingEnd_NullImage_DoesNotThrow`. |
| FyleischCloud | OK | fog generation |
| Unbounded `ep_Increase` | DEFER | `EffectsList.Execute` increments positive durations without a cap. |
| Factory `ExStub` effects | DEFER | Some handlers and messages remain incomplete. |
| Flaying ray damage type | DEFER | [`FlayingRay`](../../project/Effects/Rays/FlayingRay.cs) uses `DamageKind.Radiation`. The intended type remains an open design question in [audit 11](11-effects-rays.md). |
