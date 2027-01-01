using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MealIdentityTests
    {
        private static void Eat(NWGameSpace game, string sign, int nutrition)
        {
            var hero = game.Player;
            int food = hero.Satiety, turn = hero.Turn;
            var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
            var corpse = new NWCreature(game, null);
            corpse.InitEx(game.FindDataEntry(sign).GUID, true, false);
            corpse.State = CreatureState.Dead;
            corpse.Turn = -10;
            meal.Contents.Add(corpse);
            Act(game, CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(food + nutrition - 1, hero.Satiety, sign);
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.IsNull(hero.FindItem("DeadBody"));
        }

        [Test]
        public void DifferentHumanClassesStillCountAsCannibalism()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            game.Player.Morality = 75;
            game.Player.Satiety = 500;
            Eat(game, "Norseman", 11);
            Assert.AreEqual(50, game.Player.Morality);
            Eat(game, "Sage", 11);
            Assert.AreEqual(25, game.Player.Morality);
            Eat(game, "Rat", 3);
            game.SaveGame(9);
            game.LoadGame(9);
            Assert.AreEqual(25, game.Player.Morality);
            Assert.AreEqual(522, game.Player.Satiety);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void IvyCreeperClearsFourMentalEffectsButLeavesBlindness()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var conditions = new[] { EffectID.eid_BrainScarring, EffectID.eid_Insanity,
                EffectID.eid_Hallucination, EffectID.eid_Confusion };
            foreach (var id in conditions)
                game.Player.AddEffect(id, ItemState.is_Normal, EffectAction.ea_Persistent, 40, "");
            game.Player.AddEffect(EffectID.eid_Blindness, ItemState.is_Normal, EffectAction.ea_Persistent, 40, "");
            foreach (var id in conditions) Assert.IsNotNull(game.Player.Effects.FindEffectByID(id), id.ToString());
            Eat(game, "IvyCreeper", 4);
            CheckCure();
            game.SaveGame(9);
            game.LoadGame(9);
            CheckCure();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void CheckCure()
            {
                foreach (var id in conditions) Assert.IsNull(game.Player.Effects.FindEffectByID(id), id.ToString());
                Assert.IsTrue(game.Player.Blindness);
            }
        }
    }
}
