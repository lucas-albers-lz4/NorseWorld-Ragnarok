using System;
using System.Linq;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class UrnTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start(int count)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            game.Player.Satiety = 1000;
            var urn = TestWorld.SpawnItem(game.Player, "Urn", count, true);
            urn.State = ItemState.is_Normal;
            Assert.AreEqual(0, urn.Contents.Count);
            Assert.AreEqual(count, QuestAcquisitionTests.CountItems(game.Player, "Urn"));
            return game;
        }

        // Contents are rolled on use. Pin the seven-way choice and, for
        // orange powder, the following percentage roll only.
        private sealed class UrnRoll(int result, int chance) : Random(58)
        {
            public override int Next(int maxValue) => maxValue == 7 ? result :
                result == 1 && maxValue == 101 ? chance : base.Next(maxValue);
        }

        private static void Eat(NWGameSpace game, int result, int message, int food, int chance = 0)
        {
            var hero = game.Player;
            int turn = hero.Turn, satiety = hero.Satiety, strength = hero.Strength;
            int count = QuestAcquisitionTests.CountItems(hero, "Urn");
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(new UrnRoll(result, chance)))
                game.DoPlayerAction(CreatureAction.caItemUse, hero.FindItem("Urn").UID);
            string text = BaseLocale.GetStr(RS.rs_ThisUrnContains) + BaseLocale.GetStr(message);
            if (result == 5) text += " " + BaseLocale.GetStr(RS.rs_YouGag);
            Assert.AreEqual(1, messages.Count(m => m == text), text);
            Assert.AreEqual(satiety + food, hero.Satiety, text);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn, text);
            Assert.AreEqual(satiety + food - 1, hero.Satiety, text);
            Assert.AreEqual(strength + (result == 0 ? 1 : 0), hero.Strength, text);
            Assert.AreEqual(count - 1, QuestAcquisitionTests.CountItems(hero, "Urn"), text);
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(game.FindDataEntry("Urn").GUID));
            Console.WriteLine($"{text} Turn {hero.Turn}, satiety {hero.Satiety}, strength {hero.Strength}");
        }

        private static void Reload(NWGameSpace game)
        {
            var hero = game.Player;
            int turn = hero.Turn, satiety = hero.Satiety, strength = hero.Strength;
            int count = QuestAcquisitionTests.CountItems(hero, "Urn");
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.AreEqual(turn, game.Player.Turn);
            Assert.AreEqual(satiety, game.Player.Satiety);
            Assert.AreEqual(strength, game.Player.Strength);
            Assert.AreEqual(count, QuestAcquisitionTests.CountItems(game.Player, "Urn"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void MealsAndGreenPowderConsumeOneUrnEvenWhenASmallerUrnIsAnnounced()
        {
            using var seed = new SeededEngine(58);
            using var game = Start(6);
            Eat(game, 0, RS.rs_Urn_GreenPowder, 10);
            Eat(game, 3, RS.rs_Urn_Meat, 200);
            Eat(game, 4, RS.rs_Urn_Food, 300);
            Reload(game);
            Eat(game, 5, RS.rs_Urn_RottenFood, -10);
            Eat(game, 2, RS.rs_Urn_Nothing, 0);
            Eat(game, 6, RS.rs_Urn_SmallerUrn, 0);
            Reload(game);
            Assert.IsNull(game.Player.FindItem("Urn"));
        }

        [Test]
        public void OrangePowderChecksTheThirdSightThresholdAndReload()
        {
            using var seed = new SeededEngine(58);
            using var game = Start(2);
            Assert.IsFalse(game.Player.SeekInvisible);
            Eat(game, 1, RS.rs_Urn_OrangePowder, 10, chance: 10);
            Reload(game);
            Assert.IsFalse(game.Player.SeekInvisible);
            Eat(game, 1, RS.rs_Urn_OrangePowder, 10, chance: 9);
            Assert.IsTrue(game.Player.SeekInvisible);
            Reload(game);
            Assert.IsNotNull(game.Player.Effects.FindEffectByID(EffectID.eid_ThirdSight));
            Assert.IsTrue(game.Player.SeekInvisible);
        }
    }
}
