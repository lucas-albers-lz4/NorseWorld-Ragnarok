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
using ZRLib.Map;

namespace NWR.Tests.Integration
{
    // #96 applies to automatic steps. The player can still walk off the bridge.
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
        public void GroundedPath_FollowsTheBridgeToUnseenFloor()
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
                int turn = player.Turn;
                for (int i = 0; i < 7; i++) {
                    var next = player.GetStep(Target);
                    Assert.IsFalse(next.IsEmpty, "bridge step " + i);
                    Assert.AreNotEqual(PlaceID.pid_Space, player.CurrentField.GetTile(next.X, next.Y).BackBase);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove,
                        Directions.GetDirByCoords(player.PosX, player.PosY, next.X, next.Y));
                    Assert.AreEqual(next, player.Location);
                    Console.WriteLine("Bridge turn {0}, tile {1}, state {2}", player.Turn, player.Location, player.State);
                }
                Assert.AreEqual(Target, player.Location);
                Assert.AreEqual(turn + 7, player.Turn);
                Assert.AreEqual(CreatureState.Alive, player.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void VisibleGoal_DetoursAroundSpaceAndRejectsAnAdjacentVoid()
        {
            using (new SeededEngine(4))
            using (var game = LoadFortress()) {
                var player = game.Player;
                Assert.AreEqual(ExtPoint.Empty, player.GetStep(Void));
                // Open a short sight line across one void tile with floor on either side.
                var goal = new ExtPoint(58, 8);
                var field = player.CurrentField;
                for (int x = goal.X; x <= Start.X; x++) {
                    for (int y = 7; y <= 9; y++) {
                        var tile = field.GetTile(x, y);
                        tile.Background = (ushort)(x == 59 && y == 8 ? PlaceID.pid_Space : PlaceID.pid_Floor);
                        tile.Foreground = PlaceID.pid_Undefined;
                    }
                }
                player.Survey = 12;
                Assert.IsTrue(player.IsSeen(goal.X, goal.Y, true));
                var next = player.GetStep(goal);
                Assert.AreEqual(59, next.X);
                Assert.AreEqual(1, Math.Abs(next.Y - 8));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void InsanityTurn_IsolatedHeroHasNoSafeStep()
        {
            using (new SeededEngine(4))
            using (var game = LoadFortress()) {
                var player = game.Player;
                var field = player.CurrentField;
                for (int x = Start.X - 1; x <= Start.X + 1; x++) {
                    for (int y = Start.Y - 1; y <= Start.Y + 1; y++) {
                        if (!Start.Equals(x, y)) field.GetTile(x, y).Background = PlaceID.pid_Space;
                    }
                }
                Assert.AreEqual(ExtPoint.Empty, player.GetStep(Target));
                player.ProwlingBegin(EffectID.eid_Insanity);
                Assert.AreEqual(ExtPoint.Empty, player.Brain.GetEvadePos(game.FindCreature(GlobalVars.cid_Thor)));
                int turn = player.Turn;
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, player.Turn);
                Assert.AreEqual(Start, player.Location);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Assert.IsTrue(player.Prowling);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void FieldEdge_UsesDestinationFallRulesAndKeepsRatMovement()
        {
            using (new SeededEngine(4))
            using (var game = LoadSlot8()) {
                var bridge = game.GetField(GlobalVars.Layer_Midgard, 1, 6);
                var west = game.GetField(GlobalVars.Layer_Midgard, 0, 6);
                Assert.AreEqual(GlobalVars.Land_Bifrost, bridge.LandID);
                Assert.AreNotEqual(GlobalVars.Land_Bifrost, west.LandID);
                int width = StaticData.FieldWidth;
                var tile = west.GetTile(width - 1, 10);
                tile.Background = PlaceID.pid_Space;
                tile.Foreground = PlaceID.pid_Undefined;
                Assert.AreSame(tile, bridge.GetTile(-1, 10));
                Assert.AreEqual(PathSearch.BARRIER_COST, bridge.GetPathTileCost(game.Player, -1, 10, tile));
                var landing = bridge.GetTile(0, 10);
                landing.Background = PlaceID.pid_Space;
                landing.Foreground = PlaceID.pid_Undefined;
                Assert.Less(west.GetPathTileCost(game.Player, width, 10, landing), PathSearch.BARRIER_COST);

                var rat = game.AddCreatureEx(GlobalVars.Layer_Midgard, 1, 6, 52, 1, game.FindDataEntry("Rat").GUID);
                tile.Background = PlaceID.pid_Floor;
                Assert.IsTrue(rat.CanMove(bridge, -1, 10));
                Assert.Less(bridge.GetPathTileCost(rat, -1, 10, tile), PathSearch.BARRIER_COST);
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
        public void InsanityTurn_GroundedPlayerStartsAcrossTheBridgeWithoutInput()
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
                Assert.AreEqual(new ExtPoint(60, 9), player.Location);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Assert.IsTrue(player.Prowling);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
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
                Assert.AreEqual(new ExtPoint(53, 1), player.GetStep(new ExtPoint(53, 1)));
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
