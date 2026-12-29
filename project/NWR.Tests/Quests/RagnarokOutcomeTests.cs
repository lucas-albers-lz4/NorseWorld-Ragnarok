using System;
using System.IO;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Quests
{
    // Exercise the C# end-of-turn outcome check. Start the battle directly
    // and force casualties instead of relying on AI combat or quest rewards.
    [TestFixture]
    public class RagnarokOutcomeTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace StartBattle()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            Assert.IsFalse(game.IsRagnarok);
            game.DoRagnarok();
            Assert.IsTrue(game.IsRagnarok);
            return game;
        }

        private static void WaitAndCheck(NWGameSpace game, params EventID[] expected)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.IsEmpty(host.RagnarokOutcomes);
            int turn = game.Player.Turn;
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(turn + 1, game.Player.Turn);
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            StringAssert.DoesNotContain("NWGameSpace.checkRagnarok():", File.ReadAllText(HarnessBootstrap.LogPath));
            CollectionAssert.AreEqual(expected, host.RagnarokOutcomes);
        }

        private static void CheckOutcome(NWGameSpace game, EventID expected, params int[] casualties)
        {
            int last = casualties[casualties.Length - 1];
            foreach (int id in casualties) {
                if (id == last) {
                    // One survivor must keep the battle undecided for a full turn.
                    WaitAndCheck(game);
                }
                var actor = game.FindCreature(id);
                Assert.IsNotNull(actor, game.GetDataEntry(id).Sign);
                Assert.AreEqual(CreatureState.Alive, actor.State, actor.Entry.Sign);
                actor.Death("Staged Ragnarok casualty", null);
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(id), actor.Entry.Sign);
            }

            // Save after the last casualty but before the engine checks the outcome.
            Assert.IsEmpty(((TestHost)GlobalVars.nwrHost).RagnarokOutcomes);
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            Assert.IsTrue(game.IsRagnarok);
            foreach (int id in casualties) {
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(id), game.GetDataEntry(id).Sign);
            }
            WaitAndCheck(game, expected);
            // A score and its sound should be recorded once, even across saves.
            ((TestHost)GlobalVars.nwrHost).RagnarokOutcomes.Clear();
            WaitAndCheck(game);
            game.SaveGame(Slot);
            game.Dispose();
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            Assert.IsTrue(game.IsRagnarok);
            WaitAndCheck(game);
        }

        [Test]
        public void LastAttackerFalls_NextTurnAfterReloadReportsVictory()
        {
            using (new SeededEngine(59)) {
                NWGameSpace game = StartBattle();
                CheckOutcome(game, EventID.event_Victory, GlobalVars.cid_Jormungand,
                    GlobalVars.cid_Garm, GlobalVars.cid_Loki, GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir);
            }
        }

        [Test]
        public void LastDefenderFalls_NextTurnAfterReloadReportsDefeat()
        {
            using (new SeededEngine(59)) {
                NWGameSpace game = StartBattle();
                CheckOutcome(game, EventID.event_Defeat, GlobalVars.cid_Heimdall,
                    GlobalVars.cid_Thor, GlobalVars.cid_Tyr, GlobalVars.cid_Freyr, GlobalVars.cid_Odin);
            }
        }
    }
}
