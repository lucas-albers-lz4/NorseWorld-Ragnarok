using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Effects;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Guide;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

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
            // The cave and Muspelheim builders replace BSLib's RNG. Start a
            // fresh stream at the final layer, before GenWorld lays the roads
            // and links the forest and caves. Leave production generation intact.
            var host = (TestHost)GlobalVars.nwrHost;
            int labels = 0;
            SeededEngine links = null;
            host.OnProgressLabel = () => {
                if (++labels == game.LayersCount) {
                    CryptRoute.GenerateInhabitants(game);
                    links = new SeededEngine(91);
                }
            };
            try {
                game.InitBegin();
                Assert.AreEqual(game.LayersCount, labels);
                Assert.IsNotNull(links);
            } finally {
                host.OnProgressLabel = null;
                links?.Dispose();
            }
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
            ForageAndFundPhasing(game);
            EnchantInDeepCaves(game);
            ReturnWithKnowledge(game);
            const int forestSlot = 10;
            game.SaveGame(forestSlot);
            TradeAndEscape(game);
            BringArmHome(game);
            FundCrossingAndDeliver(game);
            CryptRoute.RecoverHelm(game);
            game.LoadGame(forestSlot);
            TradeWithoutLevitation(game, forestSlot);
            FundCrossingAndDeliver(game, grounded: true);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void ForageAndFundPhasing(NWGameSpace game)
        {
            using var seed = new SeededEngine(91);
            var hero = game.Player;
            var village = hero.CurrentField;
            var forest = game.GetField(hero.LayerID, 3, 2);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(49, 15), askPassage: true);
            var herb = QuestAcquisitionTests.CollectAt(hero, "StrangeHerb", 49, 15);
            Assert.AreEqual(1, herb.Count);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, herb.UID);
            Assert.AreEqual(Player.SatietyMax - 1, hero.Satiety);
            Assert.IsNull(hero.FindItem("StrangeHerb"));
            Console.WriteLine("Ate herb on turn " + hero.Turn);

            var stairs = game.GetField(hero.LayerID, 4, 4);
            Assert.AreEqual(PlaceID.pid_StairsDown, stairs.GetTile(53, 3).ForeBase);
            OdinRoute.Walk(hero, stairs.GetLayerTileCoords(53, 3), askPassage: true);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            var cave = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2);
            Assert.AreSame(cave, hero.CurrentField);
            var landing = hero.Location;
            using var caveSeed = new SeededEngine(92);
            Item Collect(string sign, int fieldX, int x, int y, int charges)
            {
                var field = game.GetField(hero.LayerID, fieldX, 2);
                OdinRoute.Walk(hero, field.GetLayerTileCoords(x, y));
                var item = QuestAcquisitionTests.CollectAt(hero, sign, x, y);
                Assert.AreEqual(1, item.Count);
                Assert.AreEqual(charges, item.Bonus);
                Console.WriteLine("Collected {0} on turn {1}", sign, hero.Turn);
                return item;
            }
            // These two short detours avoid a second trip to the caves.
            var armoring = Collect("Wand_Armoring", 1, 64, 4, 6);
            var ice = Collect("Wand_Ice", 2, 2, 14, 15);
            var fire = Collect("Wand_Fire", 1, 25, 11, 4);
            OdinRoute.Walk(hero, cave.GetLayerTileCoords(landing));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(stairs, hero.CurrentField);
            OdinRoute.Walk(hero, village.GetLayerTileCoords(57, 12), askPassage: true);

            var shop = village.FindBuilding(55, 6);
            Assert.AreEqual(BuildingID.bid_ConjurerShop, shop.ID);
            for (int i = 0; i < 60 && !shop.Area.Contains(hero.PosX, hero.PosY); i++)
                FieldPlay.StepToShop(game, shop, true);
            Assert.AreSame(shop, village.FindBuilding(hero.PosX, hero.PosY));
            var merchant = (NWCreature)shop.Holder;
            void Sell(Item wand, int price)
            {
                Assert.AreSame(hero, wand.Owner);
                Assert.IsTrue(wand.Ware && merchant.CanBuy(wand, hero));
                Assert.AreEqual(price, wand.GetTradePrice(merchant, hero));
                int till = merchant.Money, coins = hero.Money;
                merchant.Buy(wand, hero, true);
                Assert.AreEqual(till - price, merchant.Money);
                Assert.AreEqual(coins + price, hero.Money);
                Assert.AreSame(village, wand.Owner);
            }
            Assert.AreEqual(68, hero.Money);
            Sell(armoring, 1125);
            Sell(ice, 938);
            Sell(fire, 284);
            Assert.AreEqual(2415, hero.Money);
            Console.WriteLine("Sold three wands on turn " + hero.Turn);
            for (int i = 0; i < 2; i++) {
                var dose = VillageShop.FindSupply(game, "Potion_Phasing", 475);
                VillageShop.Pay(hero, dose);
                Assert.AreEqual(2 + i, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            }
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(255, hero.Money);
            foreach (string sign in new[] { "Wand_Fire", "Wand_Armoring", "Wand_Ice" })
                Assert.IsNull(hero.FindItem(sign));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Anvil"));
            Assert.AreEqual(3, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Console.WriteLine("Funded Phasing on turn {0}, purse {1}, satiety {2}", turn, hero.Money, hero.Satiety);
        }

        private static void EnchantInDeepCaves(NWGameSpace game)
        {
            using var seed = new SeededEngine(93);
            var hero = game.Player;
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));
            var anvil = hero.FindItem("Anvil");
            var forest = game.GetField(hero.LayerID, 4, 4);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(53, 3), askPassage: true);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            var stairs = game.GetField(hero.LayerID, 0, 0);
            OdinRoute.Walk(hero, stairs.GetLayerTileCoords(73, 15));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);

            // The shortest attack route runs into a lethal Preden. Wait for
            // occupied corridors to clear and avoid known traps on every step.
            using var deepSeed = new SeededEngine(91);
            var layer = hero.CurrentField.Layer;
            var deep = layer.GetField(1, 2);
            WalkDeep(game, 1, 2, 67, 0, returning: false);
            Assert.AreSame(deep, hero.CurrentField);
            var scroll = QuestAcquisitionTests.CollectAt(hero, "Scroll_Enchantment", 67, 0);
            Assert.AreEqual(1, scroll.Count);
            Assert.AreEqual(ItemState.is_Normal, scroll.State);
            EitriRouteTests.ReadEnchantment(game);
            Assert.AreSame(anvil, hero.FindItem("PlatinumAnvil"));
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);
            Assert.IsNull(hero.FindItem("Anvil"));
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "PlatinumAnvil"));
            Assert.AreSame(hero, hero.FindItem("PlatinumAnvil").Owner);
            Assert.AreEqual(3, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.AreEqual(255, hero.Money);
            Console.WriteLine("Enchanted the anvil on turn {0}, HP {1}, satiety {2}", turn, hero.HPCur, hero.Satiety);
        }

        internal static void WalkDeep(NWGameSpace game, int fx, int fy, int xGoal, int yGoal, bool returning)
        {
            var hero = game.Player;
            var layer = hero.CurrentField.Layer;
            var goal = layer.GetField(fx, fy).GetLayerTileCoords(xGoal, yGoal);
            const int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
            bool Clear(int x, int y)
            {
                var field = layer.GetField(x / width, y / height);
                int tx = x % width, ty = y % height;
                // Returning, allow distant actors to move out of the way. Check
                // the next square for occupancy before every actual step.
                if (field.FindCreature(tx, ty) != null &&
                    (!returning || Math.Max(Math.Abs(x - here.X), Math.Abs(y - here.Y)) <= 1)) return false;
                return !field.IsTrap(tx, ty) && hero.CanMove(field, tx, ty);
            }

            for (int action = 0; ; action++) {
                here = hero.CurrentField.GetLayerTileCoords(hero.Location);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.Less(action, 400, "Deep Caves approach from " + here);
                if (game.TurnState != TurnState.Wait) {
                    game.ProcessGameStep(delayForcedTurn: false);
                    continue;
                }
                if (here.Equals(goal)) break;
                int dir = FieldPlay.Search(here, layer.Width, layer.Height, FieldPlay.Order,
                    Clear, (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out _);
                if (dir == Directions.DtNone) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                else QuestAcquisitionTests.Act(game, CreatureAction.caMove, dir);
            }
        }

        private static void ReturnWithKnowledge(NWGameSpace game)
        {
            using var seed = new SeededEngine(94);
            var hero = game.Player;
            var anvil = hero.FindItem("PlatinumAnvil");
            WalkDeep(game, 0, 1, 57, 17, returning: true);
            // Cross the blocked corridor and wait on open ground before
            // finishing the ascent. Never let Phasing expire in a wall.
            using (new SeededEngine(10))
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Phasing").UID);
            Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            WalkDeep(game, 0, 1, 38, 3, returning: true);
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            EitriRouteTests.WaitOutPhasing(game);
            WalkDeep(game, 0, 0, 26, 7, returning: true);
            game.SaveGame(CryptRoute.Slot);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            Console.WriteLine("Left Deep Caves on turn " + hero.Turn);

            // An actor may pick up the scroll. Track the actual source and
            // collect its floor drop rather than relying on its initial tile.
            Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
            OdinRoute.Walk(hero, BSLib.ExtPoint.Empty, "Scroll_Knowledge");
            var scroll = QuestAcquisitionTests.CollectAt(hero, "Scroll_Knowledge", hero.PosX, hero.PosY);
            Assert.AreEqual(1, scroll.Count);
            Console.WriteLine("Recovered Knowledge on turn {0} at {1} {2}", hero.Turn, hero.Field, hero.Location);
            var exit = game.GetField(hero.LayerID, 1, 2);
            OdinRoute.Walk(hero, exit.GetLayerTileCoords(61, 8));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            Assert.AreSame(anvil, hero.FindItem("PlatinumAnvil"));
            Assert.AreSame(scroll, hero.FindItem("Scroll_Knowledge"));

            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            foreach (string sign in new[] { "PlatinumAnvil", "Scroll_Knowledge", "Ring_SoulTrapping", "Ring_Invisibility" }) {
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, sign));
                Assert.AreSame(hero, hero.FindItem(sign).Owner);
            }
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.AreEqual(255, hero.Money);
            Console.WriteLine("Resurfaced on turn {0}, HP {1}, satiety {2}", turn, hero.HPCur, hero.Satiety);
        }

        private static void EnterGeneratedArmory(NWGameSpace game)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            // This world's stair is inside a different stalagmite enclosure
            // from the one on the legacy map. Approach from the west.
            OdinRoute.Walk(hero, field.GetLayerTileCoords(56, 11));
            Assert.AreEqual(PlaceID.pid_Stalagmite, field.GetTile(57, 11).ForeBase);
            Assert.IsFalse(hero.CanMove(field, 57, 11));
            Assert.AreEqual(PlaceID.pid_StairsDown, field.GetTile(59, 11).ForeBase);
            EitriRouteTests.DrinkPhasing(game);
            Assert.IsTrue(hero.CanMove(field, 57, 11));
            OdinRoute.Walk(hero, field.GetLayerTileCoords(59, 11));
            EitriRouteTests.EnterArmoryAndTrade(game, temporaryPhase: true);
        }

        private static void TradeAndEscape(NWGameSpace game)
        {
            using var seed = new SeededEngine(95);
            var hero = game.Player;
            var field = EitriRouteTests.CrossMountainBorder(game);
            EnterGeneratedArmory(game);
            int trade = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(trade, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_Armory, hero.CurrentField.LandID);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            CheckArm(game);

            // Reloading unrelated generated fields consumes a variable number
            // of random draws. Start the escape from its own stream.
            using var escape = new SeededEngine(95);
            // Leave north before the final dose wears off. Heading back
            // toward the western pass exposed the hero to an Elle Giant.
            QuestAcquisitionTests.WalkTo(hero, 44, 10, 80);
            EitriRouteTests.DrinkPhasing(game);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            field = game.GetField(GlobalVars.Layer_Midgard, 4, 6);
            Assert.AreSame(field, hero.CurrentField);
            OdinRoute.Walk(hero, field.GetLayerTileCoords(56, 11));
            var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 5);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(56, 17));
            Assert.AreSame(forest, hero.CurrentField);
            EitriRouteTests.WaitOutPhasing(game);
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 5), hero.CurrentField);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.AreEqual(255, hero.Money);
            Assert.AreEqual(CreatureState.Alive, game.FindCreature(GlobalVars.cid_Uorik).State);
            CheckArm(game);
            Console.WriteLine("Escaped with the Arm on turn {0}, HP {1}, satiety {2}", turn, hero.HPCur, hero.Satiety);
        }

        private static void BringArmHome(NWGameSpace game)
        {
            // The direct western route crosses a Fire Giant in (3,5).
            // Head north to the cave entrance, then retrace the foraging route.
            using var seed = new SeededEngine(96);
            var hero = game.Player;
            var arm = hero.FindItem("DwarvenArm");
            var layer = hero.CurrentField.Layer;
            int start = hero.Turn;
            OdinRoute.Walk(hero, layer.GetField(4, 4).GetLayerTileCoords(53, 3));
            OdinRoute.Walk(hero, layer.GetField(3, 2).GetLayerTileCoords(49, 15));
            OdinRoute.Walk(hero, layer.GetField(2, 2).GetLayerTileCoords(57, 12), askPassage: true);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreSame(arm, hero.FindItem("DwarvenArm"));
            Assert.Less(hero.Turn - start, 250, "Village detour");
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(255, hero.Money);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            CheckArm(game);
            Console.WriteLine("Returned to village on turn {0}, HP {1}, satiety {2}", turn, hero.HPCur, hero.Satiety);
        }

        private static void FundCrossingAndDeliver(NWGameSpace game, bool grounded = false)
        {
            using var seed = new SeededEngine(97);
            var hero = game.Player;
            var arm = hero.FindItem("DwarvenArm");
            var village = game.GetField(hero.LayerID, 2, 2);
            Assert.AreEqual(grounded ? 25 : 255, hero.Money);
            Assert.IsNull(hero.FindItem("Ring_Ashes"));
            Assert.IsNull(hero.FindItem("Wand_Stoning"));

            // Forage near the stairs to cover the cave trip and the wait
            // for affordable heat protection at a village trader.
            var forest = game.GetField(hero.LayerID, 4, 4);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(61, 15), askPassage: true);
            var herb = QuestAcquisitionTests.CollectAt(hero, "StrangeHerb", 61, 15);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, herb.UID);
            Assert.AreEqual(Player.SatietyMax - 1, hero.Satiety);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(53, 3));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            var cave = game.GetField(hero.LayerID, 1, 0);
            OdinRoute.Walk(hero, cave.GetLayerTileCoords(58, 14));
            var wand = QuestAcquisitionTests.CollectAt(hero, "Wand_Stoning", 58, 14);
            Assert.AreEqual(1, wand.Count);
            Console.WriteLine("Collected Stoning on turn " + hero.Turn);
            OdinRoute.Walk(hero, game.GetField(hero.LayerID, 1, 2).GetLayerTileCoords(61, 8));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(forest, hero.CurrentField);
            OdinRoute.Walk(hero, game.GetField(hero.LayerID, 3, 2).GetLayerTileCoords(49, 15));
            OdinRoute.Walk(hero, village.GetLayerTileCoords(57, 12), askPassage: true);

            var ashes = VillageShop.FindSupply(game, "Ring_Ashes", 550, wand);
            var merchant = (NWCreature)village.FindBuilding(hero.PosX, hero.PosY).Holder;
            Assert.IsFalse(hero.CanBuy(ashes, merchant));
            Assert.IsTrue(wand.Ware && merchant.CanBuy(wand, hero));
            Assert.AreEqual(2681, wand.GetTradePrice(merchant, hero));
            int till = merchant.Money;
            merchant.Buy(wand, hero, true);
            Assert.AreSame(village, wand.Owner);
            Assert.AreEqual(till - 2681, merchant.Money);
            Assert.AreEqual(grounded ? 2706 : 2936, hero.Money);
            VillageShop.Pay(hero, ashes);
            Assert.AreEqual(grounded ? 1146 : 1376, hero.Money);
            Assert.AreSame(arm, hero.FindItem("DwarvenArm"));
            using var crossing = grounded ? new SeededEngine(99) : null;
            if (grounded) CrossVidRiver(game);
            EitriRouteTests.CrossToTyr(game, arm, ashes);

            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            EitriRouteTests.CheckDelivery(game);
            Assert.IsNull(hero.FindItem("Wand_Stoning"));
            Assert.AreEqual(grounded ? 606 : 1376, hero.Money);
            if (grounded) {
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Levitation));
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Scroll_Knowledge"));
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "PickAxe"));
                Assert.IsFalse(hero.FindItem("Ring_Relocation").InUse);
            }
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Console.WriteLine("Delivered to Tyr on turn {0}, HP {1}, satiety {2}", turn, hero.HPCur, hero.Satiety);
        }

        private static void CutMountain(NWGameSpace game, int direction, int x, int y)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            var pick = hero.FindItem("PickAxe");
            Assert.AreEqual(PlaceID.pid_Mountain, field.GetTile(x, y).ForeBase);
            Assert.IsFalse(hero.CanMove(field, x, y));
            int start = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, pick.UID);
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.AreSame(pick, host.PendingTarget.Source);
            host.AnswerDirection(direction);
            game.ProcessGameStep();
            Assert.AreEqual(start + 1, hero.Turn);
            Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(x, y).ForeBase);
            Assert.IsTrue(hero.CanMove(field, x, y));
        }

        private static void CrossVidRiver(NWGameSpace game)
        {
            var hero = game.Player;
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Levitation));
            var ring = VillageShop.FindSupply(game, "Ring_Relocation", 550);
            VillageShop.Pay(hero, ring);
            Assert.AreEqual(606, hero.Money);

            // Open the west side of the village opposite a gap on the river map.
            var village = hero.CurrentField;
            OdinRoute.Walk(hero, village.GetLayerTileCoords(1, 9), askPassage: true);
            CutMountain(game, Directions.DtWest, 0, 9);
            OdinRoute.Walk(hero, game.GetField(hero.LayerID, 1, 2).GetLayerTileCoords(72, 9), askPassage: true);
            var river = game.GetField(hero.LayerID, 1, 5);
            OdinRoute.Walk(hero, river.GetLayerTileCoords(69, 0), askPassage: true);
            Assert.AreEqual(GlobalVars.Land_VidRiver, hero.CurrentField.LandID);

            // Wait for a random landing on the south bank near the bridge.
            VillageShop.Equip(game, ring, true);
            for (int i = 0; hero.PosX < 30 || hero.PosY < 11; i++) {
                Assert.Less(i, 100, "No landing near Bifrost");
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            }
            VillageShop.Equip(game, ring, false);
            Assert.AreSame(river, hero.CurrentField);
            Console.WriteLine("Relocated to the south bank at {0} on turn {1}", hero.Location, hero.Turn);
            OdinRoute.Walk(hero, river.GetLayerTileCoords(45, 16));
            CutMountain(game, Directions.DtSouth, 45, 17);
            OdinRoute.Walk(hero, river.GetLayerTileCoords(45, 17));
        }

        private static void TradeWithoutLevitation(NWGameSpace game, int slot)
        {
            using var seed = new SeededEngine(98);
            var hero = game.Player;
            var forest = hero.CurrentField;
            var village = game.GetField(hero.LayerID, 2, 2);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), forest);
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Levitation));
            Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            var knowledge = hero.FindItem("Scroll_Knowledge");
            Assert.IsNotNull(knowledge);

            // Pay for a tool instead of relying on a particular Knowledge lesson.
            OdinRoute.Walk(hero, game.GetField(hero.LayerID, 3, 2).GetLayerTileCoords(49, 15));
            OdinRoute.Walk(hero, village.GetLayerTileCoords(57, 12), askPassage: true);
            var cure = hero.FindItem("Potion_Curing");
            var pick = VillageShop.FindSupply(game, "PickAxe", 475, cure);
            var merchant = (NWCreature)village.FindBuilding(hero.PosX, hero.PosY).Holder;
            Assert.AreEqual(255, hero.Money);
            Assert.IsFalse(hero.CanBuy(pick, merchant));
            Assert.IsTrue(cure.Ware && merchant.CanBuy(cure, hero));
            Assert.AreEqual(250, cure.GetTradePrice(merchant, hero));
            merchant.Buy(cure, hero, true);
            Assert.AreEqual(505, hero.Money);
            Assert.IsNull(hero.FindItem("Potion_Curing"));
            VillageShop.Pay(hero, pick);
            Assert.AreEqual(25, hero.Money);

            // One horizontal swing opens the forest edge at a gap on the
            // opposite side. Neither dose of Phasing is needed to get across.
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(23, 16), askPassage: true);
            CutMountain(game, Directions.DtSouth, 23, 17);
            void Move(int dir) => QuestAcquisitionTests.Act(game, CreatureAction.caMove, dir);
            Move(Directions.DtSouth);
            Move(Directions.DtSouth);
            var north = game.GetField(GlobalVars.Layer_Midgard, 4, 5);
            Assert.AreSame(north, hero.CurrentField);
            OdinRoute.Walk(hero, north.GetLayerTileCoords(23, 17));
            Move(Directions.DtSouth);
            var nid = game.GetField(GlobalVars.Layer_Midgard, 4, 6);
            Assert.AreSame(nid, hero.CurrentField);
            EnterGeneratedArmory(game);
            QuestAcquisitionTests.WalkTo(hero, 44, 10, 80);
            EitriRouteTests.DrinkPhasing(game);
            Move(Directions.DtZenith);
            OdinRoute.Walk(hero, nid.GetLayerTileCoords(56, 11));
            OdinRoute.Walk(hero, north.GetLayerTileCoords(59, 17));
            EitriRouteTests.WaitOutPhasing(game);
            OdinRoute.Walk(hero, north.GetLayerTileCoords(23, 0));
            Move(Directions.DtNorth);
            Assert.AreSame(forest, hero.CurrentField);
            Assert.AreEqual(23, hero.PosX);
            Assert.AreEqual(17, hero.PosY);
            Move(Directions.DtNorth);
            Assert.AreSame(knowledge, hero.FindItem("Scroll_Knowledge"));
            int turn = hero.Turn;
            game.SaveGame(slot);
            game.LoadGame(slot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Levitation));
            Assert.AreEqual(PlaceID.pid_Undefined, hero.CurrentField.GetTile(23, 17).ForeBase);
            Assert.IsTrue(hero.CanMove(hero.CurrentField, 23, 17));
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Scroll_Knowledge"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "PickAxe"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            CheckArm(game);
            Console.WriteLine("Returned with the Arm and unread Knowledge on turn {0}, HP {1}, satiety {2}",
                turn, hero.HPCur, hero.Satiety);
        }

        private static void CheckArm(NWGameSpace game)
        {
            var hero = game.Player;
            var eitri = game.FindCreature(GlobalVars.cid_Eitri);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "DwarvenArm"));
            Assert.AreSame(hero, hero.FindItem("DwarvenArm").Owner);
            Assert.IsNull(hero.FindItem("PlatinumAnvil"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(eitri, "PlatinumAnvil"));
            Assert.AreSame(eitri, eitri.FindItem("PlatinumAnvil").Owner);
            Assert.IsNull(eitri.FindItem("DwarvenArm"));
            EitriRouteTests.AssertArmQuest(game, QuestItemState.Founded);
        }
    }
}
