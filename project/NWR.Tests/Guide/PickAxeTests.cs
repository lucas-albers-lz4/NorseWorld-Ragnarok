using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class PickAxeTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        // Stage the approach and supply a pick. All trees and clearings
        // are natural features of the unmodified slot 8 map.
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            return TravelTests.Load();
        }

        private static void Swing(NWGameSpace game, int direction)
        {
            var hero = game.Player;
            var pick = TestWorld.SpawnItem(hero, "PickAxe", 1, true);
            pick.State = ItemState.is_Normal;
            var host = (TestHost)GlobalVars.nwrHost;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, pick.UID);
            Assert.AreSame(pick, host.PendingTarget.Source);
            Assert.AreEqual(EffectID.eid_PickAxeUse, host.PendingTarget.EffID);
            Assert.AreEqual(turn, hero.Turn);
            host.AnswerDirection(direction);
            game.ProcessGameStep();
            Assert.IsNull(host.PendingTarget);
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreSame(pick, hero.FindItem("PickAxe"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CheckTrees(Player hero, bool felled)
        {
            var field = hero.CurrentField;
            Assert.AreSame(hero, field.FindCreature(49, 2));
            Assert.AreEqual(PlaceID.pid_Grass, field.GetTile(50, 2).BackBase);
            Assert.AreEqual(felled ? PlaceID.pid_Undefined : PlaceID.pid_Tree, field.GetTile(50, 2).ForeBase);
            Assert.AreEqual(felled, hero.CanMove(field, 50, 2));
            Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(51, 2).ForeBase);
            Assert.IsFalse(hero.CanMove(field, 51, 2));
        }

        [Test]
        public void Forest_PickFellsOnlyTheTargetTreeAndPersistsThroughReload()
        {
            using var seed = new SeededEngine(107);
            using (var game = Start()) {
                game.Player.TransferTo(GlobalVars.Layer_Midgard, 3, 3, 49, 2, StaticData.MapArea, true, false);
                CheckTrees(game.Player, false);
                Swing(game, Directions.DtEast);
                CheckTrees(game.Player, true);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                Assert.AreEqual(1, game.Player.Turn);
                Assert.IsNotNull(game.Player.FindItem("PickAxe"));
                CheckTrees(game.Player, true);
            }
        }

        [Test]
        public void FieldBoundary_PickReachesAdjacentForest()
        {
            using var seed = new SeededEngine(107);
            using var game = Start();
            game.Player.TransferTo(GlobalVars.Layer_Midgard, 3, 3, 75, 6, StaticData.MapArea, true, false);
            var next = game.GetField(GlobalVars.Layer_Midgard, 4, 3);
            Assert.AreEqual(PlaceID.pid_Tree, next.GetTile(0, 6).ForeBase);
            Swing(game, Directions.DtEast);
            Assert.AreEqual(PlaceID.pid_Undefined, next.GetTile(0, 6).ForeBase);
            Assert.AreSame(game.Player, game.Player.CurrentField.FindCreature(75, 6));
        }

        [Test]
        public void WorldBoundary_PickAimedOutsideHasNoTarget()
        {
            using var seed = new SeededEngine(107);
            using var game = Start();
            game.Player.TransferTo(GlobalVars.Layer_Wasteland, 0, 0, 0, 7, StaticData.MapArea, true, false);
            var field = game.Player.CurrentField;
            Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(0, 7).ForeBase);
            Assert.IsNull(field.GetTile(-1, 7));
            Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(0, 8).ForeBase);
            Swing(game, Directions.DtWest);
            Assert.AreSame(game.Player, field.FindCreature(0, 7));
            Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(0, 8).ForeBase);
        }
    }
}
