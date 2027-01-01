using System;
using NUnit.Framework;
using NWR.Creatures;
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
    public class DraugrMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        // Stage a wounded foe and a sure hit in the isolated cave room.
        // Combat creates the body and chooses its actual decay timer.
        private static NWGameSpace DefeatDraugr()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            var field = DisruptionHornTests.Chamber(game);
            var hero = game.Player;
            hero.Satiety = 1000;
            hero.ToHit = 250;
            var foe = field.AddCreature(8, 8, game.FindDataEntry("Draugr").GUID);
            foe.HPCur = 1;
            Act(game, CreatureAction.caAttackMelee, Directions.DtNorth);
            var meal = (Item)field.FindItem(8, 8);
            Assert.IsNotNull(meal);
            Assert.AreEqual(GlobalVars.iid_DeadBody, meal.CLSID);
            Assert.AreSame(foe, meal.Contents[0]);
            Assert.AreEqual(CreatureState.Dead, foe.State);
            Assert.Less(foe.Turn, 0);
            Console.WriteLine($"Draugr defeated T{hero.Turn}, timer {foe.Turn}, {meal.Name}");
            game.SaveGame(Slot);
            return game;
        }

        private static void EatDraugr(NWGameSpace game)
        {
            game.LoadGame(Slot);
            var hero = game.Player;
            Act(game, CreatureAction.caMove, Directions.DtNorth);
            var meal = (Item)hero.CurrentField.FindItem(hero.PosX, hero.PosY);
            Act(game, CreatureAction.caItemPickup, meal.UID);
            Assert.AreSame(meal, hero.FindItem("DeadBody"));
            Assert.AreEqual("Draugr", ((NWCreature)meal.Contents[0]).Entry.Sign);
            int satiety = hero.Satiety;
            Act(game, CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(satiety + 13 - 1, hero.Satiety);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            Console.WriteLine($"Ate Draugr T{hero.Turn}, net satiety {hero.Satiety - satiety}");
        }

        [Test]
        public void DraugrStaysDeadAfterEatingOrNaturalDecay()
        {
            using var seed = new SeededEngine(58);
            using var game = DefeatDraugr();
            int id = game.FindDataEntry("Draugr").GUID;
            int turn = game.Player.Turn;
            var body = (Item)game.Player.CurrentField.FindItem(8, 8);
            int ticks = -((NWCreature)body.Contents[0]).Turn;
            game.LoadGame(Slot);
            var field = game.Player.CurrentField;
            for (int left = ticks; left > 0; left--) {
                body = (Item)field.FindItem(8, 8);
                Assert.IsNotNull(body);
                var dead = (NWCreature)body.Contents[0];
                Assert.AreEqual(id, dead.CLSID);
                Assert.AreEqual(-left, dead.Turn);
                Assert.IsNull(field.Creatures.FindByCLSID(id));
                Act(game, CreatureAction.caWait, 0);
            }
            Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            Assert.IsNull(field.Creatures.FindByCLSID(id));
            Console.WriteLine($"Draugr decayed T{game.Player.Turn}");
            TestWorld.RunTurns(game, 10);
            Assert.IsNull(field.Creatures.FindByCLSID(id));
            int end = game.Player.Turn;

            EatDraugr(game);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.AreEqual(turn + 3, game.Player.Turn);
            TestWorld.RunTurns(game, end - game.Player.Turn);
            Assert.AreEqual(end, game.Player.Turn);
            Assert.IsNull(game.Player.FindItem("DeadBody"));
            Assert.IsNull(game.Player.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            Assert.IsNull(game.Player.CurrentField.Creatures.FindByCLSID(id));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
