using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Integration
{
    // Opt-in delivery routes for generated starts. The original route knows
    // maps, traps, stock and monster inventories. Wand discovery skips Locate
    // and Gate in the caves. The no-wish routes buy Phasing and a GreyCloak.
    internal static class OdinRoute
    {
        private const int W = StaticData.FieldWidth, H = StaticData.FieldHeight;

        private static ExtPoint Point(int fx, int fy, int x, int y)
        {
            return new ExtPoint(fx * W + x, fy * H + y);
        }

        // A monster may take an item while the hero is still crossing the layer.
        // Reconsider all sources after every move, including the eventual drop.
        private static ExtPoint Locate(Player hero, string sign)
        {
            var layer = hero.CurrentField.Layer;
            var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
            int best = int.MaxValue;
            var goal = ExtPoint.Empty;
            Action<ExtPoint> consider = pos => {
                int distance = Math.Abs(here.X - pos.X) + Math.Abs(here.Y - pos.Y);
                if (distance >= best) return;
                best = distance;
                goal = pos;
            };
            for (int x = 0; x < layer.W; x++) {
                for (int y = 0; y < layer.H; y++) {
                    var field = layer.GetField(x, y);
                    for (int i = 0; i < field.Items.Count; i++) {
                        var item = field.Items[i];
                        if (item.Entry.Sign == sign) consider(field.GetLayerTileCoords(item.Location));
                    }
                    for (int i = 0; i < field.Creatures.Count; i++) {
                        var npc = field.Creatures[i];
                        if (npc != hero && npc.FindItem(sign) != null && field.IsValid(npc.PosX, npc.PosY))
                            consider(field.GetLayerTileCoords(npc.Location));
                    }
                }
            }
            Assert.AreNotEqual(int.MaxValue, best, "No source for " + sign);
            return goal;
        }

        private static ExtPoint Gate(Player hero, int type, int? targetLayer = null)
        {
            var layer = hero.CurrentField.Layer;
            for (int x = 0; x < layer.Width; x++)
                for (int y = 0; y < layer.Height; y++) {
                    var field = layer.GetField(x / W, y / H);
                    if (field.GetTile(x % W, y % H).ForeBase != type) continue;
                    var gate = field.FindGate(x % W, y % H);
                    if (gate != null && (!targetLayer.HasValue || gate.TargetLayer == targetLayer.Value)) return new ExtPoint(x, y);
                }
            throw new InvalidOperationException("Missing gate " + type);
        }

        internal static void Walk(Player hero, ExtPoint goal, string loot = null, bool protect = false,
            Func<int, int, int> fallback = null, bool saveSpeed = false, bool askPassage = false)
        {
            var layer = hero.CurrentField.Layer;
            for (int step = 0; step <= 600; step++) {
                Assert.AreSame(layer, hero.CurrentField.Layer);
                if (loot != null) goal = Locate(hero, loot);
                var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
                if (here.Equals(goal)) return;
                Assert.Less(step, 600, "Walk limit from " + here + " toward " + goal + " on turn " + hero.Turn);
                // Save protection for the exposed corridor beyond the arrival room.
                if (protect && step == 8) DrinkProtection(hero.Space);
                if (saveSpeed && Math.Max(Math.Abs(here.X - goal.X), Math.Abs(here.Y - goal.Y)) <= 4) {
                    DrinkCarriedPotion(hero.Space, "Potion_Speed", optional: true);
                    saveSpeed = false;
                }
                int dir = StepTowards(hero, goal, fallback, askPassage);
                if (dir == Directions.DtPlace) return;
                // The Temple guardians can block an entire corridor.
                if (dir == Directions.DtNone) Assert.Less(step, 150, "No path from " + here + " toward " + goal);
                Act(hero.Space, dir == Directions.DtNone ? CreatureAction.caWait : CreatureAction.caMove, dir);
            }
        }

        private static int StepTowards(Player hero, ExtPoint goal, Func<int, int, int> fallback = null,
            bool askPassage = false)
        {
            var layer = hero.CurrentField.Layer;
            var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
            var moves = hero.Movements;
            int unused;
            Func<int, int, int, int, bool> canStep = (fromX, fromY, x, y) => {
                var f = layer.GetField(x / W, y / H);
                int tx = x % W, ty = y % H;
                var tile = f.GetTile(tx, ty);
                if (tile.BackBase == PlaceID.pid_Space || tile.ForeBase == PlaceID.pid_Vortex ||
                    tile.ForeBase == PlaceID.pid_VortexStrange || f.IsTrap(tx, ty)) return false;
                var npc = (NWCreature)f.FindCreature(tx, ty);
                // MoveTo requests passage across an edge, even from enemies.
                // Plants never yield. Approach them from their own field.
                if (npc != null && (fromX / W != x / W || fromY / H != y / H) &&
                    npc.Entry.Flags.Contains(CreatureFlags.esPlant)) return false;
                // While invisible, try to slip past an adjacent archmage
                // instead of spending repeated turns attacking it.
                if (npc != null && f == hero.CurrentField && f.LandID == GlobalVars.Land_DeepCaves &&
                    npc.Entry.Sign == "Archmage" && hero.IsNear(npc.Location) &&
                    hero.Effects.FindEffectByID(EffectID.eid_Invisibility) != null) return false;
                return f.IsValidMove(tx, ty, moves) && (npc == null || hero.IsEnemy(npc) ||
                    (askPassage && f.LandID == GlobalVars.Land_Village));
            };
            int dir = FieldPlay.Search(here, layer.Width, layer.Height, FieldPlay.Order, canStep,
                (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out unused);
            if (dir == Directions.DtNone && fallback != null) {
                dir = FieldPlay.Search(here, layer.Width, layer.Height, FieldPlay.Order, canStep, fallback, out unused);
            }
            return dir;
        }

        private static Item Recover(Player hero, string sign)
        {
            Walk(hero, ExtPoint.Empty, sign);
            var item = CollectAt(hero, sign, hero.PosX, hero.PosY);
            Console.WriteLine("Recovered {0} at {1} {2} on turn {3}, identified {4}, bonus {5}",
                sign, hero.Field, hero.Location, hero.Turn, item.Identified, item.Bonus);
            return item;
        }

        private static Item IdentifyWand(NWGameSpace game)
        {
            var hero = game.Player;
            var wand = Recover(hero, "Wand_Wishing");
            var scroll = Recover(hero, "Scroll_Identification");
            FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Identify, wand);
            Assert.IsTrue(wand.Identified);
            Console.WriteLine("Identified the wishing wand on turn " + hero.Turn);
            Assert.IsNotNull(hero.Memory.Find("Wand_Wishing"));
            Assert.GreaterOrEqual(wand.Bonus, 3, "Need three wishes");
            Wish(hero, wand, "ring of invisibility", true);
            return wand;
        }

        private static void ToTemple(NWGameSpace game, int discoverySlot)
        {
            var hero = game.Player;
            bool discover = discoverySlot != 0;
            var wand = discover ? CaveScout.DiscoverWish(game) : IdentifyWand(game);
            if (discover) game.SaveGame(discoverySlot);
            Assert.GreaterOrEqual(wand.Bonus, 2, "Need two more wishes after Invisibility");
            VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
            // Keep two charges for the crossing. Spend a spare on preventing
            // new infections instead of replacing the starting cure later.
            if (discover && wand.Bonus >= 3 && hero.GetAbility(AbilityID.Resist_Poison) == 0 &&
                hero.Effects.FindEffectByID(EffectID.eid_Lycanthropy) == null) {
                Wish(hero, wand, "ring of immunity", true);
                var ring = hero.FindItem("Ring_Immunity");
                Assert.IsNotNull(ring);
                VillageShop.Equip(game, ring, true);
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.IsFalse(hero.HasAffect(EffectID.eid_Lycanthropy));
                Console.WriteLine("Wearing Immunity on turn {0}, {1} charges left", hero.Turn, wand.Bonus);
            }
            Wish(hero, wand, "potion of invulnerability", true);
            Wish(hero, wand, "potion of phasing", true);
            if (discover) {
                CaveScout.ScoutForSpear(game, discoverySlot + 1, forDelivery: true);
                return;
            }
            Walk(hero, Gate(hero, PlaceID.pid_StairsDown));
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);
            Walk(hero, Gate(hero, PlaceID.pid_HoleDown), protect: true);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            CaveScout.RetrieveSpear(game, climbBack: false);
        }

        internal static bool EatIfHungry(NWGameSpace game, int threshold)
        {
            var hero = game.Player;
            int rations = CountItems(hero, "FoodRation"), food = hero.Satiety;
            if (food < threshold && rations > 0) {
                Act(game, CreatureAction.caItemUse, hero.FindItem("FoodRation").UID);
                Assert.AreEqual(rations - 1, CountItems(hero, "FoodRation"));
                Assert.Greater(hero.Satiety, food);
                Console.WriteLine("Ate on turn {0}, satiety {1} to {2}", hero.Turn, food, hero.Satiety);
                return true;
            }
            return false;
        }

        private static void ToBazaar(NWGameSpace game, bool useWishes = true, bool allowLongCrossing = false)
        {
            var hero = game.Player;
            if (hero.Effects.FindEffectByID(EffectID.eid_Fever) != null) {
                if (hero.FindItem("Potion_Curing") == null) {
                    Assert.IsTrue(useWishes, "No carried cure for fever before leaving the Temple");
                    var wand = hero.FindItem("Wand_Wishing");
                    Assert.IsNotNull(wand, "Lost the wand before replacing the cure");
                    Assert.Greater(wand.Bonus, 0, "No wish left to replace the cure");
                    Wish(hero, wand, "potion of curing", true);
                    Assert.AreEqual(1, CountItems(hero, "Potion_Curing"));
                    Console.WriteLine("Wished for another cure on turn {0}, charges {1}", hero.Turn, wand.Bonus);
                }
                int cures = CountItems(hero, "Potion_Curing"), bottles = CountItems(hero, "Vial");
                Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
                Assert.AreEqual(cures - 1, CountItems(hero, "Potion_Curing"));
                Assert.AreEqual(bottles + 1, CountItems(hero, "Vial"));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Fever));
                Console.WriteLine("Cured fever on turn " + hero.Turn);
            }
            EatIfHungry(game, 450);
            CaveScout.ApproachEastWall(game, allowLongCrossing);
            int doses = CountItems(hero, "Potion_Phasing"), vials = CountItems(hero, "Vial");
            Assert.Greater(doses, 0);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Phasing").UID);
            Assert.AreEqual(doses - 1, CountItems(hero, "Potion_Phasing"));
            Assert.AreEqual(vials + 1, CountItems(hero, "Vial"));
            var phase = hero.Effects.FindEffectByID(EffectID.eid_Phase);
            Assert.IsNotNull(phase);
            Console.WriteLine("Phasing east from {0} on turn {1}, duration {2}", hero.Location, hero.Turn, phase.Duration);
            while (hero.CurrentField.LandID == GlobalVars.Land_Temple) {
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase), "Phasing expired in the Temple");
                Act(game, CreatureAction.caMove, Directions.DtEast);
            }
            Assert.AreEqual(GlobalVars.Land_Bazaar, hero.CurrentField.LandID);
            Console.WriteLine("Entered the Bazaar at {0} on turn {1}", hero.Location, hero.Turn);
            Walk(hero, Point(2, 2, 8, 6));
        }

        private static Item Buy(Player hero, string sign)
        {
            var field = hero.CurrentField;
            var shop = field.FindBuilding(hero.PosX, hero.PosY);
            for (int i = 0; i < field.Items.Count; i++) {
                var item = field.Items[i];
                if (item.Entry.Sign != sign || !shop.Area.Contains(item.PosX, item.PosY)) continue;
                VillageShop.Pay(hero, item);
                return item;
            }
            throw new InvalidOperationException("Shop lacks " + sign);
        }

        private static void SellSoulRing(NWGameSpace game)
        {
            var hero = game.Player;
            // Selling the starting ring gives up the Thokk route with that ring.
            var ring = hero.FindItem("Ring_SoulTrapping");
            Assert.IsNotNull(ring, "Lost the starting soul-trapping ring");
            if (ring.InUse) VillageShop.Equip(game, ring, false);
            var field = hero.CurrentField;
            var seller = (NWCreature)field.FindBuilding(hero.PosX, hero.PosY).Holder;
            Assert.IsTrue(ring.Ware && seller.CanBuy(ring, hero));
            int quantity = CountItems(hero, ring.Entry.Sign) - ring.Count;
            int price = ring.GetTradePrice(seller, hero), purse = hero.Money, till = seller.Money;
            seller.Buy(ring, hero, true);
            Assert.AreSame(field, ring.Owner);
            Assert.AreEqual(purse + price, hero.Money);
            Assert.AreEqual(till - price, seller.Money);
            Assert.AreEqual(quantity, CountItems(hero, ring.Entry.Sign));
            Console.WriteLine("Sold the soul-trapping ring for {0} on turn {1}", price, hero.Turn);
        }

        private static void ToMidgard(NWGameSpace game, bool useWishes = true, bool viaRiver = false)
        {
            var hero = game.Player;
            if (useWishes) SellSoulRing(game);
            var ashes = Buy(hero, "Ring_Ashes");
            Buy(hero, "Ring_Relocation");
            VillageShop.Equip(game, ashes, true);
            Walk(hero, Point(2, 2, 8, 11));
            var travel = Buy(hero, "Scroll_Traveling");
            var bless = Buy(hero, "Scroll_Blessing");
            if (useWishes) {
                var recharge = Buy(hero, "Scroll_Recharging");
                var wand = hero.FindItem("Wand_Wishing");
                int charges = wand.Bonus;
                FieldPlay.UseScrollOn(game, recharge, EffectID.eid_Recharging, wand);
                Assert.AreEqual(charges + 1, wand.Bonus);
                Wish(hero, wand, "potion of invulnerability", true);
            }
            FieldPlay.UseScrollOn(game, bless, EffectID.eid_Blessing, travel);
            Assert.AreEqual(ItemState.is_Blessed, travel.State);
            // Selected timing for the blue disk experiment. It can also
            // deposit the player in Slaeter Sea instead of the river.
            if (viaRiver) Act(game, CreatureAction.caWait, 0);
            Act(game, CreatureAction.caItemUse, travel.UID);
            int[] order = { Directions.DtNorth, Directions.DtEast, Directions.DtSouth, Directions.DtWest,
                Directions.DtNorthWest, Directions.DtNorthEast, Directions.DtSouthWest, Directions.DtSouthEast };
            FieldPlay.CrossDisks(game, order, tile => viaRiver
                ? tile == PlaceID.pid_cr_b || tile == PlaceID.pid_cr_ba
                : tile == PlaceID.pid_cr_k);
            Assert.AreEqual(viaRiver ? GlobalVars.Land_VidRiver : GlobalVars.Land_Nidavellir,
                hero.CurrentField.LandID);
            Console.WriteLine("Entered {0} at {1} {2} on turn {3}", hero.CurrentField.LandEntry.Sign,
                hero.Field, hero.Location, hero.Turn);
        }

        private static void Relocate(Player hero, Func<bool> reachedBank)
        {
            Assert.AreEqual(GlobalVars.Land_VidRiver, hero.CurrentField.LandID);
            var field = hero.CurrentField;
            var ring = hero.FindItem("Ring_Relocation");
            VillageShop.Equip(hero.Space, ring, true);
            for (int i = 0; !reachedBank(); i++) {
                Assert.Less(i, 350, "Relocation limit");
                Act(hero.Space, CreatureAction.caWait, 0);
            }
            VillageShop.Equip(hero.Space, ring, false);
            Assert.AreSame(field, hero.CurrentField);
            Console.WriteLine("Relocated to {0} {1} on turn {2}", hero.Field, hero.Location, hero.Turn);
        }

        private static void Deliver(NWGameSpace game, bool useProtection = true, bool conserveFood = false)
        {
            var hero = game.Player;
            Walk(hero, Point(3, 7, 42, 1));
            // Two 350-wait budgets can take us below 150 satiety.
            // With little food, walk from the western half of the first
            // bank instead of waiting for its corner. On the second bank
            // aim closer to Bifrost to avoid the long inland detour.
            bool shortOnFood = conserveFood && hero.Satiety < 850;
            Relocate(hero, () => hero.PosX <= (shortOnFood ? W / 2 : 7) && hero.PosY <= 2);
            // The long walk to the second crossing can outlast the remaining food.
            EatIfHungry(game, 300);
            Walk(hero, Point(2, 7, 74, 1));
            Relocate(hero, () => hero.PosX <= (shortOnFood ? 14 : 24) && hero.PosY <= 3);
            if (useProtection) DrinkProtection(game);
            FinishDelivery(game);
        }

        private static void FinishDelivery(NWGameSpace game, bool viaRiver = false)
        {
            var hero = game.Player;
            var bridge = Point(1, 6, 46, 1);
            if (viaRiver) {
                // The blue exit can land on either bank. Only spend turns
                // on Relocation when there is no walking path to Bifrost.
                Func<bool> connected = () => StepTowards(hero, bridge) != Directions.DtNone;
                if (!connected()) Relocate(hero, connected);
            }
            Walk(hero, bridge);
            CheckSpear(game, false);
            int crossing = hero.Turn;
            Act(game, CreatureAction.caMove, Directions.DtNorth);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.AreEqual(GlobalVars.Land_Valhalla, hero.CurrentField.LandID);
            // Odin can take the spear on the arrival turn itself.
            var god = game.FindCreature(GlobalVars.cid_Odin);
            FieldPlay.Approach(game, god, 250, () => hero.FindItem("Gungnir") == null, allowOccupied: true);
            if (hero.FindItem("Gungnir") != null) Act(game, CreatureAction.caWait, 0);
            CheckSpear(game, true);
            Console.WriteLine("Crossed to Valhalla on turn {0}, delivered on turn {1}", crossing + 1, hero.Turn);
        }

        private static void CheckSpear(NWGameSpace game, bool delivered)
        {
            var hero = game.Player;
            var god = game.FindCreature(GlobalVars.cid_Odin);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(CreatureState.Alive, god.State);
            Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            var stage = delivered ? QuestItemState.Completed : QuestItemState.Founded;
            var quest = QuestValidationTests.RequireQuest(game, GlobalVars.iid_Gungnir);
            Assert.AreEqual(GlobalVars.cid_Odin, quest.DeityID);
            Assert.AreEqual(stage, quest.Stage);
            Assert.AreEqual(delivered, quest.IsComplete);
            Assert.AreEqual(delivered, game.BifrostCollapsed);
            Assert.AreEqual(stage, game.CheckQuestItem(GlobalVars.iid_Gungnir, GlobalVars.cid_Odin));
            Assert.AreEqual(delivered ? 0 : 1, CountItems(hero, "Gungnir"));
            Assert.AreEqual(delivered ? 1 : 0, CountItems(god, "Gungnir"));
            NWCreature owner = delivered ? god : hero;
            Assert.AreSame(owner, owner.FindItem("Gungnir").Owner);
        }

        private static void Replay(int start, int end, Action<NWGameSpace> play, bool delivered = false)
        {
            using (new SeededEngine(69)) {
                string snapshot;
                int food, charges, resistance;
                using (var game = TravelTests.Load(start)) {
                    play(game);
                    CheckSpear(game, delivered);
                    snapshot = PlayerSnapshot.Describe(game.Player);
                    food = game.Player.Satiety;
                    resistance = game.Player.GetAbility(AbilityID.Resist_Poison);
                    var wand = game.Player.FindItem("Wand_Wishing");
                    Assert.IsNotNull(wand, "Lost the wishing wand");
                    charges = wand.Bonus;
                    game.SaveGame(end);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load(end)) {
                    CheckSpear(game, delivered);
                    var hero = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(hero));
                    Assert.AreEqual(food, hero.Satiety);
                    Assert.AreEqual(resistance, hero.GetAbility(AbilityID.Resist_Poison));
                    Assert.IsNotNull(hero.Memory.Find("Wand_Wishing"));
                    var wand = hero.FindItem("Wand_Wishing");
                    Assert.IsNotNull(wand);
                    Assert.IsTrue(wand.Identified);
                    Assert.AreEqual(charges, wand.Bonus);
                    Console.WriteLine("Wishing reloaded with {0} charges", charges);
                    Console.WriteLine("Gungnir held by {0} in slot {1} on turn {2}, HP {3}, satiety {4}, purse {5}",
                        delivered ? "Odin" : hero.Entry.Sign, end, hero.Turn, hero.HPCur, hero.Satiety, hero.Money);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void DrinkCarriedPotion(NWGameSpace game, string sign, bool optional = false)
        {
            var hero = game.Player;
            var potion = hero.FindItem(sign);
            if (optional && potion == null) return;
            Assert.IsNotNull(potion, "Missing carried " + sign);
            int doses = CountItems(hero, sign), vials = CountItems(hero, "Vial");
            Act(game, CreatureAction.caItemUse, potion.UID);
            Assert.AreEqual(doses - 1, CountItems(hero, sign));
            Assert.AreEqual(vials + 1, CountItems(hero, "Vial"));
            Console.WriteLine("Drank {0} on turn {1}, HP {2}", sign, hero.Turn, hero.HPCur);
        }

        private static void RequireCloak(Player hero)
        {
            var cloak = hero.FindItem("GreyCloak");
            Assert.IsNotNull(cloak, "Lost the purchased GreyCloak");
            Assert.IsTrue(cloak.InUse);
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Invisibility));
        }

        private static void BuyVillageCloak(NWGameSpace game)
        {
            var hero = game.Player;
            bool fromForest = hero.LayerID == GlobalVars.Layer_Midgard;
            if (fromForest) {
                TravelTests.EquipDemonBane(game);
            } else {
                Walk(hero, Gate(hero, PlaceID.pid_StairsUp, GlobalVars.Layer_Midgard));
                Act(game, CreatureAction.caMove, Directions.DtZenith);
            }
            Assert.AreEqual(GlobalVars.Layer_Midgard, hero.LayerID);
            // Approach the shops before waiting for stock. A generated
            // building can obstruct the usual square.
            var village = game.GetField(hero.LayerID, 2, 2);
            var square = village.FindVillage().Area;
            Walk(hero, Point(2, 2, 35, 9), askPassage: fromForest, fallback: (x, y) =>
                x / W == village.Coords.X && y / H == village.Coords.Y &&
                square.Contains(x % W, y % H) && village.FindBuilding(x % W, y % H) == null ? 0 : -1);
            // Armor can leave too little cash for the cloak. Sell the ring
            // early only if needed, then recheck stock after any removal turn.
            var ring = hero.FindItem("Ring_SoulTrapping");
            Assert.IsNotNull(ring, "Lost the starting soul-trapping ring");
            var cloak = VillageShop.FindSupply(game, "GreyCloak", 480, ring);
            var seller = village.FindBuilding(hero.PosX, hero.PosY).Holder;
            if (cloak.GetTradePrice(hero, seller) > hero.Money) {
                SellSoulRing(game);
                cloak = VillageShop.FindSupply(game, "GreyCloak", 180);
            }
            VillageShop.Pay(hero, cloak);
            VillageShop.Equip(game, cloak, true);
            RequireCloak(hero);
        }

        private static void ReachTempleWithSupplies(NWGameSpace game, bool saveSpeed, bool delayCuring)
        {
            var hero = game.Player;
            RequireCloak(hero);
            Assert.Greater(CountItems(hero, "Potion_Phasing"), 0);
            if (delayCuring && hero.Effects.FindEffectByID(EffectID.eid_Fever) == null) {
                Assert.IsNotNull(hero.FindItem("Potion_Curing"), "Missing starting cure");
                Console.WriteLine("Kept Curing before the cave crossing on turn " + hero.Turn);
                // Keep the one-turn setup action when comparing both policies.
                Act(game, CreatureAction.caWait, 0);
            } else {
                DrinkCarriedPotion(game, "Potion_Curing");
            }
            DrinkCarriedPotion(game, "Potion_Constitution", optional: true);
            // The Viking asks villagers to yield on both shop journeys.
            Walk(hero, Gate(hero, PlaceID.pid_StairsDown, GlobalVars.Layer_Svartalfheim1),
                askPassage: hero.Entry.Sign == "Viking");
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            Walk(hero, Gate(hero, PlaceID.pid_StairsDown, GlobalVars.Layer_Svartalfheim2));
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);
            if (!saveSpeed) DrinkCarriedPotion(game, "Potion_Speed");
            Walk(hero, Gate(hero, PlaceID.pid_HoleDown, GlobalVars.Layer_Svartalfheim3), saveSpeed: saveSpeed);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_Temple, hero.CurrentField.LandID);
        }

        private static void ReplayWithoutWishes(int start, int end, string leg, Action<NWGameSpace> play,
            QuestItemState stage = QuestItemState.None)
        {
            Action<NWGameSpace> check = game => {
                var hero = game.Player;
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
                RequireCloak(hero);
                if (stage == QuestItemState.None)
                    Assert.AreEqual(stage, game.CheckQuestItem(GlobalVars.iid_Gungnir, GlobalVars.cid_Odin));
                else
                    CheckSpear(game, stage == QuestItemState.Completed);
            };

            Console.WriteLine("Starting {0} from slot {1}", leg, start);
            string snapshot;
            int satiety;
            using (new SeededEngine(69))
            using (var game = TravelTests.Load(start)) {
                play(game);
                check(game);
                snapshot = PlayerSnapshot.Describe(game.Player);
                satiety = game.Player.Satiety;
                game.SaveGame(end);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }

            using (new SeededEngine(69))
            using (var game = TravelTests.Load(end)) {
                var hero = game.Player;
                check(game);
                Assert.AreEqual(snapshot, PlayerSnapshot.Describe(hero));
                Assert.AreEqual(satiety, hero.Satiety);
                Console.WriteLine("{0} reloaded slot {1}, {2} {3} {4}, turn {5}, HP {6}, satiety {7}, purse {8}, Gungnir {9}",
                    leg, end, hero.CurrentField.LandEntry.Sign, hero.Field, hero.Location, hero.Turn,
                    hero.HPCur, hero.Satiety, hero.Money, stage);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static bool TryIdentifyCarriedPhasing(NWGameSpace game)
        {
            var hero = game.Player;
            var potion = hero.FindItem("Potion_Phasing");
            if (potion == null || potion.State != ItemState.is_Normal) return false;
            if (!potion.Identified) {
                var scroll = hero.FindItem("Scroll_Identification");
                if (scroll == null || scroll.State != ItemState.is_Normal) return false;
                FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Identify, potion);
                Assert.IsTrue(potion.Identified);
                Assert.IsNotNull(hero.Memory.Find("Potion_Phasing"));
            }
            Console.WriteLine("Carried {0} confirmed on turn {1}", potion.GetName(false), hero.Turn);
            return true;
        }

        internal static void RunWithoutWishes(int start, int first, bool observeCaptives, bool viaRiver = false)
        {
            bool delayCuring = Environment.GetEnvironmentVariable("NWR_DELAY_CURING") == "1";
            ReplayWithoutWishes(start, first, "Village cloak", BuyVillageCloak);
            ReplayWithoutWishes(first, first + 1, "Village Phasing", game => {
                if (game.Player.FindItem("Ring_SoulTrapping") != null) SellSoulRing(game);
                if (viaRiver && TryIdentifyCarriedPhasing(game)) return;
                VillageShop.Pay(game.Player, VillageShop.FindSupply(game, "Potion_Phasing", 475));
            });
            ReplayWithoutWishes(first + 1, first + 2, "Temple entrance", game =>
                ReachTempleWithSupplies(game, saveSpeed: observeCaptives && !viaRiver, delayCuring: delayCuring));
            ReplayWithoutWishes(first + 2, first + 4, "Bazaar", game => {
                if (delayCuring && game.Player.FindItem("Potion_Curing") != null) {
                    var fever = game.Player.Effects.FindEffectByID(EffectID.eid_Fever);
                    if (fever != null) {
                        Console.WriteLine("Fever duration at the Temple: " + fever.Duration);
                        DrinkCarriedPotion(game, "Potion_Curing");
                        Assert.IsNull(game.Player.Effects.FindEffectByID(EffectID.eid_Fever));
                    }
                }
                CaveScout.RetrieveSpear(game, climbBack: false, observeCaptives: observeCaptives);
                CheckSpear(game, false);
                game.SaveGame(first + 3);
                ToBazaar(game, useWishes: false, allowLongCrossing: observeCaptives);
            }, QuestItemState.Founded);
            ReplayWithoutWishes(first + 4, first + 6, "Odin delivery", game => {
                if (observeCaptives) EatIfHungry(game, 650);
                ToMidgard(game, useWishes: false, viaRiver: viaRiver);
                game.SaveGame(first + 5);
                if (viaRiver) FinishDelivery(game, viaRiver: true);
                else Deliver(game, useProtection: false, conserveFood: observeCaptives);
            }, QuestItemState.Completed);
        }

        internal static void Run(int pickup, int first, bool discover = false)
        {
            Replay(pickup, first, game => ToTemple(game, discover ? first + 4 : 0));
            Replay(first, first + 1, game => ToBazaar(game));
            Replay(first + 1, first + 3, game => {
                ToMidgard(game);
                // Keep the same random stream from the Bazaar to the delivery.
                game.SaveGame(first + 2);
                Deliver(game);
            }, delivered: true);
        }
    }
}
