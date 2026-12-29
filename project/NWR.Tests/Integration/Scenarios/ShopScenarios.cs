using System;
using System.IO;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using NWR.Items;
using NWR.Tests.Quests;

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
                game.SaveGame(2); // Ordinary smith for the pack purchase and payment.
                SaveEquipmentBranch(game, 5);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (new SeededEngine(69))
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(8);
                var hero = game.Player;
                hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 56, 16, StaticData.MapArea, true, false);
                var wand = QuestAcquisitionTests.PickUpWand(hero, 56, stage: false);
                QuestAcquisitionTests.Wish(hero, wand, "Red bag", spendTurn: true);
                Assert.IsNotNull(hero.FindItem("RedBag"));
                BazaarTests.VisitShop(game);
                game.SaveGame(8);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        internal static void SaveEquipmentBranch(NWGameSpace game, int slot)
        {
            // #116. Direct equipment spends a turn. Hold only this seller so an
            // interior step cannot reopen both doors after the credit refresh.
            var hero = game.Player;
            var seller = (NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder;
            seller.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
            game.SaveGame(slot);
        }

        internal static void CheckSmithyDoors(Player hero, Building shop, bool open)
        {
            Assert.AreEqual(2, shop.Doors.Count);
            var exits = new[] { new ExtPoint(24, 12), new ExtPoint(20, 11) };
            var positions = new ExtPoint[2];
            for (int i = 0; i < shop.Doors.Count; i++) {
                var door = shop.Doors[i];
                positions[i] = new ExtPoint(door.X, door.Y);
                string where = "Smithy door " + door.X + "," + door.Y;
                Assert.AreEqual(open ? DoorState.Opened : DoorState.Closed, door.State, where);
                Assert.AreEqual(open, hero.CanMove(hero.CurrentField, door.X, door.Y), where);
            }
            CollectionAssert.AreEquivalent(exits, positions);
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

        private enum Location { Shop, Bag, Pack, Equipped }

        private static void Check(string root, int slot, bool bazaar, Location location, bool paid)
        {
            bool bought = location != Location.Shop;
            bool bagged = location == Location.Bag;
            bool equipped = location == Location.Equipped;
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                    "terrainsLoad(): ok", "journalLoad(): ok");
                var hero = game.Player;
                Assert.AreEqual(CreatureState.Alive, hero.State);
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
                Assert.AreEqual(bought && !bagged ? 1 : 0, QuestAcquisitionTests.CountItems(hero, sign),
                    "Loose or worn " + sign + " in slot " + slot);
                var purchase = hero.FindItem(sign);
                if (bazaar) {
                    Assert.AreEqual(3, hero.FindItem("Wand_Wishing").Bonus);
                    var bag = hero.FindItem("RedBag");
                    Assert.AreSame(hero, bag.Owner);
                    Assert.AreEqual(bagged ? 1 : 0, bag.Contents.Count, "Bag in slot " + slot);
                    if (bagged) {
                        purchase = (Item)bag.Contents[0];
                        Assert.AreSame(bag, purchase.Owner);
                    }
                }
                if (bought) {
                    Assert.IsNotNull(purchase);
                    Assert.AreEqual(sign, purchase.Entry.Sign);
                    if (!bagged) Assert.AreSame(hero, purchase.Owner);
                    Assert.AreEqual(equipped, purchase.InUse);
                    Assert.IsTrue(purchase.Identified);
                    Assert.AreEqual(1, purchase.Count);
                }
                Assert.AreEqual((bazaar ? 3 : 38) + (equipped ? 1 : 0), hero.Turn);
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
                    Assert.IsNull(hero.FindItem("RedBag"));
                    Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                    Assert.AreEqual(bought ? 0 : 1, Stock(shop, sign));
                    Assert.AreEqual(new ExtPoint(24, 12), hero.Location);
                    bool held = slot == 5 || slot == 0;
                    Assert.AreEqual(held, seller.Effects.FindEffectByID(EffectID.eid_Paralysis) != null);
                    if (held) Assert.AreEqual(new ExtPoint(22, 12), seller.Location);
                    CheckSmithyDoors(hero, shop, debt == 0);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        public static void Verify(string root)
        {
            Check(root, 6, bazaar: true, location: Location.Shop, paid: false);
            Check(root, 9, bazaar: true, location: Location.Bag, paid: false);
            Check(root, 7, bazaar: true, location: Location.Bag, paid: true);
            Check(root, 1, bazaar: true, location: Location.Pack, paid: true);
            Check(root, 5, bazaar: false, location: Location.Shop, paid: false);
            Check(root, 0, bazaar: false, location: Location.Equipped, paid: false);
            Check(root, 4, bazaar: false, location: Location.Pack, paid: false);
            Check(root, 3, bazaar: false, location: Location.Pack, paid: true);
            Check(root, 2, bazaar: false, location: Location.Equipped, paid: true);
        }
    }
}
