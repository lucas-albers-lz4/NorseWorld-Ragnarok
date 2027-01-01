using System;
using System.IO;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Creatures.Brain.Goals;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Guide;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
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

        private static void StartSage(NWGameSpace game, int seed = 69)
        {
            // Fix the shop and starting position. Generating a world reseeds the
            // engine and can put another Recall scroll in the starting kit.
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            using (new SeededEngine(seed)) game.SelectHero("Sage", "Scroll Trader");
            var hero = game.Player;
            Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Writing));
            Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Spellcasting));
            Assert.IsNotNull(hero.FindItem("Stylus"));
        }

        private static void Rewrite(NWGameSpace game, Item item, string result = RewrittenScroll)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Writing);
            var request = host.PendingTarget;
            Assert.IsNotNull(request);
            Assert.AreEqual(EffectID.eid_Writing, request.EffID);
            Assert.IsTrue(request.Ext.IsRequire(EffectParams.ep_Item));
            Assert.IsTrue(request.Ext.IsRequire(EffectParams.ep_ScrollID));
            // Complete the two selections made by the inventory and skills windows.
            request.Ext.SetParam(EffectParams.ep_ScrollID, game.FindDataEntry(result).GUID);
            host.AnswerItemTarget(item);
            game.ProcessGameStep();
        }

        internal static NWCreature Merchant(Player hero)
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

        [Test]
        public void SecondArrowPurchase_MergesIntoEquippedStackAndFundsForestFightAfterReload()
        {
            using (new SeededEngine(69)) {
                string snapshot;
                int total;
                using (var game = HarnessBootstrap.Init(Root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    game.LoadGame(Slot);
                    game.SelectHero("Sage", "Archer");
                    var hero = game.Player;
                    Assert.IsNull(hero.FindItem("Arrow"));
                    var first = VillageShop.FindSupply(game, "Arrow", 400);
                    VillageShop.Pay(hero, first);
                    VillageShop.Equip(game, first, true);
                    var second = VillageShop.FindSupply(game, "Arrow", 400);
                    Assert.AreEqual(first.Bonus, second.Bonus);
                    total = first.Count + second.Count;
                    VillageShop.Pay(hero, second, first);
                    Assert.AreSame(first, hero.FindItem("Arrow"));
                    Assert.IsTrue(first.InUse);
                    Assert.AreEqual(total, (int)first.Count);
                    snapshot = PlayerSnapshot.Describe(hero);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    CheckLoad();
                    var hero = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(hero));
                    Assert.AreEqual(0, hero.GetDebt(Merchant(hero).Name));
                    Assert.IsTrue(hero.FindItem("Arrow").InUse);
                    Assert.AreEqual(total, (int)hero.FindItem("Arrow").Count);
                    VillageShop.Pay(hero, VillageShop.FindSupply(game, "LongBow", 300));
                    var elder = game.FindCreature(GlobalVars.cid_Oldman);
                    TravelTests.WalkForest(game, elder);
                    FieldPlay.ClearAndReturn(game, elder, 500, avoidTraps: true, requireXP: false, useArrows: true);
                    Assert.IsNull(hero.FindItem("Arrow"));
                    Assert.Greater(hero.Experience, 0);
                    var reward = DialogScenarios.OldmanReward(Root);
                    DialogScenarios.RequireSwords(elder, hero, 1, 0);
                    Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward.ParentNode, "Condition")));
                    Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Condition")));
                    Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Action")));
                    DialogScenarios.RequireSwords(elder, hero, 0, 1);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        // Select a real fire wand and Recharging together in the village fixture.
        [Test]
        public void PrepareForFume_ChargedStartingWandSparesScrollAndBowBudget()
        {
            const string fire = "Wand_Fire", recharge = "Scroll_Recharging";
            using (new SeededEngine(69)) {
                string snapshot;
                using (var game = HarnessBootstrap.Init(Root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    game.LoadGame(Slot);
                    using (new SeededEngine(74)) game.SelectHero("Conjurer", "Fire Scout");
                    var hero = game.Player;
                    var scroll = hero.FindItem(recharge);
                    Assert.IsNotNull(scroll);
                    Assert.AreEqual(15, hero.FindItem(fire).Bonus);
                    int armor = hero.ArmorClass;
                    VillageShop.PrepareForFume(game);
                    Assert.IsNull(hero.FindItem("LongBow"));
                    Assert.IsNull(hero.FindItem("Arrow"));
                    Assert.Greater(hero.ArmorClass, armor);
                    Assert.AreSame(scroll, hero.FindItem(recharge));
                    Assert.AreEqual(15, hero.FindItem(fire).Bonus);
                    snapshot = PlayerSnapshot.Describe(hero);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    CheckLoad();
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(game.Player));
                }
            }
        }

        // BUILD-03. The Sage rewrites an existing scroll with the starting stylus.
        // Stage Spellcasting for the rewrite menu, but no gear or charges.
        [Test]
        public void SageWriting_BlessingCostsAnotherScrollWithoutAddingAnExtraWish()
        {
            const string wandSign = "Wand_Wishing", ringSign = "Ring_Regeneration";
            foreach (bool bless in new[] { false, true })
            using (new SeededEngine(58)) {
                int mana, packSize;
                using (var game = HarnessBootstrap.Init(Root)) {
                    StartSage(game, 54);
                    var hero = game.Player;
                    var wand = hero.FindItem(wandSign);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, wandSign));
                    Assert.AreEqual(1, wand.Bonus);
                    var stylus = hero.FindItem("Stylus");
                    mana = hero.MPCur;
                    packSize = hero.Items.Count;
                    Assert.AreEqual(25, EffectsData.dbEffects[(int)EffectID.eid_Recharging].LevReq);
                    hero.SetSkill(SkillID.Sk_Spellcasting, 25);
                    Assert.AreEqual(25, hero.GetSkill(SkillID.Sk_Spellcasting));
                    QuestAcquisitionTests.Wish(hero, wand, "ring of regeneration", spendTurn: true);
                    Assert.AreEqual(0, wand.Bonus);
                    var recharge = hero.FindItem(OriginalScroll);
                    Rewrite(game, recharge, "Scroll_Recharging");
                    Assert.AreEqual("Scroll_Recharging", recharge.Entry.Sign);
                    Assert.AreEqual(ItemState.is_Normal, recharge.State);
                    if (bless) {
                        var other = hero.FindItem("Scroll_Blessing");
                        Assert.IsNotNull(other);
                        FieldPlay.UseScrollOn(game, other, EffectID.eid_Blessing, recharge);
                        Assert.AreEqual(ItemState.is_Blessed, recharge.State);
                    }
                    FieldPlay.UseScrollOn(game, recharge, EffectID.eid_Recharging, wand);
                    Assert.AreEqual(1, wand.Bonus);
                    Assert.AreSame(stylus, hero.FindItem("Stylus"));
                    Assert.AreEqual(bless ? 4 : 3, hero.Turn);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    CheckLoad();
                    var hero = game.Player;
                    var wand = hero.FindItem(wandSign);
                    Assert.AreEqual(1, wand.Bonus);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    QuestAcquisitionTests.Wish(hero, wand, "ring of regeneration", spendTurn: true);
                    Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, ringSign));
                    Assert.AreEqual(0, hero.FindItem(wandSign).Bonus);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Stylus"));
                    Assert.AreEqual(packSize + (bless ? 0 : 1), hero.Items.Count);
                    Assert.AreEqual(bless ? 5 : 4, hero.Turn);
                    Assert.AreEqual(mana, hero.MPCur);
                    Assert.AreEqual(1000, hero.Money);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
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

        // FORM-18. Use the scroll list and Spellcasting requirement from
        // SkillsWindow before answering the headless Writing prompt.
        [Test]
        public void SwitchBodies_WishGivesLodestoneButSkilledSageCanRewriteBothWays()
        {
            const string sign = "Scroll_BodiesSwitch";
            using (new SeededEngine(69)) {
                int originals, mana;
                using (var game = HarnessBootstrap.Init(Root)) {
                    StartSage(game);
                    var hero = game.Player;
                    var wand = TestWorld.SpawnItem(hero, "Wand_Wishing", 1, true);
                    wand.State = ItemState.is_Normal;
                    wand.Bonus = 2;
                    Assert.IsNull(hero.FindItem("Lodestone"));
                    GuideWishTests.Wish(hero, wand, "scroll of switch bodies", spendTurn: true);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Lodestone"));
                    Assert.IsNull(hero.FindItem(sign));

                    var entry = (NWR.Database.ItemEntry)game.FindDataEntry(sign);
                    CollectionAssert.Contains(GlobalVars.dbScrolls, entry.GUID);
                    Assert.AreEqual(EffectID.eid_SwitchBodies, entry.Effects[0].EffID);
                    int required = EffectsData.dbEffects[(int)entry.Effects[0].EffID].LevReq;
                    Assert.AreEqual(75, required);
                    Assert.Less(hero.GetSkill(SkillID.Sk_Spellcasting), required);
                    hero.SetSkill(SkillID.Sk_Spellcasting, required);
                    var paper = hero.FindItem(OriginalScroll);
                    originals = QuestAcquisitionTests.CountItems(hero, OriginalScroll);
                    mana = hero.MPCur;
                    int turn = hero.Turn;
                    Rewrite(game, paper, sign);
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.AreSame(paper, hero.FindItem(sign));
                    Assert.AreEqual(mana, hero.MPCur);
                    Assert.IsNull(hero.Memory.Find(sign));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var scroll = hero.FindItem(sign);
                    Assert.AreEqual(1, scroll.Count);
                    Assert.AreEqual(originals - 1, QuestAcquisitionTests.CountItems(hero, OriginalScroll));
                    Assert.AreEqual(75, hero.GetSkill(SkillID.Sk_Spellcasting));
                    Assert.AreEqual(1, hero.FindItem("Wand_Wishing").Bonus);
                    Assert.IsNull(hero.Memory.Find(sign));
                    int turn = hero.Turn;
                    Rewrite(game, scroll);
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.AreSame(scroll, hero.FindItem(RewrittenScroll));
                    Assert.IsNull(hero.FindItem(sign));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, RewrittenScroll));
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Stylus"));
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Writing));
                    Assert.AreEqual(mana, hero.MPCur);
                    Assert.IsNull(hero.FindItem(sign));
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

        // SHOP-06, #116. Check trader steps separately from the
        // inventory refresh. Neither Buy nor PayDebt itself changes the doors.
        internal static void StageCredit(Action prepareNames = null)
        {
            using (new SeededEngine(69))
            using (var game = HarnessBootstrap.Init(Root)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
                prepareNames?.Invoke();
                var hero = game.Player;
                var shield = VillageShop.FindArmor(game, VillageShop.NeedsBow(game));
                Assert.AreEqual("IronShield", shield.Entry.Sign);
                var seller = Merchant(hero);
                var shop = seller.FindHouse();
                ShopScenarios.CheckSmithyDoors(hero, shop, true);
                shield.Identified = true;
                Assert.IsTrue(hero.CanTake(shield, true) && hero.CanBuy(shield, seller));
                hero.Buy(shield, seller, true);
                Assert.AreSame(shield, hero.FindItem("IronShield"));
                Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(shield));
                CheckShieldBalance(hero, seller, 1000, 21888, 300);
                // Stage the inventory refresh. The SDL route checks the real one.
                shop.SwitchDoors(DoorState.Closed);
                ShopScenarios.CheckSmithyDoors(hero, shop, false);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ShieldSale_OffsetsOnlyTheBuyingSmithsDebtAndPaysTheSurplus()
        {
            StageCredit();
            using var game = HarnessBootstrap.Init(Root);
            // Compare partial repayment, exact settlement and cash back from
            // the same real credit purchase. Stage prior repayments only.
            foreach (int difference in new[] { 1, 0, -1 }) {
                game.LoadGame(Slot);
                CheckLoad();
                var hero = game.Player;
                var smith = Merchant(hero);
                var other = (NWCreature)hero.CurrentField.FindBuilding(44, 8).Holder;
                Assert.AreNotEqual(smith.Name, other.Name);
                hero.AddDebt(other.Name, 10);
                var shield = hero.FindItem("IronShield");
                Assert.IsTrue(shield.Ware && smith.CanBuy(shield, hero));
                int offer = shield.GetTradePrice(smith, hero);
                Assert.Greater(offer, 1);
                int balance = offer + difference;
                Assert.Less(balance, hero.GetDebt(smith.Name));
                hero.SubDebt(smith.Name, hero.GetDebt(smith.Name) - balance);
                int coins = hero.Money, till = smith.Money;
                smith.Buy(shield, hero, true);
                int surplus = Math.Max(-difference, 0);
                Assert.AreEqual(Math.Max(difference, 0), hero.GetDebt(smith.Name));
                Assert.AreEqual(10, hero.GetDebt(other.Name));
                Assert.AreEqual(coins + surplus, hero.Money);
                Assert.AreEqual(till - surplus, smith.Money);
                Assert.IsNull(hero.FindItem("IronShield"));
                Assert.AreSame(hero.CurrentField, shield.Owner);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void UnpaidShield_ReturningSmithEntersWithoutUnlockingEitherExit()
        {
            StageCredit();
            using var game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            var hero = game.Player;
            var smith = Merchant(hero);
            var shop = smith.FindHouse();
            // Stage the smith outside and free his door for the return step.
            smith.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, 25, 12, StaticData.MapArea, false, false);
            Assert.AreEqual(new ExtPoint(25, 12), smith.Location);
            hero.MoveTo(23, 12);
            hero.MoveTo(22, 12);
            Assert.AreEqual(new ExtPoint(22, 12), hero.Location);
            ShopScenarios.CheckSmithyDoors(hero, shop, false);

            ((TraderBrain)smith.Brain).StepTo(24, 12);
            Assert.AreEqual(new ExtPoint(24, 12), smith.Location);
            ShopScenarios.CheckSmithyDoors(hero, shop, false);
            ((TraderBrain)smith.Brain).StepTo(23, 12);
            Assert.AreEqual(new ExtPoint(23, 12), smith.Location);
            CheckShieldBalance(hero, smith, 1000, 21888, 300);
            ShopScenarios.CheckSmithyDoors(hero, shop, false);

            hero.PayDebt(smith);
            ((TraderBrain)smith.Brain).StepTo(24, 12);
            Assert.AreEqual(new ExtPoint(24, 12), smith.Location);
            ShopScenarios.CheckSmithyDoors(hero, shop, true);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void UnpaidShield_InteriorStepAndStationarySmithAcrossEquipmentAndPayment()
        {
            StageCredit();
            using (var game = HarnessBootstrap.Init(Root)) {
                game.LoadGame(Slot);
                CheckLoad();
                var hero = game.Player;
                var seller = Merchant(hero);
                CheckSmithyCredit(hero, 22, false, false);
                Assert.IsTrue(seller.FindHouse().Area.Contains(21, 12));
                ((TraderBrain)seller.Brain).StepTo(21, 12);
                CheckSmithyCredit(hero, 21, false, false);

                // A paid smith still opens his shop, even with an unrelated debt.
                var other = (NWCreature)hero.CurrentField.FindBuilding(44, 8).Holder;
                Assert.AreNotEqual(seller.Name, other.Name);
                hero.AddDebt(other.Name, 10);
                hero.PayDebt(seller);
                ((TraderBrain)seller.Brain).StepTo(22, 12);
                CheckSmithyCredit(hero, 22, false, true, paid: true);
                Assert.AreEqual(10, hero.GetDebt(other.Name));

                // The smith can still enter a closed shop from the street.
                hero.MoveTo(23, 12);
                Assert.AreEqual(new ExtPoint(23, 12), hero.Location);
                seller.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, 25, 12, StaticData.MapArea, false, false);
                Assert.AreEqual(new ExtPoint(25, 12), seller.Location);
                var shop = seller.FindHouse();
                shop.SwitchDoors(DoorState.Closed);
                ShopScenarios.CheckSmithyDoors(hero, shop, false);
                ((TraderBrain)seller.Brain).StepTo(24, 12);
                Assert.AreEqual(new ExtPoint(24, 12), seller.Location);
                ShopScenarios.CheckSmithyDoors(hero, shop, true);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }

            CheckShieldTurn(0, 22);
            CheckShieldTurn(7, 23);
        }

        internal static void CheckSmithyCredit(Player hero, int smithX, bool equipped, bool open, bool paid = false)
        {
            var seller = Merchant(hero);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(new ExtPoint(24, 12), hero.Location);
            Assert.AreEqual(equipped ? 39 : 38, hero.Turn);
            Assert.AreEqual(equipped, hero.FindItem("IronShield").InUse);
            CheckShieldBalance(hero, seller, paid ? 700 : 1000, paid ? 22188 : 21888, paid ? 0 : 300);
            ShopScenarios.CheckSmithyDoors(hero, seller.FindHouse(), open);
            Assert.AreEqual(new ExtPoint(smithX, 12), seller.Location);
        }

        private static void CheckShieldTurn(int seed, int smithX)
        {
            using (var game = HarnessBootstrap.Init(Root)) {
                game.LoadGame(Slot);
                CheckLoad();
                var hero = game.Player;
                CheckSmithyCredit(hero, 22, false, false);
                using (new SeededEngine(seed)) VillageShop.Equip(game, hero.FindItem("IronShield"), true);
                var seller = Merchant(hero);
                var doors = seller.FindHouse().Doors;
                Console.WriteLine("Shield seed {0}, smith {1}, doors {2}/{3}, debt {4}", seed, seller.Location,
                    doors[0].State, doors[1].State, hero.GetDebt(seller.Name));
                CheckSmithyCredit(hero, smithX, true, false);
                game.SaveGame(9);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(Root)) {
                game.LoadGame(9);
                CheckLoad();
                var hero = game.Player;
                CheckSmithyCredit(hero, smithX, true, false);
                var seller = Merchant(hero);
                hero.PayDebt(seller);
                CheckShieldBalance(hero, seller, 700, 22188, 0);
                seller.FindHouse().SwitchDoors(DoorState.Opened); // Inventory refresh after payment.
                CheckSmithyCredit(hero, smithX, true, true, paid: true);
                game.SaveGame(9);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(Root)) {
                game.LoadGame(9);
                CheckLoad();
                CheckSmithyCredit(game.Player, smithX, true, true, paid: true);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void UnpaidShield_WalkingAndPhasingPreserveDebtAndAllowRepayment()
        {
            using (new SeededEngine(69)) CheckSmithyExit("PickAxe", true);
        }

        // SHOP-07. Use the supplied tools on an intact, closed door.
        [Test]
        public void UnpaidShield_TunnelingAndPickPreserveBreachAndPursuit()
        {
            foreach (string tool in new[] { "PickAxe", "Wand_Tunneling" }) {
                using (new SeededEngine(69)) CheckSmithyExit(tool, false);
            }
        }

        private static void Breach(NWGameSpace game, Building shop, string tool, int direction)
        {
            var hero = game.Player;
            var seller = (NWCreature)shop.Holder;
            Item item;
            using (new SeededEngine(0)) item = TestWorld.SpawnItem(hero, tool, 1, true);
            bool wand = tool == "Wand_Tunneling";
            if (wand) item.Bonus = 2;
            var smith = seller.Location;
            int turn = hero.Turn;
            using (new SeededEngine(0)) {
                game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
                var prompt = (TestHost)GlobalVars.nwrHost;
                Assert.AreSame(item, prompt.PendingTarget.Source);
                prompt.AnswerDirection(direction);
                game.ProcessGameStep();
            }
            Assert.AreEqual(turn + 1, hero.Turn);
            if (direction == Directions.DtEast) Assert.AreEqual(smith, seller.Location);
            if (wand) Assert.AreEqual(1, item.Bonus);
            CheckExit(hero, shop, true);
            Console.WriteLine("Breach {0}, smith {1}, direction {2}", tool, smith, direction);
        }

        private static void CheckExit(Player hero, Building shop, bool breached)
        {
            // Use the grounded merchant for walkability while the buyer is phasing.
            var seller = (NWCreature)shop.Holder;
            int eastTile = breached ? PlaceID.pid_Undefined : PlaceID.pid_DoorE_Closed;
            Assert.AreEqual(2, shop.Doors.Count);
            foreach (var door in shop.Doors) {
                bool east = door.X == 24;
                Assert.AreEqual(DoorState.Closed, door.State);
                Assert.AreEqual(east ? eastTile : PlaceID.pid_DoorW_Closed,
                    hero.CurrentField.GetTile(door.X, door.Y).ForeBase);
                Assert.AreEqual(east && breached, seller.CanMove(hero.CurrentField, door.X, door.Y));
            }
        }

        // SHOP-08. Use the same credit, exit and pursuit as the loose shield.
        [Test]
        public void UnpaidShield_RedBagKeepsOneDebtAcrossExitAndReload()
        {
            using (new SeededEngine(69)) CheckSmithyExit("PickAxe", false, packed: true);
        }

        private static Item PackedShield(Player hero, NWCreature seller, int till)
        {
            var bag = hero.FindItem("RedBag");
            Assert.AreSame(hero, bag.Owner);
            Assert.AreEqual(1, bag.Contents.Count);
            var item = (Item)bag.Contents[0];
            Assert.AreSame(bag, item.Owner);
            Assert.AreEqual("IronShield", item.Entry.Sign);
            Assert.AreEqual(1, item.Count);
            Assert.IsTrue(item.Identified);
            Assert.IsNull(hero.FindItem("IronShield"));
            Assert.AreEqual(1000, hero.Money);
            Assert.AreEqual(till, seller.Money);
            Assert.AreEqual(300, hero.GetDebt(seller.Name));
            return item;
        }

        private static void CheckSmithyExit(string tool, bool phase, bool packed = false)
        {
            const string shield = "IronShield";
            const int price = 300, purse = 1000;
            var interior = new ExtPoint(23, 12);
            var door = new ExtPoint(24, 12);
            var wall = new ExtPoint(24, 11);
            var street = new ExtPoint(25, 12);
            var exit = phase ? new ExtPoint(25, 11) : street;
            string sellerName;
            int exitTurn, duration, till, vials, paidTill;
            using (var game = HarnessBootstrap.Init(Root)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
                var hero = game.Player;
                var stock = VillageShop.FindArmor(game, VillageShop.NeedsBow(game));
                Assert.AreEqual(shield, stock.Entry.Sign);
                Assert.AreEqual(door, hero.Location);
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                Assert.AreEqual(interior, hero.Location);
                var field = hero.CurrentField;
                var shop = field.FindBuilding(interior.X, interior.Y);
                var seller = Merchant(hero);
                sellerName = seller.Name;
                till = seller.Money;
                int buyTurn = hero.Turn;
                Assert.IsTrue(shop.Area.Contains(stock.PosX, stock.PosY));
                stock.Identified = true;
                Assert.AreEqual(price, stock.GetTradePrice(hero, seller));
                Assert.IsTrue(hero.CanTake(stock, true) && hero.CanBuy(stock, seller));
                hero.Buy(stock, seller, true);
                Assert.AreEqual(-1, field.Items.IndexOf(stock));
                Assert.AreSame(stock, hero.FindItem(shield));
                CheckShieldBalance(hero, seller, purse, till, price);
                if (packed) {
                    Item bag;
                    using (new SeededEngine(43)) bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    Assert.IsTrue(hero.PutInBag(bag, stock));
                    Assert.AreSame(stock, PackedShield(hero, seller, till));
                }
                Assert.AreEqual(buyTurn, hero.Turn);

                // The SDL trade refresh closes doors on credit. Stage that UI side effect for Tier B.
                shop.SwitchDoors(DoorState.Closed);
                Assert.AreEqual(PlaceID.pid_DoorE_Closed, field.GetTile(door.X, door.Y).ForeBase);
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                Assert.AreEqual(interior, hero.Location, "First attempt through the closed door");
                ShopScenarios.CheckSmithyDoors(hero, shop, false);
                vials = QuestAcquisitionTests.CountItems(hero, "Vial");
                if (phase) {
                    Assert.AreEqual(PlaceID.pid_WallE, field.GetTile(wall.X, wall.Y).ForeBase);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNorthEast);
                    Assert.AreEqual(interior, hero.Location, "Solid wall before Phasing");
                    var potion = TestWorld.SpawnItem(hero, "Potion_Phasing", 1, true);
                    potion.State = ItemState.is_Normal;
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
                    Assert.IsNull(hero.FindItem("Potion_Phasing"));
                    vials++;
                    Assert.AreEqual(vials, QuestAcquisitionTests.CountItems(hero, "Vial"));
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNorthEast);
                    Assert.AreEqual(wall, hero.Location);
                } else {
                    Breach(game, shop, tool, Directions.DtEast);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                    Assert.AreEqual(door, hero.Location);
                }
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                Assert.AreSame(field, hero.CurrentField);
                Assert.AreEqual(exit, hero.Location);
                Assert.IsFalse(hero.InRect(shop.Area));
                Assert.AreEqual(!phase, seller.IsAvailable(hero, true));
                var host = (TestHost)GlobalVars.nwrHost;
                if (!phase) {
                    Assert.AreEqual(door, seller.Location);
                    Assert.IsNotNull(seller.Brain.FindGoalByKind(GoalKind.gk_DebtTake));
                    QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                }
                Assert.AreEqual(phase ? null : seller, host.InventoryCollocutor);
                if (packed) Assert.AreSame(stock, PackedShield(hero, seller, till));
                else CheckShieldBalance(hero, seller, purse, till, price);
                exitTurn = hero.Turn;
                duration = hero.Effects.FindEffectByID(EffectID.eid_Phase)?.Duration ?? 0;
                Assert.AreEqual(phase, duration > 0);
                CheckExit(hero, shop, !phase);
                Console.WriteLine("Smithy {0} exit on turn {1}: {2} debt, purse {3}, till {4}",
                    phase ? "wall" : "door", exitTurn, price, purse, till);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(Root)) {
                game.LoadGame(Slot);
                CheckLoad();
                var hero = game.Player;
                var shop = hero.CurrentField.FindBuilding(interior.X, interior.Y);
                var seller = (NWCreature)shop.Holder;
                Assert.AreEqual(sellerName, seller.Name);
                Assert.AreEqual(exitTurn, hero.Turn);
                if (tool == "Wand_Tunneling") Assert.AreEqual(1, hero.FindItem(tool).Bonus);
                CheckExit(hero, shop, !phase);
                Assert.AreEqual(exit, hero.Location);
                Assert.AreEqual(duration, hero.Effects.FindEffectByID(EffectID.eid_Phase)?.Duration ?? 0);
                Assert.AreEqual(vials, QuestAcquisitionTests.CountItems(hero, "Vial"));
                if (packed) {
                    var item = PackedShield(hero, seller, till);
                    var bag = hero.FindItem("RedBag");
                    Assert.IsTrue(hero.TakeFromBag(bag, item));
                    Assert.AreEqual(0, bag.Contents.Count);
                    Assert.AreSame(item, hero.FindItem(shield));
                    Assert.AreEqual(exitTurn, hero.Turn);
                }
                CheckShieldBalance(hero, seller, purse, till, price);

                var host = (TestHost)GlobalVars.nwrHost;
                string demand = BaseLocale.GetStr(RS.rs_GiveMeTheMoney);
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                if (phase) {
                    Assert.IsFalse(seller.IsAvailable(hero, true));
                    Assert.IsNull(seller.Brain.FindGoalByKind(GoalKind.gk_DebtTake));
                    Assert.IsNull(host.InventoryCollocutor);
                    CollectionAssert.DoesNotContain(host.Messages, demand);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    Assert.AreEqual(street, hero.Location);
                    // Open a line of sight from outside the still-sealed shop.
                    Breach(game, shop, tool, Directions.DtWest);
                    Assert.IsTrue(seller.IsAvailable(hero, true));
                    var pursuit = seller.Brain.FindGoalByKind(GoalKind.gk_DebtTake) as DebtTakeGoal;
                    Assert.IsNotNull(pursuit);
                    Assert.AreSame(hero, pursuit.Debtor);
                    for (int wait = 0; wait < 4 && host.InventoryCollocutor == null; wait++) {
                        QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    }
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
                }
                Assert.AreEqual(door, seller.Location);
                Assert.AreSame(seller, host.InventoryCollocutor);
                CollectionAssert.Contains(host.Messages, demand);
                Assert.AreEqual(purse, hero.Money);
                Assert.AreEqual(price, hero.GetDebt(sellerName));

                // The till can change on a village restock. Measure the payment on this turn.
                int paymentTurn = hero.Turn;
                till = seller.Money;
                hero.PayDebt(host.InventoryCollocutor);
                CheckShieldBalance(hero, seller, purse - price, till + price, 0);
                Assert.AreEqual(paymentTurn, hero.Turn);
                Console.WriteLine("Smithy {0} repayment on turn {1}: purse {2}, till {3} to {4}",
                    phase ? "wall" : "door", paymentTurn, hero.Money, till, seller.Money);
                ((TraderBrain)seller.Brain).StepTo(23, 12);
                Assert.AreEqual(interior, seller.Location);
                Assert.AreEqual(PlaceID.pid_Undefined, hero.CurrentField.GetTile(door.X, door.Y).ForeBase);
                Assert.AreEqual(PlaceID.pid_DoorW, hero.CurrentField.GetTile(20, 11).ForeBase);
                paidTill = seller.Money;
                game.SaveGame(Slot);

                host.HideInventory();
                host.Messages.Clear();
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                Assert.IsNull(seller.Brain.FindGoalByKind(GoalKind.gk_DebtTake));
                Assert.IsNull(host.InventoryCollocutor);
                CollectionAssert.DoesNotContain(host.Messages, demand);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(Root)) {
                game.LoadGame(Slot);
                CheckLoad();
                var hero = game.Player;
                var seller = (NWCreature)hero.CurrentField.FindBuilding(interior.X, interior.Y).Holder;
                Assert.AreEqual(sellerName, seller.Name);
                Assert.AreEqual(street, hero.Location);
                CheckShieldBalance(hero, seller, purse - price, paidTill, 0);
                if (packed) Assert.AreEqual(0, hero.FindItem("RedBag").Contents.Count);
                Assert.AreEqual(PlaceID.pid_Undefined, hero.CurrentField.GetTile(door.X, door.Y).ForeBase);
                Assert.AreEqual(PlaceID.pid_DoorW, hero.CurrentField.GetTile(20, 11).ForeBase);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckShieldBalance(Player hero, NWCreature seller, int purse, int till, int debt)
        {
            var shield = hero.FindItem("IronShield");
            Assert.IsNotNull(shield);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "IronShield"));
            Assert.IsTrue(shield.Identified);
            Assert.AreSame(hero, shield.Owner);
            Assert.AreEqual(purse, hero.Money);
            Assert.AreEqual(till, seller.Money);
            Assert.AreEqual(debt, hero.GetDebt(seller.Name));
        }

        [Test]
        public void ShopCredit_TracksLiveDesktopLanguageChanges()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var seller = (NWCreature)hero.CurrentField.FindBuilding(44, 8).Holder;
            string english = seller.Name;
            int coins = hero.Money, till = seller.Money;
            var host = (TestHost)GlobalVars.nwrHost;
            var locale = new Locale();
            hero.AddDebt(english, 11);
            try {
                Assert.IsTrue(locale.SetLang("Русский"));
                host.LangExt = "ru";
                Assert.AreNotEqual(english, seller.Name);
                Assert.AreEqual(11, hero.GetDebt(seller.Name));
                var record = (Debt)hero.Memory.Find("Debt_" + seller.Name);
                Assert.AreEqual(seller.Name, record.Lender);
                hero.AddDebt(seller.Name, 7);
                Assert.AreEqual(18, hero.GetDebt(seller.Name));
                Assert.IsFalse(locale.SetLang("missing-language"));
                Assert.AreEqual(18, hero.GetDebt(seller.Name));
            } finally {
                host.LangExt = "en";
                Assert.IsTrue(locale.SetLang("English"));
            }
            Assert.AreEqual(english, seller.Name);
            Assert.AreEqual(18, hero.GetDebt(english));
            hero.PayDebt(seller);
            Assert.AreEqual(0, hero.GetDebt(english));
            Assert.AreEqual(coins - 18, hero.Money);
            Assert.AreEqual(till + 18, seller.Money);
        }

        [Test]
        public void Debt_StandaloneSerializationWithoutDatabase()
        {
            var db = GlobalVars.nwrDB;
            try {
                GlobalVars.nwrDB = null;
                foreach (var lender in new string[] { "купец Erik", null }) {
                    using var stream = new MemoryStream();
                    using var writer = new BinaryWriter(stream);
                    var debt = new Debt(null) { Lender = lender, Value = 23 };
                    debt.SaveToStream(writer, NWGameSpace.RGF_Version);
                    stream.Position = 0;
                    using var reader = new BinaryReader(stream);
                    var restored = new Debt(null);
                    restored.LoadFromStream(reader, NWGameSpace.RGF_Version);
                    Assert.AreEqual(lender ?? "", restored.Lender);
                    Assert.AreEqual(23, restored.Value);
                }
            } finally {
                GlobalVars.nwrDB = db;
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
