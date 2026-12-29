# Tests from the Ragnarok Strategy Guide

Source reviewed on 2026-12-28 – Tom Boyd and Rob Vawter, *Ragnarok Strategy Guide*, supplied locally as `gameplay-mechanics.pdf`. Page numbers below are printed pages. Add two for the PDF viewer. The file has SHA-256 `e6452d1b58243f5149e9316df625cf77e783c50d94a0c282933baf8278557690`. The tests run without the PDF.

Use the guide to choose actions, counterexamples and outcomes that matter to players. Follow the [test oracle policy](test-oracle-policy.txt) when the remake differs. For example, the guide suggests approaching a god. The C# implementation checks distance up to three tiles. Use a nearby god for the delivery test and keep the exact distance as a separate question.

## Automated encounters

Run `python3 dev_info/validate_gameplay.py --headless-only` after fetching the Java distribution. Search the printed headless log for `QuestAcquisitionTests`, `RemedyTests` and `RecallTests`. These nine tests exercise C# rules. Java coverage is listed separately in the [matrix](gameplay-test-matrix.md).

| Guide pages | Action and counterexample | Required result and implementation |
| --- | --- | --- |
| 30 | Cast Set Recall with one MP, move and try to overwrite the marker with zero MP. Reload and read a scroll of recall. | The first cast spends one MP. The failed cast leaves the marker intact. The scroll disappears and returns the player to the original tile. See `NWCreature.UseSpell`, `e_SetRecall` and `e_Recall`. |
| 41, 57 | Equip the starting ring, defeat the fixture's Thokk with melee attacks, remove the ring and kill a rat. Reload, approach Hela and reload again. | The rat cannot replace Thokk after removal. Hela takes that ring, Balder appears in Asgard and the quest remains complete. See `NWGameSpace.PostDeath` and `NWCreature.TakeItemDef`. |
| 43, 57, 59 | Drop an Eye into each of the five existing pits. Pick up the hammer, visit Thor with it inside a red bag, then repeat with it unpacked. | No early hammer. The fifth pit yields Mjollnir on the player's tile. Only the unpacked hammer transfers. Completion survives reload. See `NWGameSpace.DropItem` and `NWCreature.TakeItemDef`. |
| 62–63 | Compare normal and blessed curing with multiple active conditions. | Normal removes fever and withering. Blessed also cures contamination, pre-transformation lycanthropy and vertigo. Stoning survives a blessed cure. See `EffectsFactory.e_Cure`. |
| 62 | Run the final fever turn untreated and after ordinary curing. Repeat the final contamination turn with normal and blessed cures. | Check living or dead state after the tick. Normal curing saves the fever patient. Only the blessed cure saves the contaminated patient in this pair. See `e_Fever` and `e_Contamination`. |
| 63 | Try a green lump, then clay while petrifying. | Only clay removes stoning and restores turn eligibility. Fever remains. See `EffectsFactory.e_FoodEat`. |
| 64 | Attempt to escape a phase trap through rock before and after drinking a phasing potion. | Trap and rock block the initial attempt. After the potion the player can enter the rock tile. See `NWCreature.GetEntrapRes` and `MoveTo`. |

[Quest setup](../project/NWR.Tests/Quests/QuestAcquisitionTests.cs) positions actors, supplies Eyes and the bag, resolves direct player attacks without enemy turns, and temporarily protects the player near Hela. Thor can walk away, so both offers start with him nearby. The game produces both quest rewards. [Remedy setup](../project/NWR.Tests/Effects/RemedyTests.cs) supplies conditions and items, with one controlled rock tile. The tests do not establish that the UI accepts the commands, including eating while stoning, or that all prerequisites are reachable from a new game.

[Recall setup](../project/NWR.Tests/Effects/RecallTests.cs) grants the fixture hero spellcasting skill 1 and one current MP. A separate local check started from a copy of the new Conjurer's turn-zero SDL save. The engine cast Set Recall at (44,12), spent one of five MP, moved east to (45,12), saved and reloaded, then returned to (44,12) using a supplied scroll. Four MP remained. This check bypassed the spell menu.

As a sensitivity check, isolated mutations removed soul capture, created the hammer one pit early, disabled fever and lycanthropy cures, swapped the clay check and disabled phasing. Each caused the corresponding test to fail. The two last-turn tests use paired survival and death outcomes.

## Route backlog and differences to investigate

| Pages | Next experiment | What to verify first |
| --- | --- | --- |
| 46 | Compare an Alchemist start against Sage on the same sequence of actions. Check which skills and equipment persist through advancement. | The guide describes switching classes. Establish whether the remake supports that before requiring it. |
| 57 | Save with four pits sealed, reload and seal the last. Test an incorrect offering. | The remake generates one Grynr Halls field. The guide's suggested dungeon depths do not describe this map. |
| 57 | Resolve the captives in different orders. Track Vidur and Gungnir before and after each decision. | `NWCreature.FreeVictim` can spawn Vidur on the first release. `SacrificeVictim` checks all three deaths. Check both branches for duplicate rewards. |
| 58 | Defeat Aspenth with suitable equipment, recover Gjall and deliver to Heimdall. Separately recover Mimming from Gymir for Freyr. | Verify ownership, corpse drops, pickup, travel and delivery as distinct steps. Use the existing hand-ins as the final checks. |
| 58 | Enchant an ordinary anvil, trade with Eitri and deliver the arm to Tyr. | `EffectsFactory` produces PlatinumAnvil. `EitriBrain` uses that item. The existing trade test starts with it and calls transfers directly. |
| 58–59 | Reach Vigrid, record deliveries, then observe the final battle. | `NWGameSpace.CheckRagnarok` checks which combatants died. Six completed quests alone cannot prove a victory. Treat the guide's time estimate as a measurement to investigate. |
| 62–63 | Compare illness warnings, cure timing, lost attributes and restoration. | The remake rolls initial fever and contamination durations. `e_Rejuvenation` restores HP, and the magic cookie branch in `e_FoodEat` is a stub. Avoid imposing the guide's fixed deadlines, strength recovery or size restoration without confirming intent. |
