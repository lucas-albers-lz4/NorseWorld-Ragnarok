using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class IvoryStaffTests
    {
        // Match the damage percentile and contact roll across fresh opponents.
        private sealed class Rolls(int width, bool high, int hitRoll) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? hitRoll : base.Next(maxValue);
        }

        private static int Strike(string sign, bool armed, bool high, int hitRoll)
        {
            using var seed = new SeededEngine(58);
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            // Isolate the weapon from skill, strength, armor and parry modifiers.
            hero.ToHit = 50;
            hero.Strength = 18;
            hero.SetAbility(AbilityID.Ab_HandToHand, 0);
            hero.SetAbility(AbilityID.Ab_BluntWeapon, 0);
            if (armed) {
                var staff = TestWorld.SpawnItem(hero, "IvoryStaff", 1, true);
                staff.State = ItemState.is_Normal;
                VillageShop.Equip(game, staff, true);
                Assert.AreSame(staff, hero.PrimaryWeapon);
            }
            Assert.AreEqual(armed ? 21 : 15, hero.DBMin);
            Assert.AreEqual(armed ? 45 : 25, hero.DBMax);
            var field = hero.CurrentField;
            Assert.IsNull(field.FindCreature(hero.PosX - 1, hero.PosY));
            var foe = field.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry(sign).GUID);
            Assert.AreEqual(sign == "Rat" ? CreatureState.Alive : CreatureState.Undead, foe.State);
            foe.ArmorClass = 0;
            foe.SetAbility(AbilityID.Ab_Parry, 0);
            foe.HPMax = foe.HPCur = 200;
            int turn = hero.Turn;
            using (new SeededEngine(new Rolls(hero.DBMax - hero.DBMin + 1, high, hitRoll)))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            // Measure before world recovery and retaliation.
            int damage = 200 - foe.HPCur;
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return damage;
        }

        [Test]
        // The guide lists +10 accuracy and +21–30 vs undead. In the current
        // engine a roll of 49 hits and 50 misses in all four comparisons.
        public void SameDamageAndContactThresholdAgainstLivingAndUndead()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (string sign in new[] { "Rat", "Vampire" }) {
                foreach (bool high in new[] { false, true }) {
                    int bare = Strike(sign, false, high, 49);
                    Assert.AreEqual(high ? 25 : 15, bare, sign);
                    Assert.AreEqual(high ? 20 : 6, Strike(sign, true, high, 49) - bare, sign);
                }
                Assert.AreEqual(0, Strike(sign, false, false, 50), sign);
                Assert.AreEqual(0, Strike(sign, true, false, 50), sign);
            }
        }

        [Test]
        public void MagicalStaffCanHitAShadeThatRejectsAnUnarmedStrike()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            Assert.AreEqual(0, Strike("Shade", false, false, 0));
            Assert.AreEqual(21, Strike("Shade", true, false, 0));
        }
    }
}
