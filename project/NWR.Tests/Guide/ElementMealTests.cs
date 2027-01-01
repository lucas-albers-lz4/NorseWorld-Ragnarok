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

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ElementMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const AbilityID Heat = AbilityID.Resist_Heat;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            game.Player.Satiety = 1000;
            game.Player.HPMax = game.Player.HPCur = 100;
            Assert.AreEqual(0, game.Player.GetAbility(Heat));
            return game;
        }

        private sealed class BurnRoll(bool high) : Random(58)
        {
            public override int Next(int maxValue) => maxValue == 10 ? (high ? 9 : 0) : base.Next(maxValue);
        }

        // Fresh bodies are supplied in inventory. This bypasses the pickup
        // weight limit, particularly for the 3,400-weight Fire Giant.
        private static void Eat(NWGameSpace game, string sign, int food, int damage = 0)
        {
            var hero = game.Player;
            var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
            meal.State = ItemState.is_Normal;
            var corpse = new NWCreature(game, null);
            corpse.InitEx(game.FindDataEntry(sign).GUID, true, false);
            corpse.State = CreatureState.Dead;
            corpse.Turn = -10;
            meal.Contents.Add(corpse);
            Assert.AreEqual(food, meal.Satiety);
            int turn = hero.Turn, hp = hero.HPCur, satiety = hero.Satiety;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(new BurnRoll(damage == 25)))
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
            Console.WriteLine($"{sign} heat {hero.GetAbility(Heat)}, damage {hp - hero.HPCur}, food {hero.Satiety - satiety}");
            Assert.AreEqual(hp - damage, hero.HPCur, sign);
            Assert.AreEqual(satiety + food, hero.Satiety, sign);
            Assert.IsNull(hero.FindItem("DeadBody"));
            if (sign == "LowerDwarf")
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_LakeOfFire));
            if (damage == 0 && (sign == "FireGiant" || sign == "Minion"))
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_YouSeemUnaffected));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(satiety + food - 1, hero.Satiety);
        }

        private static void Reload(NWGameSpace game, int resistance)
        {
            int food = game.Player.Satiety, hp = game.Player.HPCur;
            Assert.AreEqual(resistance, game.Player.GetAbility(Heat));
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.AreEqual(resistance, game.Player.GetAbility(Heat));
            Assert.AreEqual(resistance == 0, game.Player.HasAffect(EffectID.eid_Fire));
            Assert.AreEqual(food, game.Player.Satiety);
            Assert.AreEqual(hp, game.Player.HPCur);
            Assert.IsNull(game.Player.FindItem("DeadBody"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void DragonProtectsAgainstBothMealsAndLowerDwarfClearsStackedResistance()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            Eat(game, "FireDragon", 85);
            Reload(game, 1);
            Eat(game, "FireGiant", 13);
            Eat(game, "Minion", 8);
            Eat(game, "FireDragon", 85);
            Assert.AreEqual(2, game.Player.GetAbility(Heat));
            Eat(game, "LowerDwarf", 19);
            Reload(game, 0);
            Eat(game, "FireGiant", 13, 16);
            Eat(game, "Minion", 8, 25);
            Reload(game, 0);
        }

        [Test]
        public void BothUnprotectedMealsBurnAtEachDamageEndpoint()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            foreach (int damage in new[] { 16, 25 }) {
                Eat(game, "FireGiant", 13, damage);
                Eat(game, "Minion", 8, damage);
                Reload(game, 0);
            }
        }
    }
}
