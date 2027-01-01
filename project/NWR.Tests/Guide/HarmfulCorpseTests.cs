using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class HarmfulCorpseTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        // Stage only the encounter and final blow. Use the resulting floor item.
        private static Item Collect(NWGameSpace game, string sign)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            var foe = field.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry(sign).GUID);
            foe.HPCur = 1;
            hero.ToHit = 200;
            using (new SeededEngine(12))
                Act(game, CreatureAction.caAttackMelee, Directions.DtWest);
            Assert.AreEqual(CreatureState.Dead, foe.State);
            var meal = (Item)field.Items.FindByCLSID(GlobalVars.iid_DeadBody);
            Assert.AreSame(foe, meal.Contents[0]);
            Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreEqual(hero.Location, meal.Location);
            Assert.IsTrue(hero.CanTake(meal, false));
            Act(game, CreatureAction.caItemPickup, meal.UID);
            Assert.AreSame(meal, hero.FindItem("DeadBody"));
            return meal;
        }

        private static Player Reload(NWGameSpace game)
        {
            int hp = game.Player.HPCur, food = game.Player.Satiety, turn = game.Player.Turn;
            Assert.IsNull(game.Player.FindItem("DeadBody"));
            game.SaveGame(9);
            game.LoadGame(9);
            var hero = game.Player;
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(hp, hero.HPCur);
            Assert.AreEqual(food, hero.Satiety);
            return hero;
        }

        [Test]
        public void BloodslugCostsThirtyNutritionPlusOneTurn()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var meal = Collect(game, "Bloodslug");
            Assert.AreEqual(-30, meal.Satiety);
            int food = game.Player.Satiety, hp = game.Player.HPCur;
            Act(game, CreatureAction.caItemUse, meal.UID);
            var hero = Reload(game);
            Assert.AreEqual(food - 31, hero.Satiety);
            Assert.AreEqual(hp, hero.HPCur);
            var ration = hero.FindItem("FoodRation") ?? TestWorld.SpawnItem(hero, "FoodRation", 1, true);
            Act(game, CreatureAction.caItemUse, ration.UID);
            Assert.AreEqual(food - 31 + 199, hero.Satiety);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void CorpseLeavesPersistentDiseaseWithoutDamageUntilCured()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var meal = Collect(game, "Corpse");
            int food = game.Player.Satiety, hp = game.Player.HPCur;
            Act(game, CreatureAction.caItemUse, meal.UID);
            Assert.IsNotNull(game.Player.Effects.FindEffectByID(EffectID.eid_Diseased));
            var hero = Reload(game);
            Assert.AreEqual(food, hero.Satiety);
            for (int i = 0; i < 30; i++) {
                Act(game, CreatureAction.caWait, 0);
                var disease = hero.Effects.FindEffectByID(EffectID.eid_Diseased);
                Assert.AreEqual(EffectAction.ea_Persistent, disease.Action);
                Assert.AreEqual(0, disease.Duration);
                Assert.AreEqual(hp, hero.HPCur);
            }
            Act(game, CreatureAction.caItemUse, TestWorld.SpawnItem(hero, "Potion_Curing", 1, true).UID);
            Assert.IsNull(Reload(game).Effects.FindEffectByID(EffectID.eid_Diseased));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void AcidOrPoisonResistancePreventsDregDamageConfusionAndWeakness()
        {
            foreach (var (acid, poison) in new[] { (0, 0), (0, 1), (1, 0), (1, 1) }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var meal = Collect(game, "Dreg");
                var hero = game.Player;
                hero.SetAbility(AbilityID.Resist_Acid, acid);
                hero.SetAbility(AbilityID.Resist_Poison, poison);
                bool harmed = acid == 0 && poison == 0;
                int hp = hero.HPCur, food = hero.Satiety, strength = hero.Strength, turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
                if (harmed) Assert.That(hp - hero.HPCur, Is.InRange(2, 15));
                else Assert.AreEqual(hp, hero.HPCur);
                game.ProcessGameStep();
                hero = Reload(game);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(food, hero.Satiety);
                Assert.AreEqual(harmed ? strength - 1 : strength, hero.Strength);
                Assert.AreEqual(acid, hero.GetAbility(AbilityID.Resist_Acid));
                Assert.AreEqual(poison, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.AreEqual(harmed, hero.Confused);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                if (harmed) {
                    int duration = hero.Effects.FindEffectByID(EffectID.eid_Confusion).Duration;
                    Assert.That(duration, Is.InRange(4, 14));
                    for (int i = 1; i <= duration; i++) {
                        Act(game, CreatureAction.caWait, 0);
                        Assert.AreEqual(i < duration, hero.Confused);
                    }
                    Assert.AreEqual(strength - 1, hero.Strength);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
