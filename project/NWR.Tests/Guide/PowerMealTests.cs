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
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class PowerMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static Item Meal(NWGameSpace game, string sign)
        {
            var item = TestWorld.SpawnItem(game.Player, "DeadBody", 1, true);
            item.State = ItemState.is_Normal;
            var corpse = new NWCreature(game, null);
            corpse.InitEx(game.FindDataEntry(sign).GUID, true, false);
            corpse.State = CreatureState.Dead;
            corpse.Turn = -10;
            item.Contents.Add(corpse);
            return item;
        }

        [Test]
        public void Breleor_RetainsBothSkillsAndReachesCrossroadsAfterReload()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            void Skills(int rank)
            {
                Assert.AreEqual(rank, hero.GetSkill(SkillID.Sk_Cartography));
                Assert.AreEqual(rank, hero.GetSkill(SkillID.Sk_DimensionTravel));
            }
            Skills(0);
            for (int i = 1; i <= 2; i++) {
                int food = hero.Satiety;
                Act(game, CreatureAction.caItemUse, Meal(game, "Breleor").UID);
                Assert.IsNull(hero.FindItem("DeadBody"));
                Assert.AreEqual(food + 27, hero.Satiety);
                Skills(i);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Skills(i);
            }
            Act(game, CreatureAction.caSkillUse, (int)SkillID.Sk_DimensionTravel);
            Assert.AreEqual(GlobalVars.Layer_Crossroads, hero.LayerID);
            Skills(2);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Blur_SingleMealWearsOffAfterReload()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            int initial = game.Player.Speed;
            EatBlur(game, 4, initial + 10);
            int ticks = game.Player.Effects.FindEffectByID(EffectID.eid_Speedup).Duration;
            Assert.IsTrue(ticks >= 29 && ticks <= 49);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.AreEqual(initial + 10, game.Player.Speed);
            Assert.AreEqual(ticks, game.Player.Effects.FindEffectByID(EffectID.eid_Speedup).Duration);
            for (int i = 0; i < ticks; i++) Act(game, CreatureAction.caWait, 0);
            Assert.IsNull(game.Player.Effects.FindEffectByID(EffectID.eid_Speedup));
            Assert.AreEqual(initial, game.Player.Speed);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Blur_RepeatedMealsWarnAtFiftyAndKillAtSeventyAfterReload()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            Assert.AreEqual(10, game.Player.Speed);
            // Roll 4 adds ten, roll 7 adds nine. Only the meals change speed.
            for (int speed = 20; speed <= 40; speed += 10) EatBlur(game, 4, speed);
            game.SaveGame(Slot);
            EatBlur(game, 7, 49);
            game.LoadGame(Slot);
            EatBlur(game, 4, 50);
            EatBlur(game, 4, 60);
            game.SaveGame(Slot);
            foreach (bool lethal in new[] { false, true }) {
                game.LoadGame(Slot);
                Assert.AreEqual(60, game.Player.Speed);
                EatBlur(game, lethal ? 4 : 7, lethal ? 70 : 69);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void EatBlur(NWGameSpace game, int seed, int expected)
        {
            var hero = game.Player;
            var item = Meal(game, "Blur");
            int turn = hero.Turn, food = hero.Satiety;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(seed))
                game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.AreEqual(expected, hero.Speed);
            Assert.IsNull(hero.FindItem("DeadBody"));
            if (expected == 70) {
                Assert.AreEqual(CreatureState.Dead, hero.State);
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_HeartBursts));
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_KilledByAcceleration));
                Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(item));
                return;
            }
            CollectionAssert.Contains(messages, BaseLocale.GetStr(expected < 50 ? RS.rs_YouStayFaster : RS.rs_DangerouslyFast));
            game.ProcessGameStep();
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(food + 2, hero.Satiety);
            Assert.AreEqual(expected, hero.Speed);
        }
    }
}
