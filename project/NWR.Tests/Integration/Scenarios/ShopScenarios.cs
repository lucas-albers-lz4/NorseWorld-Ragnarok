using System;
using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using NWR.Items;

namespace NWR.Tests.Integration.Scenarios
{
    // Two branches of the slot 8 Viking. SDL handles every trade and payment.
    internal static class ShopScenarios
    {
        public static void Prepare(string root)
        {
            if (Directory.Exists(Path.Combine(root, "save"))) {
                throw new InvalidOperationException("Prepare the shops only in a fresh play session");
            }
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", 8);
            using (new SeededEngine(69))
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(8);
                var shield = VillageShop.FindArmor(game, VillageShop.NeedsBow(game));
                Assert.AreEqual("IronShield", shield.Entry.Sign);
                game.SaveGame(5);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(8);
                BazaarTests.VisitShop(game);
                game.SaveGame(8);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static int Stock(Building shop, string sign)
        {
            int count = 0;
            var field = (NWField)shop.Owner;
            for (int i = 0; i < field.Items.Count; i++) {
                var item = field.Items[i];
                if (item.Entry.Sign != sign || !shop.Area.Contains(item.PosX, item.PosY)) continue;
                Assert.AreSame(field, item.Owner);
                count += item.Count;
            }
            return count;
        }

        private static void Check(string root, int slot, bool bazaar, bool bought, bool paid)
        {
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                    "terrainsLoad(): ok", "journalLoad(): ok");
                var hero = game.Player;
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(bazaar ? 1 : 38, hero.Turn);
                var shop = hero.CurrentField.FindBuilding(hero.PosX, hero.PosY);
                var seller = (NWCreature)shop.Holder;
                Assert.IsTrue(seller.IsTrader);
                Assert.AreSame(shop, seller.FindHouse());
                int price = bazaar ? 1200 : 300;
                int sale = bazaar && bought ? 3750 : 0;
                int net = sale - (paid ? price : 0);
                int debt = bought && !paid ? price : 0;
                Console.WriteLine("Slot {0}: hero {1}, {2} till {3}, debt {4}", slot,
                    hero.Money, seller.Name, seller.Money, hero.GetDebt(seller.Name));
                Assert.AreEqual(1000 + net, hero.Money);
                Assert.AreEqual((bazaar ? 15106 : 21888) - net, seller.Money);
                Assert.AreEqual(debt, hero.GetDebt(seller.Name));

                string sign = bazaar ? "Amulet_SertrudEye" : "IronShield";
                var purchase = hero.FindItem(sign);
                if (bought) {
                    Assert.IsNotNull(purchase);
                    Assert.AreSame(hero, purchase.Owner);
                    Assert.IsTrue(purchase.Identified);
                    Assert.AreEqual(1, purchase.Count);
                } else {
                    Assert.IsNull(purchase);
                }
                if (bazaar) {
                    Assert.AreEqual(GlobalVars.Field_Bazaar, hero.CurrentField.EntryID);
                    Assert.AreEqual(bought ? 2 : 3, Stock(shop, sign));
                    Assert.AreEqual(!bought, hero.HasItem("Scroll_Enchantment"));
                    if (bought) {
                        using (var items = hero.CurrentField.Items.SearchListByPos(hero.PosX, hero.PosY)) {
                            Assert.AreEqual(1, items.Count);
                            var sold = (Item)items[0];
                            Assert.AreEqual("Scroll_Enchantment", sold.Entry.Sign);
                            Assert.AreEqual(1, sold.Count);
                            Assert.AreSame(hero.CurrentField, sold.Owner);
                        }
                    }
                } else {
                    Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                    Assert.AreEqual(bought ? 0 : 1, Stock(shop, sign));
                    Assert.AreEqual(2, shop.Doors.Count);
                    foreach (var door in shop.Doors) {
                        Assert.AreEqual(debt == 0 ? DoorState.Opened : DoorState.Closed, door.State, "Smithy slot " + slot);
                        Assert.AreEqual(debt == 0, hero.CanMove(hero.CurrentField, door.X, door.Y));
                    }
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        public static void Verify(string root)
        {
            Check(root, 6, bazaar: true, bought: false, paid: false);
            Check(root, 9, bazaar: true, bought: true, paid: false);
            Check(root, 7, bazaar: true, bought: true, paid: true);
            Check(root, 5, bazaar: false, bought: false, paid: false);
            Check(root, 4, bazaar: false, bought: true, paid: false);
            Check(root, 3, bazaar: false, bought: true, paid: true);
        }
    }
}
