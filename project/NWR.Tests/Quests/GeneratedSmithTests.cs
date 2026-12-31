using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class GeneratedSmithTests
    {
        // Compare the first cave layer's actual loose stock with the cost of two
        // more Phasing doses. A quote is not a claim of successful retrieval.
        private static int QuoteFireWands(NWGameSpace game, NWCreature merchant)
        {
            var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim1);
            int proceeds = 0;
            for (int x = 0; x < layer.W; x++)
            for (int y = 0; y < layer.H; y++) {
                var field = layer.GetField(x, y);
                for (int i = 0; i < field.Items.Count; i++) {
                    var item = field.Items[i];
                    if (item.Entry.Sign != "Wand_Fire" || field.FindBuilding(item.PosX, item.PosY) != null) continue;
                    Assert.AreSame(field, item.Owner);
                    Assert.AreEqual(1, item.Count);
                    Assert.IsTrue(item.Ware && merchant.CanBuy(item, game.Player));
                    proceeds += item.GetTradePrice(merchant, game.Player);
                }
            }
            Assert.GreaterOrEqual(merchant.Money, proceeds);
            return proceeds;
        }

        [Test]
        public void GeneratedBlacksmith_BuysCaveKitAndKeepsSoulRing()
        {
            using var seed = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            game.InitBegin();
            using (new SeededEngine(69)) {
                game.SelectHero("Blacksmith", "Smith");
                game.InitEnd();
            }
            using var route = new SeededEngine(11);
            var hero = game.Player;
            Assert.AreEqual(0, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(2000, hero.Money);
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Anvil", 475));
            var soulRing = hero.FindItem("Ring_SoulTrapping");
            if (soulRing.InUse) VillageShop.Equip(game, soulRing, false);
            // Looking for Phasing before Invisibility exceeded the shop search limit.
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Ring_Invisibility", 475));
            VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
            var dose = VillageShop.FindSupply(game, "Potion_Phasing", 475);
            int before = hero.Money;
            VillageShop.Pay(hero, dose);
            int cost = before - hero.Money;
            Assert.AreEqual(1080, cost);
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(68, hero.Money);
            foreach (string sign in new[] { "Anvil", "Ring_Invisibility", "Ring_SoulTrapping", "Potion_Phasing" }) {
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, sign));
                Assert.AreSame(hero, hero.FindItem(sign).Owner);
            }
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.IsFalse(hero.FindItem("Ring_SoulTrapping").InUse);
            var merchant = (NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder;
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));
            int quote = QuoteFireWands(game, merchant);
            Console.WriteLine("Generated Blacksmith on turn {0} has {1} satiety and {2} potential Fire wand proceeds",
                turn, hero.Satiety, quote);
            Assert.GreaterOrEqual(quote + hero.Money, 2 * cost);
            // A generated food source exists, but reaching it still depends
            // on terrain and creatures. Do not move the hero or the drop.
            var forest = game.GetField(hero.LayerID, 2, 1);
            var herb = forest.Items.FindByCLSID(game.FindDataEntry("StrangeHerb").GUID);
            Assert.AreSame(forest, herb.Owner);
            Assert.AreEqual(1, herb.Count);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
