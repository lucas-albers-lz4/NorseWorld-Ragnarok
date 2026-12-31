using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class GreatCavesScrollTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static void BuySupplies(NWGameSpace game)
        {
            var hero = game.Player;
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Ring_Invisibility", 80));

            // The starting purse cannot also pay for Phasing. This branch
            // gives up the starting soul-trapping ring used for Thokk.
            var shop = hero.CurrentField.FindBuilding(hero.PosX, hero.PosY);
            var merchant = (NWCreature)shop.Holder;
            var ring = hero.FindItem("Ring_SoulTrapping");
            if (ring.InUse) VillageShop.Equip(game, ring, false);
            Assert.IsTrue(ring.Ware && merchant.CanBuy(ring, hero));
            int price = ring.GetTradePrice(merchant, hero), coins = hero.Money, till = merchant.Money;
            merchant.Buy(ring, hero, true);
            Assert.AreEqual(coins + price, hero.Money);
            Assert.AreEqual(till - price, merchant.Money);
            Assert.IsNull(hero.FindItem("Ring_SoulTrapping"));
            Console.WriteLine("Sold soul-trapping ring for " + price);
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Phasing", 475));
            VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
        }

        [Test]
        public void SoldSoulRing_AfterPhasingPurchaseCanBeBoughtBackWithExtraCoins()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var seed = new SeededEngine(2);
            using (var game = TravelTests.Load()) {
                BuySupplies(game);
                Assert.AreEqual(4080, game.Player.Money);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                int id = GlobalVars.iid_SoulTrapping_Ring;
                var ring = (Item)field.Items.FindByCLSID(id);
                Assert.IsNotNull(ring);
                var shop = field.FindBuilding(ring.PosX, ring.PosY);
                var seller = (NWCreature)shop.Holder;
                Assert.AreEqual(12000, ring.GetTradePrice(hero, seller));
                Assert.IsFalse(hero.CanBuy(ring, seller));
                // Isolate travel, payment and quest recovery from earning the shortfall.
                hero.AddMoney(7920);
                Assert.AreSame(ring, VillageShop.FindSupply(game, "Ring_SoulTrapping", 100));
                VillageShop.Pay(hero, ring);
                Assert.AreEqual(0, hero.Money);
                Assert.IsNull(field.Items.FindByCLSID(id));
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
                var ring = hero.FindItem("Ring_SoulTrapping");
                Assert.AreSame(hero, ring.Owner);
                Assert.AreEqual(0, ring.Bonus);
                VillageShop.Equip(game, ring, true);
                Assert.IsTrue(ring.InUse);
                // Stage a local death to verify the reacquired ring still captures Thokk.
                var thokk = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk);
                thokk.Death("", null);
                Assert.AreEqual(CreatureState.Dead, thokk.State);
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                VillageShop.Equip(game, ring, false);
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void PaidInvisibilityAndPhasing_DescendCollectReloadAndClimbWithEnchantment()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(2))
            using (var game = TravelTests.Load()) {
                BuySupplies(game);
                FetchScroll(game, walk: false);
            }
        }

        [Test]
        public void Blacksmith_FundsRoundTripWithoutSellingSoulRing()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(2))
            using (var game = TravelTests.Load()) {
                using (new SeededEngine(69)) game.SelectHero("Blacksmith", "Smith");
                var hero = game.Player;
                Assert.AreEqual(2000, hero.Money);
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Ring_Invisibility", 80));
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Phasing", 475));
                VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("FoodRation").UID);
                FetchScroll(game, walk: true);
                Assert.AreEqual(80, game.Player.Money);
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(game.Player, "Ring_SoulTrapping"));
                Assert.AreSame(game.Player, game.Player.FindItem("Ring_SoulTrapping").Owner);
            }
        }

        [Test]
        public void Blacksmith_BuysAndEnchantsAnvilWithoutSellingSoulRing()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(11))
            using (var game = TravelTests.Load()) {
                using (new SeededEngine(69)) game.SelectHero("Blacksmith", "Smith");
                var hero = game.Player;
                Assert.AreEqual(2000, hero.Money);
                // Slot 8 predates generated floor quantities. Apply Quick start's
                // GenCount repair to the three existing drops used for the route.
                RepairDrop(game, GlobalVars.Layer_Svartalfheim1, 1, 0, 12, 6, "Wand_Annihilation", 7);
                RepairDrop(game, GlobalVars.Layer_Svartalfheim1, 1, 2, 20, 3, "Wand_Fire", 14);
                RepairDrop(game, GlobalVars.Layer_Midgard, 2, 1, 64, 16, "StrangeHerb", 0);
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Anvil", 32));
                var soulRing = hero.FindItem("Ring_SoulTrapping");
                if (soulRing.InUse) VillageShop.Equip(game, soulRing, false);
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Phasing", 475));
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Ring_Invisibility", 180));
                VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
                // Selected departure timing. Leaving immediately or waiting twice
                // ran into a lethal swordsman on the way to the Great Caves.
                for (int i = 0; i < 3; i++) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                FetchScroll(game, walk: true);
                EitriRouteTests.ReadEnchantment(game);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                CheckSmithKit(hero);
                var anvil = hero.FindItem("PlatinumAnvil");
                soulRing = hero.FindItem("Ring_SoulTrapping");

                // Reuse the Viking's detour around swordsmen and archmages.
                // The scroll is carried home without rolling for Levitation.
                EitriRouteTests.WaitOutPhasing(game);
                EitriRouteTests.ClimbBackToForest(game);
                var village = game.GetField(GlobalVars.Layer_Midgard, 2, 2);
                OdinRoute.Walk(hero, village.GetLayerTileCoords(33, 11), askPassage: true);
                Assert.AreSame(village, hero.CurrentField);
                Assert.AreSame(anvil, hero.FindItem("PlatinumAnvil"));
                Assert.AreSame(soulRing, hero.FindItem("Ring_SoulTrapping"));
                Assert.IsNotNull(hero.FindItem("Scroll_Knowledge"));
                int turn = hero.Turn, hp = hero.HPCur;
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                Assert.AreEqual(turn, hero.Turn);
                Assert.AreEqual(hp, hero.HPCur);
                Assert.IsNotNull(hero.FindItem("Scroll_Knowledge"));
                CheckSmithKit(hero);
                Console.WriteLine("Smith returned on turn {0} with {1} HP, {2} satiety and {3} coins",
                    turn, hp, hero.Satiety, hero.Money);
                VillageShop.Equip(game, hero.FindItem("Ring_SoulTrapping"), true);
                Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                FundArmoryTrip(game);
            }
            CompleteArmoryTrip();
            DeliverSmithArm();
        }

        private static void RepairDrop(NWGameSpace game, int layer, int fx, int fy, int x, int y, string sign, int bonus)
        {
            var field = game.GetField(layer, fx, fy);
            var item = (Item)field.Items.FindByCLSID(game.FindDataEntry(sign).GUID);
            Assert.AreSame(field, item.Owner);
            Assert.AreEqual(new ExtPoint(x, y), item.Location);
            Assert.IsNull(field.FindBuilding(x, y));
            Assert.AreEqual(bonus, item.Bonus);
            Assert.AreEqual(0, item.Count);
            Assert.AreEqual(0, item.Price);
            item.GenCount();
            Assert.AreEqual(1, item.Count);
        }

        private static void CompleteArmoryTrip()
        {
            using var seed = new SeededEngine(79);
            var game = TravelTests.Load();
            var hero = game.Player;
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("FoodRation").UID);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(27, 16), askPassage: true);

            // The trade checkpoint replaces the game before the return trip.
            using var returned = EitriRouteTests.TradeAcrossMountain(game);
            hero = returned.Player;
            var village = returned.GetField(GlobalVars.Layer_Midgard, 2, 2);
            OdinRoute.Walk(hero, village.GetLayerTileCoords(33, 11), askPassage: true);
            int turn = hero.Turn;
            returned.SaveGame(Slot);
            returned.LoadGame(Slot);
            hero = returned.Player;
            FieldPlay.RequireControl(returned);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(turn, hero.Turn);
            Assert.Greater(hero.Satiety, 0);
            Assert.AreEqual(386, hero.Money);
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            Assert.IsNull(hero.FindItem("PlatinumAnvil"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "DwarvenArm"));
            Assert.AreSame(hero, hero.FindItem("DwarvenArm").Owner);
            EitriRouteTests.AssertArmQuest(returned, QuestItemState.Founded);
            foreach (string id in new[] { "Ring_SoulTrapping", "Ring_Invisibility" }) {
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, id));
                Assert.AreSame(hero, hero.FindItem(id).Owner);
                Assert.IsTrue(hero.FindItem(id).InUse);
            }
            Console.WriteLine("Smith brought the Arm home on turn {0} with {1} HP and {2} satiety",
                turn, hero.HPCur, hero.Satiety);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void DeliverSmithArm()
        {
            using var seed = new SeededEngine(80);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var village = hero.CurrentField;

            // Wait in the village through the hunger swoon before foraging.
            for (int i = 0; i < 11; i++) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            Assert.AreEqual(150, hero.Satiety);
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            for (int i = 0; i < 64 && game.TurnState != TurnState.Wait; i++)
                game.ProcessGameStep(delayForcedTurn: false);
            FieldPlay.RequireControl(game);
            var forest = game.GetField(hero.LayerID, 2, 1);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(64, 16), askPassage: true);
            var herb = QuestAcquisitionTests.CollectAt(hero, "StrangeHerb", 64, 16);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, herb.UID);
            Assert.AreEqual(Player.SatietyMax - 1, hero.Satiety);
            Assert.IsNull(hero.FindItem("StrangeHerb"));

            var stairs = game.GetField(hero.LayerID, 4, 4);
            OdinRoute.Walk(hero, stairs.GetLayerTileCoords(37, 2), askPassage: true);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            var cave = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2);
            Assert.AreSame(cave, hero.CurrentField);
            var wand = QuestAcquisitionTests.CollectAt(hero, "Wand_Fire", 20, 3);
            Assert.AreEqual(14, wand.Bonus);
            OdinRoute.Walk(hero, cave.GetLayerTileCoords(15, 13));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            OdinRoute.Walk(hero, village.GetLayerTileCoords(33, 11), askPassage: true);

            for (int i = 0; i < village.Features.Count; i++) {
                if (!(village.Features[i] is Building shop) || shop.ID != BuildingID.bid_AlchemistShop) continue;
                for (int step = 0; step < 90 && !shop.Area.Contains(hero.PosX, hero.PosY); step++)
                    FieldPlay.StepToShop(game, shop, true);
                break;
            }
            var counter = village.FindBuilding(hero.PosX, hero.PosY);
            Assert.AreEqual(BuildingID.bid_AlchemistShop, counter.ID);
            var merchant = (NWCreature)counter.Holder;
            Assert.AreEqual(386, hero.Money);
            foreach (var item in new[] { wand, hero.FindItem("Potion_Curing") }) {
                Assert.IsTrue(item.Ware && merchant.CanBuy(item, hero));
                int price = item.GetTradePrice(merchant, hero), coins = hero.Money, till = merchant.Money;
                merchant.Buy(item, hero, true);
                Assert.AreEqual(coins + price, hero.Money);
                Assert.AreEqual(till - price, merchant.Money);
                Assert.AreSame(village, item.Owner);
            }
            Assert.AreEqual(1630, hero.Money);
            var ashes = VillageShop.FindSupply(game, "Ring_Ashes", 450);
            VillageShop.Pay(hero, ashes);
            Assert.AreEqual(70, hero.Money);
            VillageShop.Equip(game, hero.FindItem("Ring_SoulTrapping"), false);
            EitriRouteTests.CrossToTyr(game, hero.FindItem("DwarvenArm"), ashes);
            int turn = hero.Turn;
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            Assert.AreEqual(turn, hero.Turn);
            EitriRouteTests.CheckDelivery(game);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsFalse(hero.FindItem("Ring_SoulTrapping").InUse);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Console.WriteLine("Smith delivered the Arm to Tyr on turn {0} with {1} HP and {2} satiety",
                turn, hero.HPCur, hero.Satiety);
        }

        private static void FundArmoryTrip(NWGameSpace game)
        {
            var hero = game.Player;
            var village = hero.CurrentField;
            var stairs = game.GetField(hero.LayerID, 4, 4);
            OdinRoute.Walk(hero, stairs.GetLayerTileCoords(37, 2), askPassage: true);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            var cave = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
            OdinRoute.Walk(hero, cave.GetLayerTileCoords(12, 6));
            var wand = QuestAcquisitionTests.CollectAt(hero, "Wand_Annihilation", 12, 6);
            Assert.AreEqual(1, wand.Count);
            Assert.AreEqual(7, wand.Bonus);
            Console.WriteLine("Smith collected Annihilation on turn " + hero.Turn);
            OdinRoute.Walk(hero, game.GetField(hero.LayerID, 1, 2).GetLayerTileCoords(15, 13));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            OdinRoute.Walk(hero, village.GetLayerTileCoords(33, 11), askPassage: true);
            Assert.AreSame(village, hero.CurrentField);
            Assert.AreEqual(68, hero.Money);

            // Shop inventory permits selling the recovered wand and spending
            // the proceeds immediately, without waiting for another restock.
            var dose = VillageShop.FindSupply(game, "Potion_Phasing", 475, wand);
            var merchant = (NWCreature)village.FindBuilding(hero.PosX, hero.PosY).Holder;
            Assert.IsTrue(wand.Ware && merchant.CanBuy(wand, hero));
            Assert.IsFalse(hero.CanBuy(dose, merchant));
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));
            int till = merchant.Money;
            Assert.AreEqual(2478, wand.GetTradePrice(merchant, hero));
            merchant.Buy(wand, hero, true);
            Assert.AreEqual(till - 2478, merchant.Money);
            Assert.AreSame(village, wand.Owner);
            Assert.AreEqual(2546, hero.Money);
            VillageShop.Pay(hero, dose);
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Phasing", 475));
            int turn = hero.Turn;
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(386, hero.Money);
            Assert.IsNull(hero.FindItem("Wand_Annihilation"));
            Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "PlatinumAnvil"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsTrue(hero.FindItem("Ring_SoulTrapping").InUse);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.IsNotNull(hero.FindItem("Scroll_Knowledge"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CheckSmithKit(Player hero)
        {
            Assert.AreEqual("Blacksmith", hero.Entry.Sign);
            Assert.AreEqual(68, hero.Money);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "PlatinumAnvil"));
            Assert.AreSame(hero, hero.FindItem("PlatinumAnvil").Owner);
            Assert.IsNull(hero.FindItem("Anvil"));
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            var ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreSame(hero, ring.Owner);
            Assert.IsFalse(ring.InUse);
            Assert.AreEqual(0, ring.Bonus);
        }

        private static void FetchScroll(NWGameSpace game, bool walk)
        {
            var hero = game.Player;
            var cave = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 0);
            var scroll = (Item)cave.Items.FindByCLSID(game.FindDataEntry("Scroll_Enchantment").GUID);
            Assert.AreEqual(new ExtPoint(61, 8), scroll.Location);
            Assert.AreEqual(ItemState.is_Normal, scroll.State);
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));

            if (walk) {
                EitriRouteTests.DescendToGreatCaves(game);
            } else {
                // Stage just the long transfer to the Deep Caves. Use the
                // existing stairs, rock, creatures and loose scroll from here.
                hero.TransferTo(GlobalVars.Layer_Svartalfheim2, 1, 0, 65, 6, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);
                QuestAcquisitionTests.WalkTo(hero, 73, 8);
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            }
            Assert.AreSame(cave, hero.CurrentField);
            Assert.AreEqual(GlobalVars.Land_GreatCaves, cave.LandID);
            var stairs = new ExtPoint(49, 15);
            Assert.AreEqual(stairs, hero.Location);
            Assert.IsTrue(hero.GetStep(scroll.Location).IsEmpty, "No ordinary path from these stairs");

            // Use a long but legal duration for the round trip.
            var potion = hero.FindItem("Potion_Phasing");
            using (new SeededEngine(10))
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            Assert.IsFalse(hero.GetStep(scroll.Location).IsEmpty);
            QuestAcquisitionTests.WalkTo(hero, 61, 8);
            QuestAcquisitionTests.Collect(hero, scroll);
            Assert.AreSame(scroll, hero.FindItem("Scroll_Enchantment"));
            int pickup = hero.Turn, phase = hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration;
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            Assert.AreEqual(pickup, hero.Turn);
            Assert.AreEqual(phase, hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration);
            Assert.AreSame(hero.FindItem("Ring_Invisibility"), hero.Effects.FindEffectByID(EffectID.eid_Invisibility).Source);
            // Slot 8 predates the floor loot quantity fix. Verify the
            // actual item rather than summing the legacy zero count.
            scroll = hero.FindItem("Scroll_Enchantment");
            Assert.IsNotNull(scroll);
            Assert.AreSame(hero, scroll.Owner);
            Assert.AreEqual(ItemState.is_Normal, scroll.State);
            QuestAcquisitionTests.WalkTo(hero, stairs.X, stairs.Y);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);
            Assert.AreEqual(new ExtPoint(73, 8), hero.Location);
            Assert.AreSame(scroll, hero.FindItem("Scroll_Enchantment"));
            Console.WriteLine("Scroll turn {0}, Phasing left {1}, returned turn {2} with {3} HP",
                pickup, phase, hero.Turn, hero.HPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
