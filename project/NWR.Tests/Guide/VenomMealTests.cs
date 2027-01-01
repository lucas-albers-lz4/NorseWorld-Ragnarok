using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Guide.DeadlyMealTests;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class VenomMealTests
    {
        [Test]
        public void PhantomAspAndLowPhausqRollKillThroughAcidResistanceAndSecondLife()
        {
            using var seed = new SeededEngine(58);
            foreach (var (sign, roll) in new[] { ("PhantomAsp", 100), ("Phausq", 4) }) {
                using var game = Start();
                var hero = game.Player;
                hero.SetAbility(AbilityID.Resist_Acid, 1);
                var life = TestWorld.SpawnItem(hero, "Potion_SecondLife", 1, true);
                Act(game, CreatureAction.caItemUse, life.UID);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                Eat(game, sign, 2, roll);
                Assert.AreEqual(CreatureState.Dead, hero.State, sign);
                Reload(game, CreatureState.Dead);
            }
        }

        // Guide p. 26 lists 13% for Phausq. Its instant death branch actually
        // stops at roll 4. Serpent skips it even on the lowest possible roll.
        [Test]
        public void PhausqAndSerpentCauseDamageConfusionAndWeaknessWithoutInoculation()
        {
            using var seed = new SeededEngine(58);
            foreach (var (sign, roll) in new[] { ("Phausq", 5), ("Phausq", 12), ("Serpent", 0) }) {
                using var game = Start();
                var hero = game.Player;
                int hp = hero.HPCur, strength = hero.Strength;
                Eat(game, sign, sign == "Serpent" ? 6 : 2, roll);
                Assert.That(hp - hero.HPCur, Is.InRange(2, 15), sign);
                hero = Reload(game, CreatureState.Alive);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                Assert.IsTrue(hero.Confused);
                Assert.AreEqual(strength - 1, hero.Strength);
                Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
                Assert.IsFalse(hero.Confused);
                Assert.AreEqual(strength - 1, hero.Strength);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void GlardResistanceProtectsAllThreeMealsAfterReload()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            Eat(game, "Glard", 2, 5);
            var hero = Reload(game, CreatureState.Alive);
            Assert.IsTrue(hero.Confused);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            Assert.IsFalse(hero.Confused);
            int strength = hero.Strength;
            foreach (string sign in new[] { "PhantomAsp", "Phausq", "Serpent" }) {
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
                int hp = hero.HPCur;
                Eat(game, sign, sign == "Serpent" ? 6 : 2, 0);
                Assert.AreEqual(hp, hero.HPCur, sign);
                hero = Reload(game, CreatureState.Alive);
                Assert.AreEqual(strength, hero.Strength, sign);
                Assert.IsFalse(hero.Confused, sign);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
            }
        }
    }
}
