using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;

namespace NWR.Tests.Integration
{
    internal static class VillageShop
    {
        private static int ArmorGain(Player hero, Item item)
        {
            // Keep the starting weapon, including both hands of a Woodsman's bow.
            if (item.GetAttribute(ItemAttribute.ia_Defense) <= 1 || item.Kind == ItemKind.ik_Ring)
                return 0;
            var old = hero.GetItemByEquipmentKind(item.EquipmentKind);
            if (old == null && !hero.CanBeUsed(item)) return 0;
            if (old != null && old.State == ItemState.is_Cursed) return 0;
            return item.GetAttribute(ItemAttribute.ia_Defense) -
                (old == null ? 0 : old.GetAttribute(ItemAttribute.ia_Defense));
        }

        // Building.Refresh can change stock and the till while walking. Reconsider
        // the destination each turn. InventoryWindow offers the entire shop floor.
        private static Item FindStock(NWGameSpace game, Func<Item, int> score)
        {
            var hero = game.Player;
            var village = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Village, village.LandID);
            for (int turn = 0; turn <= 120; turn++) {
                FieldPlay.RequireControl(game);
                Assert.AreSame(village, hero.CurrentField);
                int best = 0, cost = int.MaxValue;
                Item choice = null;
                Building destination = null;
                for (int i = 0; i < village.Items.Count; i++) {
                    var item = village.Items[i];
                    int gain = score(item);
                    if (gain <= 0 || gain < best || item.State != ItemState.is_Normal) continue;
                    var shop = village.FindBuilding(item.PosX, item.PosY);
                    var seller = shop == null ? null : shop.Holder as NWCreature;
                    if (seller == null || !seller.IsTrader || hero.IsEnemy(seller)) continue;
                    int price = item.GetTradePrice(hero, seller);
                    if (price > hero.Money || (gain == best && price >= cost) || !hero.CanTake(item, true)) continue;
                    choice = item;
                    destination = shop;
                    best = gain;
                    cost = price;
                }
                Assert.IsNotNull(choice, "No affordable upgrade on turn " + hero.Turn);
                if (destination.Area.Contains(hero.PosX, hero.PosY)) return choice;
                if (turn == 120) break;
                FieldPlay.StepToShop(game, destination);
            }
            throw new InvalidOperationException("Could not enter shop within 120 turns");
        }

        private static void Pay(Player hero, Item item)
        {
            var field = hero.CurrentField;
            var shop = field.FindBuilding(hero.PosX, hero.PosY);
            var seller = (NWCreature)shop.Holder;
            Assert.IsTrue(seller.IsTrader);
            Assert.AreSame(shop, seller.FindHouse());
            Assert.IsTrue(shop.Area.Contains(item.PosX, item.PosY));
            Assert.GreaterOrEqual(field.Items.IndexOf(item), 0);
            item.Identified = true;
            int price = item.GetTradePrice(hero, seller);
            int coins = hero.Money, till = seller.Money;
            Assert.Greater(price, 0);
            Assert.AreEqual(0, hero.GetDebt(seller.Name));
            Assert.IsTrue(hero.CanTake(item, true));
            Assert.IsTrue(hero.CanBuy(item, seller));
            hero.Buy(item, seller, true);
            Assert.AreEqual(-1, field.Items.IndexOf(item));
            Assert.AreSame(hero, item.Owner);
            Assert.GreaterOrEqual(hero.Items.IndexOf(item), 0);
            Assert.AreEqual(price, hero.GetDebt(seller.Name));
            Assert.AreEqual(coins, hero.Money);
            Assert.AreEqual(till, seller.Money);
            hero.PayDebt(seller);
            Assert.AreEqual(0, hero.GetDebt(seller.Name));
            Assert.AreEqual(coins - price, hero.Money);
            Assert.AreEqual(till + price, seller.Money);
            Console.WriteLine("Bought {0} x{1} for {2} at {3} on turn {4}, purse {5}, till {6}",
                item.Entry.Sign, item.Count, price, shop.ID, hero.Turn, hero.Money, seller.Money);
        }

        private static void Equip(NWGameSpace game, Item item, bool wear)
        {
            var hero = game.Player;
            FieldPlay.RequireControl(game);
            int turn = hero.Turn;
            Assert.AreEqual(!wear, item.InUse);
            if (wear) Assert.IsTrue(hero.CanBeUsed(item));
            game.DoPlayerAction(wear ? CreatureAction.caItemWear : CreatureAction.caItemRemove, item.UID);
            game.ProcessGameStep();
            FieldPlay.RequireSurvival(hero, turn);
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(wear, item.InUse);
        }

        public static Action<NWGameSpace> BuyArmor(NWGameSpace game)
        {
            var hero = game.Player;
            Item armor = FindStock(game, item => ArmorGain(hero, item));
            var part = armor.EquipmentKind;
            var old = hero.GetItemByEquipmentKind(part);
            int before = hero.ArmorClass, gain = ArmorGain(hero, armor);
            Assert.Greater(gain, 0);
            var seller = (NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder;
            int x = armor.PosX, y = armor.PosY;
            Pay(hero, armor);
            int till = seller.Money;
            string name = seller.Name, sign = armor.Entry.Sign;
            if (old != null) Equip(game, old, false);
            Equip(game, armor, true);
            Assert.AreEqual(before + gain, hero.ArmorClass);
            Console.WriteLine("Equipped {0} in {1}, armor {2} to {3}", sign, part, before, hero.ArmorClass);

            // Check the till before leaving the village and triggering a restock.
            string snapshot = PlayerSnapshot.Describe(hero);
            return loaded => {
                var player = loaded.Player;
                Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player), "After shopping");
                var merchant = (NWCreature)player.CurrentField.FindBuilding(player.PosX, player.PosY).Holder;
                Assert.AreEqual(name, merchant.Name);
                Assert.AreEqual(till, merchant.Money);
                Assert.AreEqual(0, player.GetDebt(name));
                var worn = player.GetItemByEquipmentKind(part);
                Assert.IsNotNull(worn);
                Assert.AreEqual(sign, worn.Entry.Sign);
                Assert.AreSame(player, worn.Owner);
                var slot = player.Body.GetOccupiedPart(worn);
                Assert.IsNotNull(slot);
                Assert.AreEqual((int)part, slot.Type);
                Assert.IsNull(player.CurrentField.FindItem(x, y), "Purchased tile after reload");
                Assert.AreEqual(before + gain, player.ArmorClass);
            };
        }
    }
}
