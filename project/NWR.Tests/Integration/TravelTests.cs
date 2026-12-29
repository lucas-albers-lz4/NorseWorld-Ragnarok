using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class TravelTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        [Test]
        public void WalkFromVillageToForest_ReloadOnBothSides_AndReturn()
        {
            // Keep villagers' movement repeatable along the slot8 route.
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (NWGameSpace game = Load()) {
                    AssertPosition(game, 2, 33, 11, 0);
                    Assert.IsFalse(game.GetField(GlobalVars.Layer_Midgard, 2, 3).Visited);

                    // Walk around the shops and out through the south gate.
                    Walk(game, Directions.DtSouthEast, 1);
                    Walk(game, Directions.DtEast, 7);
                    Walk(game, Directions.DtSouthEast, 1);
                    Walk(game, Directions.DtEast, 4);
                    Walk(game, Directions.DtSouthEast, 1);
                    Walk(game, Directions.DtSouth, 3);
                    AssertPosition(game, 2, 47, StaticData.FieldHeight - 1, 17);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                using (NWGameSpace game = Load()) {
                    AssertPosition(game, 2, 47, StaticData.FieldHeight - 1, 17);
                    Walk(game, Directions.DtSouth, 1);
                    AssertPosition(game, 3, 47, 0, 18);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                using (NWGameSpace game = Load()) {
                    AssertPosition(game, 3, 47, 0, 18);
                    Walk(game, Directions.DtNorth, 1);
                    AssertPosition(game, 2, 47, StaticData.FieldHeight - 1, 19);
                    Assert.IsTrue(game.GetField(GlobalVars.Layer_Midgard, 2, 3).Visited);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static NWGameSpace Load()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        private static void Walk(NWGameSpace game, int direction, int steps)
        {
            Player player = game.Player;
            for (int i = 0; i < steps; i++) {
                NWField previous = player.CurrentField;
                int x = player.PosX, y = player.PosY, turn = player.Turn;
                game.DoPlayerAction(CreatureAction.caMove, direction);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, player.Turn);
                Assert.AreNotSame(player, previous.FindCreature(x, y), "Did not vacate tile on turn " + player.Turn);
                if (previous != player.CurrentField) {
                    Assert.AreEqual(-1, previous.Creatures.IndexOf(player), "Player remained in previous field");
                }
            }
        }

        private static void AssertPosition(NWGameSpace game, int fieldY, int x, int y, int turn)
        {
            Player player = game.Player;
            NWField field = game.GetField(GlobalVars.Layer_Midgard, 2, fieldY);
            Assert.AreSame(field, player.CurrentField);
            Assert.AreEqual(fieldY == 2 ? GlobalVars.Land_Village : GlobalVars.Land_Forest, field.LandID);
            Assert.IsTrue(field.Visited);
            Assert.AreEqual(x, player.PosX);
            Assert.AreEqual(y, player.PosY);
            Assert.AreSame(player, field.FindCreature(x, y));
            Assert.IsTrue(field.Creatures.IndexOf(player) >= 0);
            Assert.AreEqual(turn, player.Turn);
            Assert.AreEqual(CreatureState.Alive, player.State);
            Assert.Greater(player.HPCur, 0);
        }
    }
}
