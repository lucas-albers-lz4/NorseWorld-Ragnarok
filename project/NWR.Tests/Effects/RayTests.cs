using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RayTests
    {
        // The slot 8 Viking faces west along a controlled lane. Inspect impact
        // before the next world tick can move the targets or regenerate HP.
        private static NWGameSpace Start()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            var game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            var hero = game.Player;
            var field = hero.CurrentField;
            for (int i = 1; i <= 4; i++) {
                Assert.IsNull(field.FindCreature(hero.PosX - i, hero.PosY));
                var tile = field.GetTile(hero.PosX - i, hero.PosY);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = PlaceID.pid_Undefined;
            }
            return game;
        }

        private static NWCreature Rat(Player hero, int distance)
        {
            var rat = hero.CurrentField.AddCreature(hero.PosX - distance, hero.PosY, hero.Space.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 100;
            return rat;
        }

        private static void AimWest(NWGameSpace game, string sign)
        {
            var item = TestWorld.SpawnItem(game.Player, sign, 1, true);
            item.State = ItemState.is_Normal;
            if (item.Kind == ItemKind.ik_Wand) item.Bonus = 2;
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.AreSame(item, host.PendingTarget.Source);
            host.AnswerDirection(Directions.DtWest);
            Assert.IsNull(host.PendingTarget);
            if (item.Kind == ItemKind.ik_Wand) Assert.AreEqual(1, item.Bonus);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void FireWand_HitsAdjacentRatAndContinuesWithoutBurningCaster()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                int hp = hero.HPCur;
                var near = Rat(hero, 1);
                var far = Rat(hero, 2);
                AimWest(game, "Wand_Fire");
                Assert.AreEqual(hp, hero.HPCur);
                Assert.Less(near.HPCur, 100);
                Assert.Less(far.HPCur, 100);
            }
        }

        [Test]
        public void FireWand_BurnsFirstTreeAndStopsBeforeRat()
        {
            for (int distance = 2; distance >= 1; distance--) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var hero = game.Player;
                    var tree = hero.CurrentField.GetTile(hero.PosX - distance, hero.PosY);
                    tree.Foreground = PlaceID.pid_Tree;
                    var behind = Rat(hero, distance + 1);
                    AimWest(game, "Wand_Fire");
                    Assert.AreEqual(PlaceID.pid_Undefined, tree.ForeBase, "Tree at distance " + distance);
                    Assert.AreEqual(100, behind.HPCur);
                }
            }
        }

        [Test]
        public void GrapplingHook_PullsOneTileOrHitsTheBlockingCreature()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                int x = hero.PosX, y = hero.PosY;
                var field = hero.CurrentField;
                AimWest(game, "GrapplingHook");
                Assert.AreEqual(x - 1, hero.PosX);
                Assert.AreSame(hero, field.FindCreature(x - 1, y));
                Assert.IsNull(field.FindCreature(x, y));
            }
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var origin = hero.Location;
                var near = Rat(hero, 1);
                AimWest(game, "GrapplingHook");
                Assert.AreEqual(origin, hero.Location);
                Assert.Less(near.HPCur, 100);
            }
        }

        [Test]
        public void GrapplingHook_LeavesNonSwimmerInPitAtWaterButPullsOntoRubble()
        {
            foreach (int ground in new[] { PlaceID.pid_Water, PlaceID.pid_Rubble }) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    int x = hero.PosX, y = hero.PosY;
                    field.GetTile(x - 1, y).Background = (ushort)ground;
                    Assert.IsFalse(hero.CanMove(field, x - 1, y));
                    TestWorld.ApplyEffect(hero, EffectID.eid_PitTrap);
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_PitTrap));
                    AimWest(game, "GrapplingHook");
                    bool pulled = ground == PlaceID.pid_Rubble;
                    Assert.AreEqual(pulled ? x - 1 : x, hero.PosX);
                    Assert.AreSame(hero, field.FindCreature(hero.PosX, y));
                    Assert.AreEqual(pulled, hero.Effects.FindEffectByID(EffectID.eid_PitTrap) == null);
                }
            }
        }

        [Test]
        public void Polymorph_AtFieldEdgeCannotCreateCreatureOnWrongMap()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var village = hero.CurrentField;
                int y = hero.PosY;
                Assert.IsNull(village.FindCreature(0, y));
                village.GetTile(0, y).Background = PlaceID.pid_Floor;
                village.GetTile(0, y).Foreground = PlaceID.pid_Undefined;
                hero.TransferTo(hero.LayerID, 2, 2, 0, y, StaticData.MapArea, true, false);
                var west = game.GetField(hero.LayerID, 1, 2);
                var tree = west.GetTile(west.Width - 1, y);
                tree.Foreground = PlaceID.pid_Tree;
                Assert.AreSame(tree, village.GetTile(-1, y));
                int before = village.Creatures.Count;
                AimWest(game, "Wand_Polymorph");
                Assert.AreEqual(before, village.Creatures.Count);
                Assert.AreEqual(PlaceID.pid_Tree, tree.ForeBase);
            }
        }

        [Test]
        public void MonsterBreath_ReachesAdjacentCreatureTarget()
        {
            using (new SeededEngine(69))
            using (var game = Start())
            using (var ext = new EffectExt()) {
                var hero = game.Player;
                var near = Rat(hero, 1);
                var beyond = Rat(hero, 2);
                ext.SetParam(EffectParams.ep_Creature, near);
                hero.UseEffect(EffectID.eid_Wyvern_Breath, null, InvokeMode.im_Use, ext);
                Assert.Less(near.HPCur, 100);
                Assert.AreEqual(100, beyond.HPCur);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
