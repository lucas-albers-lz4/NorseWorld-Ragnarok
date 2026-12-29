using System;
using BSLib;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Creatures
{
    [TestFixture]
    public class PursuitTests
    {
        private static NWGameSpace Start()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            var game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            return game;
        }

        [Test]
        public void DetourUsesFirstFreeStep_EvenWhenDestinationIsOccupied()
        {
            var game = Start();
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
            // A wall forces a detour. The only free first step is northeast.
            for (int x = 39; x <= 43; x++) {
                for (int y = 5; y <= 9; y++) {
                    Assert.IsNull(field.FindCreature(x, y));
                    var tile = field.GetTile(x, y);
                    tile.Background = PlaceID.pid_Floor;
                    tile.Foreground = PlaceID.pid_WallN;
                }
            }
            foreach (var pt in new[] { new ExtPoint(40, 7), new ExtPoint(41, 6), new ExtPoint(42, 7) }) {
                field.GetTile(pt.X, pt.Y).Foreground = PlaceID.pid_Undefined;
            }
            hero.TransferTo(GlobalVars.Layer_Asgard, 1, 0, 40, 7, StaticData.MapArea, true, false);
            var goal = new ExtPoint(42, 7);
            var first = new ExtPoint(41, 6);
            Assert.IsFalse(hero.CanMove(field, 41, 7));
            Assert.AreEqual(first, hero.GetStep(goal), "empty destination");

            int rat = game.FindDataEntry("Rat").GUID;
            var target = game.AddCreatureEx(hero.LayerID, 1, 0, goal.X, goal.Y, rat);
            Assert.AreSame(target, field.FindCreature(goal.X, goal.Y));
            Assert.AreEqual(first, hero.GetStep(goal), "approach an occupied destination");
            var blocker = game.AddCreatureEx(hero.LayerID, 1, 0, first.X, first.Y, rat);
            Assert.AreSame(blocker, field.FindCreature(first.X, first.Y));
            Assert.IsTrue(hero.GetStep(goal).IsEmpty, "an occupied intermediate tile still blocks the route");
        }

        [Test]
        public void VigridCombatantsInflictDamageWhileHeroWaitsInMidgard()
        {
            using (new SeededEngine(59)) {
                var game = Start();
                using (new SeededEngine(59)) {
                    game.DoRagnarok();
                }
                var field = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
                Assert.AreEqual(GlobalVars.Land_Vigrid, field.LandID);
                Assert.AreEqual(10, field.Creatures.Count);
                var fighters = new NWR.Creatures.NWCreature[10];
                int[] hp = new int[fighters.Length];
                for (int i = 0; i < fighters.Length; i++) {
                    fighters[i] = field.Creatures[i];
                    hp[i] = fighters[i].HPCur;
                }
                TestWorld.RunTurns(game, 10);
                Assert.AreEqual(GlobalVars.Layer_Midgard, game.Player.LayerID);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                bool damaged = false;
                for (int i = 0; i < fighters.Length; i++) {
                    if (fighters[i].HPCur < hp[i]) damaged = true;
                }
                Assert.IsTrue(damaged, "all combatants still at starting HP");
            }
        }
    }
}
