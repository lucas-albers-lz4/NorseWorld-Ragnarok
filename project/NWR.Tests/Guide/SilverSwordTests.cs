using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class SilverSwordTests
    {
        private sealed class Endpoint(int width, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? 0 : base.Next(maxValue);
        }

        // Printed p. 21 describes destruction on contact. At the werewolf's
        // natural maximum even the strongest hit here leaves one HP.
        [Test]
        public void WerewolfAndControlTakeOrdinaryMeleeDamage()
        {
            using var seed = new SeededEngine(58);
            foreach (string target in new[] { "Werewolf", "Rat" }) {
                Strike(target, 45, false);
                Strike(target, 45, true);
            }
        }

        [Test]
        public void LethalPhysicalDamageCreditsTheWerewolfKill()
        {
            using var seed = new SeededEngine(58);
            Strike("Werewolf", 30, true);
        }

        private static void Strike(string target, int hp, bool high)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            int min = hero.DBMin, max = hero.DBMax;
            var sword = TestWorld.SpawnItem(hero, "SilverSword", 1, true);
            sword.State = ItemState.is_Normal;
            VillageShop.Equip(game, sword, true);
            Assert.AreSame(sword, hero.PrimaryWeapon);
            Assert.AreEqual(5, hero.DBMin - min);
            Assert.AreEqual(19, hero.DBMax - max);

            var field = hero.CurrentField;
            Assert.IsNull(field.FindCreature(hero.PosX - 1, hero.PosY));
            var foe = field.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry(target).GUID);
            foe.HPMax = foe.HPCur = hp;
            int damage = high ? 44 : 20;
            int turn = hero.Turn, xp = hero.Experience, credit = hero.GetAttackExp(foe);
            using (new SeededEngine(new Endpoint(hero.DBMax - hero.DBMin + 1, high)))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            // Inspect the impact before the next game step allows retaliation.
            Console.WriteLine($"{target} {hp} -> {(foe.State == CreatureState.Dead ? "dead" : foe.HPCur.ToString())}, XP +{hero.Experience - xp}");
            Assert.AreSame(hero, foe.LastAttacker);
            if (damage < hp) {
                Assert.AreEqual(CreatureState.Alive, foe.State);
                Assert.AreEqual(hp - damage, foe.HPCur);
                Assert.AreEqual(xp, hero.Experience);
            } else {
                Assert.AreEqual(CreatureState.Dead, foe.State);
                Assert.Greater(credit, 0);
                Assert.AreEqual(xp + credit, hero.Experience);
            }
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreSame(sword, hero.PrimaryWeapon);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
