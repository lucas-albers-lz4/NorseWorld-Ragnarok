using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MysteryMealTests
    {
        private sealed class Outcome(int choice) : Random(41)
        {
            public override int Next(int maxValue) => maxValue == 3 ? choice : base.Next(maxValue);
        }

        [Test]
        public void CookieFeedsWithoutReversingAnyOfTheThreeMysteryResults()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (int choice in new[] { 0, 1, 2 }) {
                using var game = TravelTests.Load();
                var hero = game.Player;
                int writing = hero.GetSkill(SkillID.Sk_Writing), fennling = hero.GetSkill(SkillID.Sk_Fennling);
                int turn = hero.Turn;
                hero.Satiety = 600;
                var vial = TestWorld.SpawnItem(hero, "Potion_Mystery", 1, true);
                vial.State = ItemState.is_Normal;
                var cookie = TestWorld.SpawnItem(hero, "MagicCookie", 1, true);
                cookie.State = ItemState.is_Normal;
                using (new SeededEngine(new Outcome(choice)))
                    game.DoPlayerAction(CreatureAction.caItemUse, vial.UID);
                game.ProcessGameStep();
                CheckResult();
                int before = hero.Satiety;
                Act(game, CreatureAction.caItemUse, cookie.UID);
                Assert.AreEqual(before + 9, hero.Satiety);
                Assert.AreEqual(turn + 2, hero.Turn);
                Assert.IsNull(hero.FindItem("MagicCookie"));
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                CheckResult();
                Assert.IsNull(hero.FindItem("MagicCookie"));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                void CheckResult()
                {
                    Assert.AreEqual(choice == 0, hero.Effects.FindEffectByID(EffectID.eid_LegsMissing) != null);
                    Assert.AreEqual(fennling + (choice == 1 ? 1 : 0), hero.GetSkill(SkillID.Sk_Fennling));
                    Assert.AreEqual(writing + (choice == 2 ? 1 : 0), hero.GetSkill(SkillID.Sk_Writing));
                }
            }
        }

        [Test]
        public void SpeckledGrowthInsanityOutlastsHallucinationUntilIvyCreeperMeal()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var food = TestWorld.SpawnItem(hero, "SpeckledGrowth", 1, true);
            food.State = ItemState.is_Normal;
            hero.Satiety = 900;
            int start = hero.Turn;
            Act(game, CreatureAction.caItemUse, food.UID);
            Assert.AreEqual(900, hero.Satiety);
            Assert.AreEqual(start + 1, hero.Turn);
            Assert.IsNull(hero.FindItem("SpeckledGrowth"));
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Hallucination));
            Assert.AreEqual(0, hero.Effects.FindEffectByID(EffectID.eid_Insanity).Duration);
            int left = hero.Effects.FindEffectByID(EffectID.eid_Hallucination).Duration;
            Assert.Greater(left, 0);
            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Assert.AreEqual(left, hero.Effects.FindEffectByID(EffectID.eid_Hallucination).Duration);
            // Select quiet turns to isolate expiry from uncontrolled movement.
            for (int i = 0; i < left; i++) {
                using var quiet = new SeededEngine(1);
                Act(game, CreatureAction.caWait, 0);
            }
            Assert.AreEqual(start + 1 + left, hero.Turn);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Hallucination));
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Insanity));

            // Supply the remedy separately so the timing check needs no hunt.
            var corpse = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
            var ivy = new NWR.Creatures.NWCreature(game, null);
            ivy.InitEx(game.FindDataEntry("IvyCreeper").GUID, true, false);
            ivy.State = CreatureState.Dead;
            corpse.Contents.Add(ivy);
            Act(game, CreatureAction.caItemUse, corpse.UID);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Insanity));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
