using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class BasiliskShieldTests
    {
        private static void Expose(NWCreature basilisk, Player hero)
        {
            int estimate = 0;
            Assert.AreEqual(SkillID.Sk_Basilisk_Poison, basilisk.GetAttackSkill(3, ref estimate));
            // Select the brain's 15% innate attack branch, with no melee fallback.
            using (new SeededEngine(1))
                basilisk.Brain.Attack(hero, true);
        }

        // The guide gives +5/+3/+3 and describes a mirror blackened into
        // a smooth shield. This exposure is a monster skill, not a wand ray.
        [Test]
        public void BasiliskPoisonPassesAllThreeShieldsWithoutChangingTheMirror()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (var (sign, defense) in new[] { ("MirrorShield", 6), ("SmoothShield", 6), ("IronShield", 4) }) {
                using var seed = new SeededEngine(58);
                using var game = TravelTests.Load();
                var hero = game.Player;
                int baseline = hero.ArmorClass;
                var shield = TestWorld.SpawnItem(hero, sign, 1, true);
                Assert.AreEqual(0, shield.Bonus);
                Assert.AreEqual(defense - 1, shield.Entry.Attributes[ItemAttribute.ia_Defense - 1]);
                VillageShop.Equip(game, shield, true);
                Assert.AreSame(shield, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                Assert.AreEqual(baseline + defense, hero.ArmorClass, sign);
                Assert.IsTrue(hero.HasAffect(EffectID.eid_Basilisk_Poison));
                var basilisk = hero.CurrentField.AddCreature(hero.PosX - 3, hero.PosY, game.FindDataEntry("Basilisk").GUID);
                int hp = hero.HPCur, attacker = basilisk.HPCur;
                Expose(basilisk, hero);
                Assert.That(hp - hero.HPCur, Is.InRange(5, 9), sign);
                Assert.AreEqual(attacker, basilisk.HPCur, sign);
                Assert.AreSame(shield, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                Assert.AreEqual(sign, shield.Entry.Sign);
                Assert.AreEqual(baseline + defense, hero.ArmorClass, sign);

                int remaining = hero.HPCur;
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                shield = hero.GetItemByEquipmentKind(BodypartType.bp_LHand);
                Assert.AreEqual(sign, shield.Entry.Sign);
                Assert.AreEqual(baseline + defense, hero.ArmorClass, sign);
                Assert.AreEqual(remaining, hero.HPCur);

                // Prove the attack still lands after reload before adding resistance.
                basilisk = (NWCreature)hero.CurrentField.FindCreature(hero.PosX - 3, hero.PosY);
                Expose(basilisk, hero);
                Assert.AreEqual(hp - remaining, remaining - hero.HPCur, sign);
                Assert.AreEqual(sign, shield.Entry.Sign);
                remaining = hero.HPCur;
                hero.SetAbility(AbilityID.Resist_Poison, 100);
                Expose(basilisk, hero);
                Assert.AreEqual(remaining, hero.HPCur, sign);
                Assert.AreEqual(attacker, basilisk.HPCur, sign);
                VillageShop.Equip(game, shield, false);
                Assert.AreEqual(baseline, hero.ArmorClass, sign);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
