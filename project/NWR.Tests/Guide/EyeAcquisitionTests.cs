using System;
using System.Linq;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class EyeAcquisitionTests
    {
        private const string Eye = "Amulet_SertrudEye";

        [Test]
        public void Viking_BuysFiveEyesWithoutWishing() => PurchaseEyes(useVillage: false);

        [Test]
        public void Viking_BuysThreeVillageEyesAndTwoBazaarEyes() => PurchaseEyes(useVillage: true);

        [Test]
        public void Viking_ReturnsWithFiveEyesUsingFortressTransport() => PurchaseEyes(useVillage: false, transport: true);

        internal static void TakeSupply(NWGameSpace game, string sign)
        {
            var hero = game.Player;
            var floor = hero.CurrentField.Items;
            var item = Enumerable.Range(0, floor.Count).Select(i => floor[i])
                .First(i => i.Entry.Sign == sign && i.State == ItemState.is_Normal);
            WalkTo(hero, item.PosX, item.PosY, 90);
            Act(game, CreatureAction.caItemPickup, item.UID);
            Assert.IsNotNull(hero.FindItem(sign));
        }

        internal static void PurchaseEyes(bool useVillage, bool transport = false, Action<NWGameSpace> onward = null)
        {
            using var seed = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            string export = onward != null ? "MIDGARD_HAMMER" :
                transport ? "MIDGARD_EYES_TRANSPORT" : useVillage ? "MIDGARD_EYES_MIXED" : "MIDGARD_EYES";
            MuspelheimRouteTests.ReachFortress(game, bazaarSeed: useVillage ? 2 : 40, exportVariable: export + "_START",
                crossroadsSeed: onward != null ? 43 : null);
            var hero = game.Player;
            Assert.AreEqual(0, CountItems(hero, Eye));
            using var route = new SeededEngine(69);
            void Take(string sign) => TakeSupply(game, sign);
            const string sale = "Scroll_Enchantment";
            Take(sale);
            Take(sale);
            Assert.AreEqual(2, CountItems(hero, sale));
            const string passage = "Scroll_Transport";
            // The Bazaar shield kills a reader of Recall. Reserve the fortress
            // Transport for the return and use confused Traveling to enter.
            if (transport) Take(passage);
            Take("Scroll_Traveling");
            Take("Potion_Curing");
            Take("Scroll_Recall");
            void SellScrolls(NWCreature merchant)
            {
                int coins = hero.Money;
                for (int i = 0; i < 2 && hero.FindItem(sale) is Item scroll; i++) {
                    Assert.IsTrue(scroll.Ware);
                    Assert.IsTrue(merchant.CanBuy(scroll, hero));
                    merchant.Buy(scroll, hero, true);
                }
                Assert.IsNull(hero.FindItem(sale));
                Assert.AreEqual(coins + 7500, hero.Money);
            }

            // The Bazaar does not restock. In the two-Eye world, Recall
            // near the village Conjurer and wait outside for two refreshes.
            void Recall() => Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
            if (useVillage) {
                using (new SeededEngine(493)) Recall();
            } else Recall();
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            if (useVillage) {
                var shopkeeper = (NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder;
                SellScrolls(shopkeeper);
                VillageShop.Pay(hero, VillageShop.FindSupply(game, Eye, 0));
                void ReloadAfterPurchase(int bought)
                {
                    int turn = hero.Turn;
                    game.SaveGame(SaveLoadScenarios.TestSlot);
                    game.LoadGame(SaveLoadScenarios.TestSlot);
                    hero = game.Player;
                    FieldPlay.RequireControl(game);
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.AreEqual(bought, CountItems(hero, Eye));
                    Assert.AreEqual(8182 - 1200 * bought, hero.Money);
                }
                ReloadAfterPurchase(1);
                foreach (var (refresh, count) in new[] { (15, 2), (91, 3) }) {
                    Assert.IsNull(hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(Eye).GUID));
                    using (new SeededEngine(refresh))
                        VillageShop.Pay(hero, VillageShop.FindSupply(game, Eye, 575));
                    ReloadAfterPurchase(count);
                }
            }
            using (new SeededEngine(useVillage ? 58 : 2))
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Mead", 850));
            var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2);
            var shop = field.FindBuilding(11, 3);
            var merchant = (NWCreature)shop.Holder;
            var eyes = Enumerable.Range(0, field.Items.Count).Select(i => field.Items[i])
                .Where(i => i.Entry.Sign == Eye).ToArray();
            Assert.AreEqual(useVillage ? 2 : 5, eyes.Length);
            ThokkRouteTests.TravelConfused(game, 126, GlobalVars.Layer_Svartalfheim3);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreEqual(useVillage ? 4522 : 622, hero.Money);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            WalkTo(hero, 11, 3, 100);
            Assert.AreSame(shop, field.FindBuilding(hero.PosX, hero.PosY));
            if (!useVillage) SellScrolls(merchant);
            Assert.AreEqual(useVillage ? 4522 : 8122, hero.Money);
            foreach (var eye in eyes) {
                Assert.AreEqual(1200, eye.GetTradePrice(hero, merchant));
                VillageShop.Pay(hero, eye);
            }
            Assert.AreEqual(5, CountItems(hero, Eye));
            Assert.IsNull(field.Items.FindByCLSID(game.FindDataEntry(Eye).GUID));
            string seller = merchant.Name;
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(GlobalVars.Land_Bazaar, hero.CurrentField.LandID);
            Assert.AreEqual(0, hero.GetDebt(seller));
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(Eye).GUID));
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(2122, hero.Money);
            Assert.AreEqual(5, CountItems(hero, Eye));
            Assert.IsTrue(hero.FindItem("Ring_SoulTrapping").InUse);
            Console.WriteLine("Reloaded in the Bazaar with five purchased Eyes on turn " + turn);
            if (transport) {
                Assert.AreEqual(1, CountItems(hero, passage));
                using (onward != null ? new SeededEngine(43) : null)
                    Act(game, CreatureAction.caItemUse, hero.FindItem(passage).UID);
                Assert.AreEqual(turn + 1, hero.Turn);
                string snapshot = PlayerSnapshot.Describe(hero);
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                FieldPlay.RequireControl(game);
                Assert.AreEqual(snapshot, PlayerSnapshot.Describe(hero));
                Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                Assert.AreEqual(0, hero.GetDebt(seller));
                Assert.IsNull(hero.FindItem(passage));
                Assert.IsTrue(hero.FindItem("Ring_SoulTrapping").InUse);
                Assert.AreEqual(2122, hero.Money);
                Assert.AreEqual(5, CountItems(hero, Eye));
                Console.WriteLine("Returned to the village on turn " + hero.Turn);
            }
            if (onward != null) onward(game);
            else if (Environment.GetEnvironmentVariable(export + "_RESULT") is string path)
                System.IO.File.WriteAllText(path, $"{CountItems(hero, Eye)} {hero.Turn} {hero.Money}");
        }
    }
}
