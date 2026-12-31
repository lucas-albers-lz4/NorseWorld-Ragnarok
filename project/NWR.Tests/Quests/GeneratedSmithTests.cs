using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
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
                if (++labels == game.LayersCount) links = new SeededEngine(91);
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
            ForageAndSellFireWand(game);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void ForageAndSellFireWand(NWGameSpace game)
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
            OdinRoute.Walk(hero, cave.GetLayerTileCoords(25, 11));
            var wand = QuestAcquisitionTests.CollectAt(hero, "Wand_Fire", 25, 11);
            Assert.AreEqual(1, wand.Count);
            Assert.AreEqual(4, wand.Bonus);
            Console.WriteLine("Collected Fire on turn " + hero.Turn);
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
            Assert.IsTrue(wand.Ware && merchant.CanBuy(wand, hero));
            Assert.AreEqual(284, wand.GetTradePrice(merchant, hero));
            int till = merchant.Money;
            Assert.AreEqual(68, hero.Money);
            merchant.Buy(wand, hero, true);
            Assert.AreEqual(till - 284, merchant.Money);
            Assert.AreSame(village, wand.Owner);
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(352, hero.Money);
            Assert.IsNull(hero.FindItem("Wand_Fire"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Ring_SoulTrapping"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Console.WriteLine("Fire sale on turn {0}, purse {1}, satiety {2}", turn, hero.Money, hero.Satiety);
        }
    }
}
