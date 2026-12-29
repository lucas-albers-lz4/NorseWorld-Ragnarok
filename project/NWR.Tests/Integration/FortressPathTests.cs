using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Creatures.Brain.Goals;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    // #96 records current path selection. Automatic safety during forced
    // play remains a separate decision from intentional manual movement.
    [TestFixture]
    public class FortressPathTests
    {
        private static readonly ExtPoint Start = new ExtPoint(60, 8);
        private static readonly ExtPoint Void = new ExtPoint(59, 9);
        private static readonly ExtPoint Target = new ExtPoint(55, 11);

        private static NWGameSpace LoadSlot8()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static NWGameSpace LoadFortress()
        {
            var game = LoadSlot8();
            game.Player.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, Start.X, Start.Y, StaticData.MapArea, true, false);
            return game;
        }

        [Test]
        public void GroundedPath_ChoosesSpaceAlthoughTheBridgeIsWalkable()
        {
            using (new SeededEngine(4))
            using (var game = LoadFortress()) {
                var player = game.Player;
                FieldPlay.RequireControl(game);
                Assert.IsInstanceOf<LeaderBrain>(player.Brain);
                Assert.AreEqual(Start, player.Location);
                Assert.IsFalse(player.HasMovement(Movements.mkFly));
                Assert.IsFalse(player.IsSeen(Target.X, Target.Y, true));
                Assert.AreEqual(PlaceID.pid_Space, player.CurrentField.GetTile(Void.X, Void.Y).BackBase);
                Assert.IsTrue(player.CanMove(player.CurrentField, Void.X, Void.Y));
                var first = player.GetStep(Target);
                Assert.AreEqual(Void, first);
                Console.WriteLine("Grounded first step {0}, background {1}", first, player.CurrentField.GetTile(first.X, first.Y).BackBase);

                int turn = player.Turn;
                var bridge = new[] {
                    Directions.DtSouth, Directions.DtSouth, Directions.DtSouthWest,
                    Directions.DtWest, Directions.DtWest, Directions.DtWest, Directions.DtWest
                };
                foreach (int direction in bridge) {
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, direction);
                    Console.WriteLine("Bridge turn {0}, tile {1}, state {2}", player.Turn, player.Location, player.State);
                }
                Assert.AreEqual(Target, player.Location);
                Assert.AreEqual(turn + bridge.Length, player.Turn);
                Assert.AreEqual(CreatureState.Alive, player.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void FlyingPath_CrossesSpace()
        {
            using (new SeededEngine(4))
            using (var game = LoadFortress()) {
                var player = game.Player;
                player.SetAbility(AbilityID.Ab_Levitation, 1);
                Assert.IsTrue(player.HasMovement(Movements.mkFly));
                var first = player.GetStep(Target);
                Assert.AreEqual(Void, first);
                QuestAcquisitionTests.Act(game, CreatureAction.caMove,
                    Directions.GetDirByCoords(player.PosX, player.PosY, first.X, first.Y));
                Assert.AreEqual(first, player.Location);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Console.WriteLine("Flying first step {0}, state {1}", player.Location, player.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ManualSpaceEntry_GroundedPlayerFalls()
        {
            using (new SeededEngine(4))
            using (var game = LoadFortress()) {
                var player = game.Player;
                FieldPlay.RequireControl(game);
                Assert.IsFalse(player.HasMovement(Movements.mkFly));
                game.DoPlayerAction(CreatureAction.caMove, Directions.DtSouthWest);
                Assert.AreEqual(Void, player.Location);
                AssertFellIntoSpace(player);
                Console.WriteLine("Manual entry {0}, state {1}", player.Location, player.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void InsanityTurn_GroundedPlayerFallsWithoutInput()
        {
            using (new SeededEngine(4))
            using (var game = LoadFortress()) {
                var player = game.Player;
                player.ProwlingBegin(EffectID.eid_Insanity);
                Assert.IsTrue(player.Prowling);
                Assert.IsInstanceOf<BeastBrain>(player.Brain);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                Assert.IsFalse(player.HasMovement(Movements.mkFly));
                game.ProcessGameStep();
                var travel = player.Brain.FindGoalByKind(GoalKind.gk_Travel) as TravelGoal;
                Assert.IsNotNull(travel);
                Assert.AreEqual(Target, travel.Position);
                Console.WriteLine("Insanity first step {0}, state {1}, travel goal {2}",
                    player.Location, player.State, travel.Position);
                Assert.AreEqual(Void, player.Location);
                AssertFellIntoSpace(player);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void BifrostSpaceEntry_GroundedPlayerFallsToNiflheim()
        {
            using (new SeededEngine(4))
            using (var game = LoadSlot8()) {
                var player = game.Player;
                player.TransferTo(GlobalVars.Layer_Midgard, 1, 6, 52, 1, StaticData.MapArea, true, false);
                var bridge = player.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Bifrost, bridge.LandID);
                Assert.IsFalse(player.HasMovement(Movements.mkFly));
                Assert.AreEqual(PlaceID.pid_Bifrost, bridge.GetTile(52, 1).BackBase);
                Assert.AreEqual(PlaceID.pid_Space, bridge.GetTile(53, 1).BackBase);
                FieldPlay.RequireControl(game);
                game.DoPlayerAction(CreatureAction.caMove, Directions.DtEast);
                Assert.AreEqual(GlobalVars.Layer_Niflheim, player.LayerID);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                Assert.IsFalse(game.BifrostCollapsed);
                Console.WriteLine("Bifrost space (53,1) leads to Niflheim {0}, state {1}", player.Location, player.State);
                CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_YouFallToNiflheim));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void AssertFellIntoSpace(Player player)
        {
            Assert.AreEqual(CreatureState.Dead, player.State);
            CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_YouFallIntoSpace));
        }
    }
}
