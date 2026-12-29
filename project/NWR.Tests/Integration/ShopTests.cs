using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class ShopTests
    {
        [Test]
        public void PayDebt_LimitedByCoins_AndThenByBalance()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (var game = HarnessBootstrap.Init(root)) {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                game.LoadGame(slot);
                Player hero = game.Player;
                var seller = (NWCreature)hero.CurrentField.FindBuilding(44, 8).Holder;
                Assert.IsTrue(seller.IsTrader);
                int coins = hero.Money, till = seller.Money;
                Assert.Greater(coins, 0);
                Assert.AreEqual(0, hero.GetDebt(seller.Name));
                hero.AddDebt(seller.Name, coins + 3);
                hero.PayDebt(seller);
                Assert.AreEqual(0, hero.Money);
                Assert.AreEqual(till + coins, seller.Money);
                Assert.AreEqual(3, hero.GetDebt(seller.Name));

                hero.AddMoney(5);
                hero.PayDebt(seller);
                Assert.AreEqual(0, hero.GetDebt(seller.Name));
                hero.PayDebt(seller);
                Assert.AreEqual(2, hero.Money);
                Assert.AreEqual(till + coins + 3, seller.Money);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
