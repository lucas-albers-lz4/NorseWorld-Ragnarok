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
    // Printed p. 21. Characterize the current command boundaries separately
    // from the guide's level/strength requirement and directional lightning.
    [TestFixture]
    public class MjollnirMeleeTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static Item Wield(NWGameSpace game, int level, int strength)
        {
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            hero.Level = level;
            hero.Strength = strength;
            var hammer = TestWorld.SpawnItem(hero, "Mjollnir", 1, true);
            hammer.State = ItemState.is_Normal;
            VillageShop.Equip(game, hammer, true);
            Assert.AreSame(hammer, hero.PrimaryWeapon);
            Assert.AreEqual(level, hero.Level);
            Assert.AreEqual(strength, hero.Strength);
            return hammer;
        }

        private static NWCreature Target(Player hero)
        {
            var field = hero.CurrentField;
            int x = hero.PosX - 1, y = hero.PosY;
            Assert.IsNull(field.FindCreature(x, y));
            var rat = field.AddCreature(x, y, hero.Space.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 200;
            return rat;
        }

        // Pin only the damage endpoint and hit roll. Check actual HP before
        // the victim can regenerate or move in the following world tick.
        private sealed class Endpoint(int width, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? 0 : base.Next(maxValue);
        }

        [Test]
        public void WieldsAndHitsBothSidesOfTheListedRequirements()
        {
            using var seed = new SeededEngine(58);
            foreach (int level in new[] { 19, 20 })
            foreach (int strength in new[] { 19, 20 }) {
                using var game = Start();
                var hero = game.Player;
                var hammer = Wield(game, level, strength);
                int min = hero.DBMin, max = hero.DBMax;
                Assert.AreEqual(44, min);
                Assert.AreEqual(130, max);
                bool high = strength == 20;
                var rat = Target(hero);
                int turn = hero.Turn;
                using (new SeededEngine(new Endpoint(max - min + 1, high)))
                    game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                Console.WriteLine($"L{level} S{strength} {min}-{max}, hit {200 - rat.HPCur}");
                Assert.AreEqual(high ? max : min, 200 - rat.HPCur);
                Assert.AreSame(hero, rat.LastAttacker);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreSame(hammer, hero.PrimaryWeapon);
                VillageShop.Equip(game, hammer, false);
                Assert.AreEqual(29, min - hero.DBMin);
                Assert.AreEqual(105, max - hero.DBMax);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ItemUseCurrentlySpendsATurnWithoutLightning()
        {
            // The inventory UI excludes the hammer from Use. Probe the engine
            // command directly, with and without a supplied direction.
            using var seed = new SeededEngine(58);
            foreach (bool directed in new[] { false, true }) {
                using var game = Start();
                var hero = game.Player;
                var hammer = Wield(game, 20, 20);
                hero.MPCur = hero.MPMax = 20;
                var rat = Target(hero);
                int turn = hero.Turn, bonus = hammer.Bonus, food = hero.Satiety;
                var aim = new EffectExt();
                aim.SetParam(EffectParams.ep_Direction, Directions.DtWest);
                game.DoPlayerAction(CreatureAction.caItemUse, hammer.UID, directed ? aim : null);
                Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
                Assert.AreEqual(200, rat.HPCur);
                Assert.IsNull(rat.LastAttacker);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(food - 1, hero.Satiety);
                Assert.AreEqual(20, hero.MPCur);
                Assert.AreEqual(bonus, hammer.Bonus);
                Assert.AreSame(hammer, hero.PrimaryWeapon);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
