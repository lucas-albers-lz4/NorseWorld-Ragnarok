using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class DeathRayTests
    {
        // WAND-08. Observe the directed item command before actors can move.
        // DeathRay calls Death directly, bypassing radiation damage and reflection.
        [Test]
        public void DeathWand_ResistsButDoesNotReflectOrAbsorb_ContinuesUntilTree()
        {
            CheckLane(AbilityID.Ab_None, CreatureState.Dead);
            CheckLane(AbilityID.Resist_DeathRay, CreatureState.Alive);
            CheckLane(AbilityID.Resist_Ray, CreatureState.Alive);
            CheckLane(AbilityID.Ab_RayReflect, CreatureState.Dead);
            CheckLane(AbilityID.Ab_RayAbsorb, CreatureState.Dead);
            CheckLane(AbilityID.Ab_None, CreatureState.Alive, tree: 1);
            CheckLane(AbilityID.Ab_None, CreatureState.Dead, tree: 2);
        }

        private static void CheckLane(AbilityID defense, CreatureState firstState, int tree = 0)
        {
            using (new SeededEngine(81))
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                var hero = game.Player;
                var field = hero.CurrentField;
                for (int i = 1; i <= 4; i++) {
                    Assert.IsNull(field.FindCreature(hero.PosX - i, hero.PosY));
                    var tile = field.GetTile(hero.PosX - i, hero.PosY);
                    tile.Background = PlaceID.pid_Floor;
                    tile.Foreground = PlaceID.pid_Undefined;
                    if (i == tree) tile.Foreground = PlaceID.pid_Tree;
                }
                int rat = game.FindDataEntry("Rat").GUID;
                var first = field.AddCreature(hero.PosX - (tree == 1 ? 2 : 1), hero.PosY, rat);
                var second = field.AddCreature(hero.PosX - 3, hero.PosY, rat);
                first.HPMax = second.HPMax = 100;
                first.HPCur = second.HPCur = 50;
                if (defense != AbilityID.Ab_None) {
                    first.SetAbility(defense, 100);
                    Assert.AreEqual(100, first.GetAbility(defense));
                    Assert.AreEqual(0, second.GetAbility(defense));
                }
                var wand = TestWorld.SpawnItem(hero, "Wand_Death", 1, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                int hp = hero.HPCur;
                var host = (TestHost)GlobalVars.nwrHost;
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.AreSame(wand, host.PendingTarget.Source);
                host.AnswerDirection(Directions.DtWest);
                Assert.IsNull(host.PendingTarget);
                Console.WriteLine("Death wand vs {0}, tree {1}, first {2}, second {3}, caster {4}, charges {5}",
                    defense, tree, first.State, second.State, hero.State, wand.Bonus);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(hp, hero.HPCur);
                Assert.AreEqual(firstState, first.State, defense.ToString());
                if (firstState == CreatureState.Alive) Assert.AreEqual(50, first.HPCur);
                Assert.AreEqual(tree == 0 ? CreatureState.Dead : CreatureState.Alive, second.State);
                if (tree != 0) {
                    Assert.AreEqual(50, second.HPCur);
                    Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(hero.PosX - tree, hero.PosY).ForeBase);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
