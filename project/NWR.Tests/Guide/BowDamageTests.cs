using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class BowDamageTests
    {
        private sealed class Rolls(int contact, int damage) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == 101 ? contact : maxValue == 5 ? damage : base.Next(maxValue);
        }

        private static void CheckBow(bool crossbow)
        {
            using var seed = new SeededEngine(58);
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            var bow = TestWorld.SpawnItem(hero, crossbow ? "CrossBow" : "LongBow", 1, true);
            var ammo = TestWorld.SpawnItem(hero, crossbow ? "Bolt" : "Arrow", 7, true);
            VillageShop.Equip(game, bow, true);
            VillageShop.Equip(game, ammo, true);
            Assert.AreSame(bow, hero.PrimaryWeapon);
            Assert.AreSame(ammo, hero.GetWeaponAmmo(bow));
            Assert.AreEqual(0, bow.Bonus);
            Assert.AreEqual(0, ammo.Bonus);

            // Hold the shooter's stat contribution at +2 damage and 33 base accuracy before bow bonuses.
            hero.Strength = 14;
            hero.Luck = 10;
            hero.Level = 3;
            var trained = crossbow ? AbilityID.Ab_CrossBow : AbilityID.Ab_LongBow;
            var other = crossbow ? AbilityID.Ab_LongBow : AbilityID.Ab_CrossBow;
            int unchanged = hero.GetAbility(other);
            var field = hero.CurrentField;
            Assert.IsNull(field.FindCreature(hero.PosX - 1, hero.PosY));
            Assert.IsNull(field.FindCreature(hero.PosX - 2, hero.PosY));
            var rat = field.AddCreature(hero.PosX - 2, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.ArmorClass = 0;
            rat.SetAbility(AbilityID.Ab_Parry, 0);
            rat.HPMax = rat.HPCur = 100;
            rat.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");

            void Shoot(int skill, int roll, int damageRoll, int expected)
            {
                hero.SetAbility(trained, skill);
                int hp = rat.HPCur, rounds = ammo.Count;
                int turn = hero.Turn;
                using (new SeededEngine(new Rolls(roll, damageRoll)))
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtWest);
                Assert.AreSame(hero, rat.LastAttacker);
                Assert.AreEqual(expected, hp - rat.HPCur, $"{bow.Entry.Sign}, skill {skill}, roll {roll}");
                Assert.AreEqual(rounds - 1, ammo.Count);
                Assert.IsTrue(ammo.InUse);
                Assert.AreEqual(skill + (expected > 0 ? 1 : 0), hero.GetAbility(trained));
                Assert.AreEqual(unchanged, hero.GetAbility(other));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
            }

            int threshold = crossbow ? 58 : 48;
            Shoot(0, 0, 0, 3);
            Shoot(0, threshold - 1, 4, 7);
            Shoot(0, threshold, 0, 0);
            Shoot(80, threshold, 0, 3);
            Shoot(80, threshold + 7, 4, 7);
            Shoot(80, threshold + 8, 0, 0);
            Assert.AreEqual(1, ammo.Count);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // The guide lists 1–10 + skill/20 and 1–20 + skill/10. Both currently
        // roll the projectile's 1–5 instead, with skill affecting contact only.
        [Test]
        public void BothBowsTrainOnHitsAndImproveAccuracyWithoutRaisingDamage()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            CheckBow(false);
            CheckBow(true);
        }
    }
}
