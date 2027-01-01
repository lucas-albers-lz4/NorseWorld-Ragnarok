using System;
using BSLib;
using System.Linq;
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
    public class UnstableMealTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            var game = TravelTests.Load();
            game.Player.Satiety = 1000;
            return game;
        }

        private static Item Meal(NWGameSpace game, string sign, int nutrition)
        {
            var meal = TestWorld.SpawnItem(game.Player, "DeadBody", 1, true);
            var body = new NWCreature(game, null);
            body.InitEx(game.FindDataEntry(sign).GUID, true, false);
            body.State = CreatureState.Dead;
            body.Turn = -10;
            meal.Contents.Add(body);
            Assert.AreEqual(nutrition, meal.Satiety, sign);
            return meal;
        }

        private sealed class JumpRoll(int roll, int seed = 58) : Random(seed)
        {
            public override int Next(int maxValue) => maxValue == 101 ? roll : base.Next(maxValue);
        }

        [Test]
        public void RepeatedKnilbMealsSurviveBlessedCuringAndCanBothFireInOneTurn()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            field.Creatures.Clear();
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 10, 10, StaticData.MapArea, true, false);
            using (new SeededEngine(new JumpRoll(10))) {
                for (int i = 1; i <= 2; i++) {
                    Act(game, CreatureAction.caItemUse, Meal(game, "Knilb", 6).UID);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                    Assert.AreEqual(1000 + 5 * i, hero.Satiety);
                }
                var cure = hero.FindItem("Potion_Curing");
                cure.State = ItemState.is_Blessed;
                Act(game, CreatureAction.caItemUse, cure.UID);
                Assert.AreEqual(-1, hero.Items.IndexOf(cure));
                Assert.AreEqual(new ExtPoint(10, 10), hero.Location);
            }

            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            void Wait(int roll, int jumps)
            {
                var start = hero.Location;
                messages.Clear();
                using (new SeededEngine(new JumpRoll(roll, hero.Turn)))
                    Act(game, CreatureAction.caWait, 0);
                Assert.AreEqual(jumps, messages.Count(m => m == BaseLocale.GetStr(RS.rs_YouveTeleported)));
                Assert.AreEqual(jumps == 0, start.Equals(hero.Location));
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            }
            Wait(10, 0);
            Wait(9, 2);
            hero.SetAbility(AbilityID.Resist_Teleport, 1);
            Wait(9, 0);
            hero.SetAbility(AbilityID.Resist_Teleport, 0);
            Wait(9, 2);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private sealed class BurnRoll(int damage) : Random(58)
        {
            public override int Next(int maxValue) => maxValue == 86 ? damage - 24 : base.Next(maxValue);
        }

        [Test]
        public void JagredinDamageIgnoresFireDragonResistanceAndLeavesNoBurns()
        {
            using var seed = new SeededEngine(58);
            foreach (bool resistant in new[] { false, true }) {
                using var game = Start();
                var hero = game.Player;
                hero.HPMax = hero.HPCur = 150;
                if (resistant) Act(game, CreatureAction.caItemUse, Meal(game, "FireDragon", 85).UID);
                foreach (int damage in new[] { 24, 109 }) {
                    Assert.AreEqual(resistant ? 1 : 0, hero.GetAbility(AbilityID.Resist_Heat));
                    var meal = Meal(game, "Jagredin", 88);
                    int hp = hero.HPCur, turn = hero.Turn, food = hero.Satiety;
                    using (new SeededEngine(new BurnRoll(damage)))
                        game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
                    Assert.AreEqual(hp - damage, hero.HPCur);
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Burns));
                    game.ProcessGameStep();
                    int remaining = hero.HPCur;
                    game.SaveGame(9);
                    game.LoadGame(9);
                    hero = game.Player;
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.AreEqual(food + 87, hero.Satiety);
                    Assert.AreEqual(remaining, hero.HPCur);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Burns));
                }
                var cure = hero.FindItem("Potion_Curing");
                cure.State = ItemState.is_Blessed;
                Act(game, CreatureAction.caItemUse, cure.UID);
                Assert.AreEqual(150, hero.HPCur);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
