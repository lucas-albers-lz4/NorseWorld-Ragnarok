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
        public void Viking_BuysFiveEyesWithoutWishing()
        {
            using var seed = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            MuspelheimRouteTests.ReachFortress(game, bazaarSeed: 40);
            var hero = game.Player;
            // The Bazaar does not restock. This world rolled all five Eyes.
            var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2);
            var shop = field.FindBuilding(11, 3);
            var merchant = (NWCreature)shop.Holder;
            var eyes = Enumerable.Range(0, field.Items.Count).Select(i => field.Items[i])
                .Where(i => i.Entry.Sign == Eye).ToArray();
            Assert.AreEqual(5, eyes.Length);
            Assert.AreEqual(0, CountItems(hero, Eye));
            using var route = new SeededEngine(69);
            void Take(string sign)
            {
                var floor = hero.CurrentField.Items;
                var item = Enumerable.Range(0, floor.Count).Select(i => floor[i])
                    .First(i => i.Entry.Sign == sign && i.State == ItemState.is_Normal);
                WalkTo(hero, item.PosX, item.PosY, 90);
                Act(game, CreatureAction.caItemPickup, item.UID);
                Assert.IsNotNull(hero.FindItem(sign));
            }
            const string sale = "Scroll_Enchantment";
            Take(sale);
            Take(sale);
            Assert.AreEqual(2, CountItems(hero, sale));
            Take("Scroll_Traveling");
            Take("Potion_Curing");
            Take("Scroll_Recall");
            Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            using (new SeededEngine(2))
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Mead", 850));
            ThokkRouteTests.TravelConfused(game, 126, GlobalVars.Layer_Svartalfheim3);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreEqual(622, hero.Money);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            WalkTo(hero, 11, 3, 100);
            Assert.AreSame(shop, field.FindBuilding(hero.PosX, hero.PosY));
            for (int i = 0; i < 2 && hero.FindItem(sale) is Item scroll; i++) {
                Assert.IsTrue(scroll.Ware);
                Assert.IsTrue(merchant.CanBuy(scroll, hero));
                merchant.Buy(scroll, hero, true);
            }
            Assert.IsNull(hero.FindItem(sale));
            Assert.AreEqual(8122, hero.Money);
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
        }
    }
}
