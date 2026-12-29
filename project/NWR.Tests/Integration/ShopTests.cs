using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class ShopTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private const string OriginalScroll = "Scroll_Identification";
        private const string RewrittenScroll = "Scroll_Recall";

        private static void StartSage(NWGameSpace game)
        {
            // Fix the shop and starting position. Generating a world reseeds the
            // engine and can put another Recall scroll in the starting kit.
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            using (new SeededEngine(69)) game.SelectHero("Sage", "Scroll Trader");
            var hero = game.Player;
            Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Writing));
            Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Spellcasting));
            Assert.IsNotNull(hero.FindItem("Stylus"));
        }

        private static void Rewrite(NWGameSpace game, Item item)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Writing);
            var request = host.PendingTarget;
            Assert.IsNotNull(request);
            Assert.AreEqual(EffectID.eid_Writing, request.EffID);
            Assert.IsTrue(request.Ext.IsRequire(EffectParams.ep_Item));
            Assert.IsTrue(request.Ext.IsRequire(EffectParams.ep_ScrollID));
            // Complete the two selections made by the inventory and skills windows.
            request.Ext.SetParam(EffectParams.ep_ScrollID, game.FindDataEntry(RewrittenScroll).GUID);
            host.AnswerItemTarget(item);
            game.ProcessGameStep();
        }

        private static NWCreature Merchant(Player hero)
        {
            var shop = hero.CurrentField.FindBuilding(hero.PosX, hero.PosY);
            Assert.IsNotNull(shop);
            var merchant = (NWCreature)shop.Holder;
            Assert.IsTrue(merchant.IsTrader);
            Assert.AreSame(shop, merchant.FindHouse());
            return merchant;
        }

        private static Item ShopScroll(Player hero)
        {
            var field = hero.CurrentField;
            var shop = field.FindBuilding(hero.PosX, hero.PosY);
            using (var stock = field.Items.SearchListByArea(shop.Area)) {
                Item match = null;
                for (int i = 0; i < stock.Count; i++) {
                    Item item = stock[i];
                    if (item.Entry.Sign != RewrittenScroll) continue;
                    Assert.IsNull(match);
                    Assert.AreSame(field, item.Owner);
                    match = item;
                }
                return match;
            }
        }

        private static void CheckKnowledge(Player hero)
        {
            Assert.IsNotNull(hero.Memory.Find(OriginalScroll));
            Assert.IsNull(hero.Memory.Find(RewrittenScroll));
        }

        private static void CheckLoad()
        {
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
        }

        // Ragnarok Strategy Guide, printed p. 50, describes rewriting a scroll with a stylus.
        [Test]
        public void RewriteSellAndRepurchaseScroll_PreservesStockCoinsAndKnowledgeAcrossReload()
        {
            using (new SeededEngine(69)) {
                const int salePrice = 250;
                const int purchasePrice = 600;
                int till;
                using (var game = HarnessBootstrap.Init(Root)) {
                    StartSage(game);
                    var hero = game.Player;
                    // Stage the Spellcasting level the current rewrite menu requires for Recall.
                    hero.SetSkill(SkillID.Sk_Spellcasting, 12);
                    var scroll = hero.FindItem(OriginalScroll);
                    var stylus = hero.FindItem("Stylus");
                    Assert.IsNotNull(scroll);
                    Assert.IsTrue(scroll.Identified);
                    Assert.AreEqual(ItemState.is_Normal, scroll.State);
                    Assert.AreEqual(1000, hero.Money);
                    int packSize = hero.Items.Count;
                    int originalCount = QuestAcquisitionTests.CountItems(hero, OriginalScroll);
                    int turn = hero.Turn;
                    int mana = hero.MPCur;
                    CheckKnowledge(hero);
                    Assert.IsNull(hero.FindItem(RewrittenScroll));

                    Rewrite(game, scroll);
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.AreEqual(1000, hero.Money);
                    Assert.AreEqual(mana, hero.MPCur);
                    Assert.AreEqual(packSize, hero.Items.Count);
                    Assert.AreSame(stylus, hero.FindItem("Stylus"));
                    Assert.AreEqual(1, stylus.Count);
                    Assert.AreEqual(originalCount - 1, QuestAcquisitionTests.CountItems(hero, OriginalScroll));
                    Assert.AreSame(scroll, hero.FindItem(RewrittenScroll));
                    CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages,
                        BaseLocale.Format(RS.rs_ScrollWrited, new object[] { scroll.Name }));
                    Assert.AreEqual(1, scroll.Count);
                    Assert.IsTrue(scroll.Identified);
                    Assert.AreEqual(ItemState.is_Normal, scroll.State);
                    CheckKnowledge(hero);

                    // Stage travel to the same Bazaar merchant exercised by BazaarTests.
                    var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2);
                    Assert.IsNull(field.FindCreature(11, 3));
                    hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 2, 2, 11, 3, StaticData.MapArea, true, false);
                    Assert.AreSame(field, hero.CurrentField);
                    Assert.AreEqual(GlobalVars.Field_Bazaar, field.EntryID);
                    var merchant = Merchant(hero);
                    till = merchant.Money;
                    Assert.IsNull(ShopScroll(hero));
                    Assert.IsTrue(scroll.Ware && !scroll.InUse);
                    Assert.AreEqual(salePrice, scroll.GetTradePrice(merchant, hero));
                    Assert.IsTrue(merchant.CanBuy(scroll, hero));
                    merchant.Buy(scroll, hero, true);
                    Assert.AreEqual(1250, hero.Money);
                    Assert.AreEqual(till - salePrice, merchant.Money);
                    Assert.AreEqual(0, hero.GetDebt(merchant.Name));
                    Assert.IsNull(hero.FindItem(RewrittenScroll));
                    Assert.AreSame(scroll, ShopScroll(hero));
                    CheckKnowledge(hero);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    CheckLoad();
                    var hero = game.Player;
                    var merchant = Merchant(hero);
                    var stock = ShopScroll(hero);
                    Assert.IsNotNull(stock);
                    Assert.AreEqual(1, stock.Count);
                    Assert.IsTrue(stock.Identified);
                    Assert.IsNull(hero.FindItem(RewrittenScroll));
                    Assert.AreEqual(1250, hero.Money);
                    Assert.AreEqual(till - salePrice, merchant.Money);
                    Assert.AreEqual(0, hero.GetDebt(merchant.Name));
                    CheckKnowledge(hero);

                    Assert.AreEqual(purchasePrice, stock.GetTradePrice(hero, merchant));
                    Assert.IsTrue(hero.CanTake(stock, true));
                    Assert.IsTrue(hero.CanBuy(stock, merchant));
                    hero.Buy(stock, merchant, true);
                    Assert.AreEqual(1250, hero.Money);
                    Assert.AreEqual(till - salePrice, merchant.Money);
                    Assert.AreEqual(purchasePrice, hero.GetDebt(merchant.Name));
                    Assert.IsNull(ShopScroll(hero));
                    Assert.AreSame(hero, stock.Owner);
                    Assert.AreSame(stock, hero.FindItem(RewrittenScroll));
                    CheckKnowledge(hero);

                    hero.PayDebt(merchant);
                    Assert.AreEqual(650, hero.Money);
                    Assert.AreEqual(till + purchasePrice - salePrice, merchant.Money);
                    Assert.AreEqual(0, hero.GetDebt(merchant.Name));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    CheckLoad();
                    var hero = game.Player;
                    var merchant = Merchant(hero);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(650, hero.Money);
                    Assert.AreEqual(till + purchasePrice - salePrice, merchant.Money);
                    Assert.AreEqual(0, hero.GetDebt(merchant.Name));
                    Assert.IsNull(ShopScroll(hero));
                    var scroll = hero.FindItem(RewrittenScroll);
                    Assert.IsNotNull(scroll);
                    Assert.AreSame(hero, scroll.Owner);
                    Assert.AreEqual(1, scroll.Count);
                    Assert.IsTrue(scroll.Identified);
                    Assert.AreEqual(ItemState.is_Normal, scroll.State);
                    Assert.IsNotNull(hero.FindItem("Stylus"));
                    CheckKnowledge(hero);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void RewriteRequiresAnExistingScrollAndStylus()
        {
            using (new SeededEngine(69))
            using (var game = HarnessBootstrap.Init(Root)) {
                StartSage(game);
                var hero = game.Player;
                hero.SetSkill(SkillID.Sk_Spellcasting, 12);
                var paper = TestWorld.SpawnItem(hero, "PaperFunnel", 1, true);
                Assert.IsNotNull(paper);
                var host = (TestHost)GlobalVars.nwrHost;
                int turn = hero.Turn;
                Rewrite(game, paper);
                Assert.AreEqual("PaperFunnel", paper.Entry.Sign);
                Assert.AreSame(hero, paper.Owner);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.IsFalse(host.Messages.Exists(message => message ==
                    BaseLocale.Format(RS.rs_ScrollWrited, new object[] { paper.Name })));

                var stylus = hero.FindItem("Stylus");
                game.DoPlayerAction(CreatureAction.caItemDrop, stylus.UID);
                game.ProcessGameStep();
                Assert.IsNull(hero.FindItem("Stylus"));
                var scroll = hero.FindItem(OriginalScroll);
                turn = hero.Turn;
                Rewrite(game, scroll);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreSame(scroll, hero.FindItem(OriginalScroll));
                Assert.IsNull(hero.FindItem(RewrittenScroll));
                Assert.AreEqual(1000, hero.Money);
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_StylusNecessary));
                CheckKnowledge(hero);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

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
