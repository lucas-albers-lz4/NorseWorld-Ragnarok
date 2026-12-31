using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class CaveLootTests
    {
        private const string Scroll = "Scroll_Enchantment";
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static void CheckQuantities(NWGameSpace game)
        {
            foreach (int id in new[] { GlobalVars.Layer_Svartalfheim1, GlobalVars.Layer_Svartalfheim2,
                                      GlobalVars.Layer_Svartalfheim3, GlobalVars.Layer_Armory }) {
                var layer = game.GetLayerByID(id);
                int checkedItems = 0;
                for (int y = 0; y < layer.H; y++)
                for (int x = 0; x < layer.W; x++) {
                    var field = layer.GetField(x, y);
                    for (int i = 0; i < field.Items.Count; i++) {
                        var item = field.Items[i];
                        if (item.Owner != field) continue; // Exclude shop inventory.
                        Assert.Greater(item.Count, 0, field.LandEntry.Sign + " " + item.Entry.Sign);
                        checkedItems++;
                    }
                }
                Assert.Greater(checkedItems, 0, layer.Name);
                Console.WriteLine("{0}: {1} loose items with positive quantities", layer.Name, checkedItems);
            }
        }

        private static void Sell(NWGameSpace game)
        {
            var hero = game.Player;
            var scroll = hero.FindItem(Scroll);
            Assert.AreSame(hero, scroll.Owner);
            Assert.AreEqual(1, scroll.Count);
            Assert.IsTrue(scroll.Ware);
            var village = game.GetField(GlobalVars.Layer_Midgard, 2, 2);
            // Stage the seller inside a real shop on a tile with unrelated stock.
            for (int i = 0; i < village.Items.Count; i++) {
                var stock = village.Items[i];
                if (stock.Entry.Sign == Scroll || village.FindCreature(stock.PosX, stock.PosY) != null) continue;
                var merchant = village.FindBuilding(stock.PosX, stock.PosY)?.Holder as NWCreature;
                if (merchant == null || !merchant.IsTrader || !merchant.CanBuy(scroll, hero)) continue;
                hero.TransferTo(GlobalVars.Layer_Midgard, 2, 2, stock.PosX, stock.PosY, StaticData.MapArea, true, false);
                Assert.AreEqual(stock.Location, hero.Location);
                int coins = hero.Money, till = merchant.Money;
                Assert.AreEqual(3750, scroll.GetTradePrice(merchant, hero));
                merchant.Buy(scroll, hero, true);
                Assert.AreEqual(coins + 3750, hero.Money);
                Assert.AreEqual(till - 3750, merchant.Money);
                Assert.IsNull(hero.FindItem(Scroll));
                Assert.AreSame(village, scroll.Owner);
                Assert.GreaterOrEqual(village.Items.IndexOf(scroll), 0);
                Assert.AreEqual(9000, scroll.GetTradePrice(hero, merchant));
                Assert.IsFalse(hero.CanBuy(scroll, merchant));
                return;
            }
            Assert.Fail("No village trader could buy Enchantment");
        }

        [Test]
        public void Blacksmith_CaveEnchantment_CanBeSoldOrUpgradeAnvilAfterReload()
        {
            // Slot 8 predates generated item quantities. Exercise a fresh start
            // and branch at pickup so selling and reading use the same drop.
            using var seed = new SeededEngine(71);
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                game.InitBegin();
                game.SelectHero("Blacksmith", "Smith");
                game.InitEnd();
                CheckQuantities(game);
                var hero = game.Player;
                var field = game.GetField(GlobalVars.Layer_Svartalfheim2, 1, 2);
                var scroll = (Item)field.Items.FindByCLSID(game.FindDataEntry(Scroll).GUID);
                Assert.IsNotNull(scroll);
                Assert.AreSame(field, scroll.Owner);
                Assert.AreEqual(ItemState.is_Normal, scroll.State);
                Assert.AreEqual(1, scroll.Count);
                Assert.AreEqual(7500, scroll.Price);
                Assert.AreEqual(1f, scroll.Weight);
                TestWorld.ClearCreatures(field);
                hero.TransferTo(field.Layer.EntryID, 1, 2, scroll.PosX, scroll.PosY, StaticData.MapArea, true, false);
                float initial = hero.TotalWeight;
                QuestAcquisitionTests.Collect(hero, scroll);
                Assert.AreEqual(initial + 1, hero.TotalWeight, 0.001);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                Sell(game);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var anvil = TestWorld.SpawnItem(game.Player, "Anvil", 1, true);
                EitriRouteTests.ReadEnchantment(game);
                Assert.AreSame(anvil, game.Player.FindItem("PlatinumAnvil"));
                Assert.AreEqual(1, anvil.Count);
                Assert.AreSame(game.Player, anvil.Owner);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                Assert.IsNull(game.Player.FindItem(Scroll));
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(game.Player, "PlatinumAnvil"));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
