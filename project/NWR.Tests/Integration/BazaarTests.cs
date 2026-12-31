using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class BazaarTests
    {
        private const string Eye = "Amulet_SertrudEye";
        private const string Scroll = "Scroll_Enchantment";

        private static Item Ground(NWField field, string sign, int x, int y)
        {
            for (int i = 0; i < field.Items.Count; i++) {
                Item item = field.Items[i];
                if (item.Entry.Sign == sign && item.PosX == x && item.PosY == y) return item;
            }
            return null;
        }

        private static void VerifySale(Player hero, int till, int startingGold = 1000)
        {
            NWField field = hero.CurrentField;
            var merchant = (NWCreature)field.FindBuilding(11, 3).Holder;
            Assert.AreEqual(startingGold + 150, hero.Money);
            Assert.AreEqual(till - 150, merchant.Money);
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));
            Assert.IsNull(hero.FindItem(Scroll));
            Item sold = Ground(field, Scroll, 11, 3);
            Assert.IsNotNull(sold);
            Assert.AreSame(field, sold.Owner);
            int eyes = 0;
            for (int i = 0; i < hero.Items.Count; i++) {
                Item item = hero.Items[i];
                if (item.Entry.Sign != Eye) continue;
                Assert.AreSame(hero, item.Owner);
                eyes += item.Count;
            }
            Assert.AreEqual(3, eyes);
            Assert.IsNull(Ground(field, Eye, 11, 3));
            Assert.IsNull(Ground(field, Eye, 16, 5));
            Assert.IsNull(Ground(field, Eye, 3, 6));
        }

        internal static Item CollectScroll(NWGameSpace game)
        {
            Player hero = game.Player;
            Assert.AreEqual(1000, hero.Money);
            Assert.IsNull(hero.FindItem(Eye));
            Assert.IsNull(hero.CurrentField.FindBuilding(33, 14));
            Item scroll = Ground(hero.CurrentField, Scroll, 33, 14);
            Assert.IsNotNull(scroll);
            Assert.AreEqual(hero.Location, scroll.Location);
            Assert.IsTrue(hero.CanTake(scroll, false));
            game.DoPlayerAction(CreatureAction.caItemPickup, scroll.UID);
            game.ProcessGameStep();
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreSame(hero, scroll.Owner);
            return scroll;
        }

        internal static int BuyEyes(NWGameSpace game, Item scroll, int startingGold = 1000)
        {
            Player hero = game.Player;
            Assert.AreEqual(startingGold, hero.Money);
            Assert.AreEqual(11, hero.PosX);
            Assert.AreEqual(3, hero.PosY);
            NWField field = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Field_Bazaar, field.EntryID);
            var shop = field.FindBuilding(11, 3);
            var merchant = (NWCreature)shop.Holder;
            Assert.IsTrue(merchant.IsTrader);
            Assert.AreSame(shop, merchant.FindHouse());
            int till = merchant.Money;
            Item[] stock = { Ground(field, Eye, 11, 3), Ground(field, Eye, 16, 5), Ground(field, Eye, 3, 6) };
            // Opening the shop identifies its wares and lists the entire floor.
            foreach (Item item in stock) {
                Assert.IsNotNull(item);
                Assert.IsTrue(shop.Area.Contains(item.PosX, item.PosY));
                item.Identified = true;
            }
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));
            Assert.IsTrue(hero.CanTake(stock[0], true));
            Assert.IsFalse(hero.CanBuy(stock[0], merchant));

            // InventoryWindow.DropInvItem sells pack wares onto the shop floor.
            Assert.IsTrue(scroll.Ware && !scroll.InUse);
            Assert.AreEqual(3750, scroll.GetTradePrice(merchant, hero));
            Assert.IsTrue(merchant.CanBuy(scroll, hero));
            merchant.Buy(scroll, hero, true);
            Assert.AreEqual(startingGold + 3750, hero.Money);
            Assert.AreEqual(till - 3750, merchant.Money);
            Assert.AreSame(scroll, Ground(field, Scroll, 11, 3));
            int debt = 0;
            foreach (Item item in stock) {
                Assert.AreEqual(1200, item.GetTradePrice(hero, merchant));
                Assert.IsTrue(hero.CanTake(item, true));
                Assert.IsTrue(hero.CanBuy(item, merchant));
                hero.Buy(item, merchant, true);
                Assert.AreSame(hero, item.Owner);
                debt += 1200;
                Assert.AreEqual(debt, hero.GetDebt(merchant.Name));
                Assert.AreEqual(startingGold + 3750, hero.Money);
            }
            hero.PayDebt(merchant);
            VerifySale(hero, till, startingGold);
            return till;
        }

        internal static Item VisitShop(NWGameSpace game)
        {
            Assert.IsNull(game.GetField(GlobalVars.Layer_GodsFortress, 0, 0).FindCreature(33, 14));
            game.Player.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 33, 14, StaticData.MapArea, true, false);
            var scroll = CollectScroll(game);
            Assert.IsNull(game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2).FindCreature(11, 3));
            game.Player.TransferTo(GlobalVars.Layer_Svartalfheim3, 2, 2, 11, 3, StaticData.MapArea, true, false);
            return scroll;
        }

        // Seed only the Bazaar builder. World generation consumes earlier
        // random draws, and slot 8 already contains a stocked Bazaar.
        [Test]
        public void GeneratedToolShop_BlackGemIsOptionalAndCostsMoreThanStartingPurse()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2);
            Assert.AreEqual(1000, game.Player.Money);
            foreach (int seed in new[] { 2, 69, 91 }) {
                TestWorld.ClearCreatures(field);
                field.Clear();
                using (new SeededEngine(seed)) UniverseBuilder.Build_Bazaar(field);
                Assert.AreEqual(GlobalVars.Field_Bazaar, field.EntryID);
                var shop = field.FindBuilding(54, 13);
                var merchant = (NWCreature)shop.Holder;
                Assert.IsTrue(merchant.IsTrader);
                int stock = 0, gems = 0;
                for (int i = 0; i < field.Items.Count; i++) {
                    var item = field.Items[i];
                    if (!shop.Area.Contains(item.PosX, item.PosY)) continue;
                    Assert.AreSame(merchant, item.Owner);
                    stock++;
                    if (item.Entry.Sign != "BlackGem") continue;
                    Assert.AreEqual(1, item.Count);
                    Assert.AreEqual(9600, item.GetTradePrice(game.Player, merchant));
                    Assert.IsFalse(game.Player.CanBuy(item, merchant));
                    gems++;
                }
                Assert.AreEqual(75, stock, "15 by 5 tool shop interior");
                Assert.AreEqual(seed == 91 ? 0 : 1, gems, "Bazaar seed " + seed);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SellEnchantmentAndBuyThreeEyes()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            string root = AppDomain.CurrentDomain.BaseDirectory;
            int till;
            using (var game = HarnessBootstrap.Init(root)) {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                game.LoadGame(slot);
                till = BuyEyes(game, VisitShop(game));
                game.SaveGame(slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                    "terrainsLoad(): ok", "journalLoad(): ok");
                VerifySale(game.Player, till);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
