using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class SaiTests
    {
        // Compare the actual Spear ability. The guide's weaponmaster has
        // no direct class equivalent here. A zero roll also favors any
        // positive percentage check for maiming on contact.
        private sealed class StrikeRoll(int width, int roll, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? roll : base.Next(maxValue);
        }

        [Test]
        public void LowAndHighHitsLeaveBothTrollAttacksIntact()
        {
            using var seed = new SeededEngine(58);
            foreach (int training in new[] { 0, 100 }) {
                Assert.AreEqual(19, Strike(training, 0, false));
                Assert.AreEqual(38, Strike(training, 0, true));
            }
        }

        [Test]
        public void TrainingTurnsABorderlineMissIntoAHit()
        {
            // With 50 to-hit against AC 6, compare chances of 38 and 48.
            using var seed = new SeededEngine(58);
            Assert.AreEqual(0, Strike(0, 43, false));
            Assert.AreEqual(19, Strike(100, 43, false));
        }

        private static int Strike(int training, int roll, bool high)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            hero.Strength = 18;
            hero.ToHit = 50;
            hero.SetAbility(AbilityID.Ab_Spear, training);
            int min = hero.DBMin, max = hero.DBMax, attacks = hero.Attacks;
            var sai = TestWorld.SpawnItem(hero, "Sai", 1, true);
            sai.State = ItemState.is_Normal;
            VillageShop.Equip(game, sai, true);
            Assert.AreSame(sai, hero.PrimaryWeapon);
            Assert.AreEqual(AbilityID.Ab_Spear, hero.GetActionAbility(CreatureAction.caAttackMelee, sai));
            Assert.AreEqual(training, hero.GetAbility(AbilityID.Ab_Spear));
            Assert.AreEqual(4, hero.DBMin - min);
            Assert.AreEqual(13, hero.DBMax - max);
            Assert.AreEqual(attacks, hero.Attacks);

            var troll = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Troll").GUID);
            Assert.AreEqual(6, troll.ArmorClass);
            Assert.AreEqual(2, troll.Attacks);
            int turn = hero.Turn, hp = troll.HPCur;
            using (new SeededEngine(new StrikeRoll(hero.DBMax - hero.DBMin + 1, roll, high)))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            int damage = hp - troll.HPCur;
            Console.WriteLine($"Spear {training}, roll {roll}, damage {damage}, troll attacks {troll.Attacks}");
            Assert.AreSame(hero, troll.LastAttacker);
            Assert.Greater(troll.HPCur, 0);
            Assert.AreEqual(2, troll.Attacks);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(2, troll.Attacks);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return damage;
        }
    }
}
