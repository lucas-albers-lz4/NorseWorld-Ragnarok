using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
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
        private static Item FindStock(NWGameSpace game, string goal, Func<Item, int> score,
            int reserve = 0, bool optional = false, int limit = 180, Item tradeIn = null)
        {
            var hero = game.Player;
            var village = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Village, village.LandID);
            for (int turn = 0; turn <= limit; turn++) {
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
                    int budget = hero.Money - reserve;
                    if (price > budget && tradeIn != null && tradeIn.Ware && seller.CanBuy(tradeIn, hero))
                        budget += tradeIn.GetTradePrice(seller, hero);
                    if (price > budget || (gain == best && price >= cost) || !hero.CanTake(item, true)) continue;
                    choice = item;
                    destination = shop;
                    best = gain;
                    cost = price;
                }
                if (choice != null && destination.Area.Contains(hero.PosX, hero.PosY)) return choice;
                if (optional && choice == null) return null;
                if (turn == limit) break;
                // Stock can disappear en route. Wait outside for the next refresh.
                FieldPlay.StepToShop(game, destination, turn > 40);
            }
            throw new InvalidOperationException("Could not reach affordable " + goal + " within " + limit + " actions");
        }

        internal static Item FindSupply(NWGameSpace game, string sign, int limit, Item tradeIn = null)
        {
            return FindStock(game, sign, stock => stock.Entry.Sign == sign ? 1 : 0, limit: limit, tradeIn: tradeIn);
        }

        internal static void Pay(Player hero, Item item, Item mergeInto = null)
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
            // ItemsList.Add disposes an incoming stack after combining it.
            // Keep identity checks for purchases expected to occupy a new slot.
            var sign = item.Entry.Sign;
            int count = item.Count;
            int previous = mergeInto?.Count ?? 0;
            if (mergeInto != null) {
                Assert.GreaterOrEqual(hero.Items.IndexOf(mergeInto), 0);
                Assert.AreEqual(sign, mergeInto.Entry.Sign);
                Assert.AreEqual(item.Bonus, mergeInto.Bonus);
            }
            hero.Buy(item, seller, true);
            Assert.AreEqual(-1, field.Items.IndexOf(item));
            var carried = mergeInto ?? item;
            Assert.AreSame(hero, carried.Owner);
            Assert.GreaterOrEqual(hero.Items.IndexOf(carried), 0);
            Assert.AreEqual(previous + count, (int)carried.Count);
            if (mergeInto != null) Assert.AreEqual(-1, hero.Items.IndexOf(item));
            Assert.AreEqual(price, hero.GetDebt(seller.Name));
            Assert.AreEqual(coins, hero.Money);
            Assert.AreEqual(till, seller.Money);
            hero.PayDebt(seller);
            Assert.AreEqual(0, hero.GetDebt(seller.Name));
            Assert.AreEqual(coins - price, hero.Money);
            Assert.AreEqual(till + price, seller.Money);
            Console.WriteLine("Bought {0} x{1} for {2} at {3} on turn {4}, purse {5}, till {6}",
                sign, count, price, shop.ID, hero.Turn, hero.Money, seller.Money);
        }

        internal static void Equip(NWGameSpace game, Item item, bool wear)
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

        // Budget for the normal village price of a bow and a stack of 24.
        // Actual quantities and prices are checked again at each sale.
        private const int BowBudget = 180;
        private const int ArrowBudget = 230;

        public static bool NeedsBow(NWGameSpace game)
        {
            var elder = game.FindCreature(GlobalVars.cid_Oldman);
            int id = game.FindDataEntry("WeirdFume").GUID;
            var fume = elder.CurrentField.Creatures.FindByCLSID(id) as NWCreature;
            return fume != null && game.Player.ToHit <= 2 * fume.ArmorClass;
        }

        private static bool CanUseFire(Player hero)
        {
            var wand = hero.FindItem("Wand_Fire");
            if (hero.FindItem("LongBow") != null || wand == null) return false;
            if (wand.Bonus > 0) return true;
            var scroll = hero.FindItem("Scroll_Recharging");
            return wand.Bonus == 0 && scroll != null && scroll.State == ItemState.is_Normal;
        }

        public static void PrepareForFume(NWGameSpace game)
        {
            var hero = game.Player;
            if (CanUseFire(hero)) {
                // The wand needs no free hand. Spend any remaining shield budget on defense.
                if (hero.Money >= 300) BuyArmor(game, false, optional: true);
                var ring = hero.FindItem("Ring_Agility");
                if (ring != null && !ring.InUse && hero.CanBeUsed(ring)) Equip(game, ring, true);
                var wand = hero.FindItem("Wand_Fire");
                if (wand.Bonus == 0) {
                    FieldPlay.UseScrollOn(game, hero.FindItem("Scroll_Recharging"), EffectID.eid_Recharging, wand);
                }
                Assert.Greater(wand.Bonus, 0);
                Console.WriteLine("Starting fire wand ready with {0} charges on turn {1}, armor {2}",
                    wand.Bonus, hero.Turn, hero.ArmorClass);
                return;
            }
            bool buyBow = hero.FindItem("LongBow") == null;
            if (hero.FindItem("Arrow") == null) {
                // Skip single spent arrows that landed in the shop. A low-skill
                // archer may need many attempts even at point-blank range.
                // Allow a restock beyond the usual 180-action shopping budget.
                Item arrows = FindStock(game, "arrows",
                    item => item.Entry.Sign == "Arrow" && item.Count >= 12 ? item.Count : 0,
                    buyBow ? BowBudget : 0, limit: 400);
                Pay(hero, arrows);
            }
            if (buyBow) {
                Item bow = FindStock(game, "longbow", item => item.Entry.Sign == "LongBow" ? 1 : 0);
                Pay(hero, bow);
            }
        }

        private static void EnchantArmor(NWGameSpace game, Item scroll, Item armor)
        {
            var hero = game.Player;
            int before = hero.ArmorClass, bonus = armor.Bonus;
            FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Enchantment, armor);
            Assert.Greater(armor.Bonus, bonus);
            Assert.AreEqual(before + armor.Bonus - bonus, hero.ArmorClass);
            Console.WriteLine("Enchanted worn {0} with starting scroll, armor now {1}", armor.Entry.Sign, hero.ArmorClass);
        }

        // Arrows and corpses can land on the purchase tile during an equip turn.
        private static int StockAt(NWField field, int x, int y, string sign)
        {
            int count = 0;
            for (int i = 0; i < field.Items.Count; i++) {
                Item item = field.Items[i];
                if (item.PosX == x && item.PosY == y && item.Entry.Sign == sign) count += item.Count;
            }
            return count;
        }

        internal static Item FindArmor(NWGameSpace game, bool needBow, bool optional = false)
        {
            var hero = game.Player;
            var scroll = hero.FindItem("Scroll_Enchantment");
            if (CanUseFire(hero)) needBow = false;
            int reserve = 0;
            if (needBow && hero.FindItem("LongBow") == null) reserve += BowBudget;
            if (needBow && hero.FindItem("Arrow") == null) reserve += ArrowBudget;
            return FindStock(game, "armor", item => {
                int upgrade = ArmorGain(hero, item);
                // Only some armor kinds apply the enchantment bonus to defense.
                return upgrade > 0 && scroll != null && item.DefenceBonus ? upgrade + 5 : upgrade;
            }, reserve, optional);
        }

        public static Action<NWGameSpace> BuyArmor(NWGameSpace game, bool needBow, bool optional = false)
        {
            var hero = game.Player;
            var scroll = hero.FindItem("Scroll_Enchantment");
            Item armor = FindArmor(game, needBow, optional);
            if (armor == null) return null;
            var part = armor.EquipmentKind;
            var old = hero.GetItemByEquipmentKind(part);
            int before = hero.ArmorClass, gain = ArmorGain(hero, armor);
            Assert.Greater(gain, 0);
            var seller = (NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder;
            int x = armor.PosX, y = armor.PosY;
            string name = seller.Name, sign = armor.Entry.Sign;
            int remaining = StockAt(hero.CurrentField, x, y, sign) - armor.Count;
            Pay(hero, armor);
            Assert.AreEqual(remaining, StockAt(hero.CurrentField, x, y, sign));
            int till = seller.Money;
            if (old != null) Equip(game, old, false);
            Equip(game, armor, true);
            Assert.AreEqual(before + gain, hero.ArmorClass);
            Console.WriteLine("Equipped {0} in {1}, armor {2} to {3}", sign, part, before, hero.ArmorClass);

            if (scroll != null && armor.DefenceBonus) EnchantArmor(game, scroll, armor);
            int finalArmor = hero.ArmorClass;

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
                Assert.AreEqual(remaining, StockAt(player.CurrentField, x, y, sign), "Stock after reload");
                Assert.AreEqual(finalArmor, player.ArmorClass);
            };
        }
    }
}
