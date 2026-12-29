using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RechargingTests
    {
        private static Item Supply(Player hero, string sign, int bonus = 0)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            item.Bonus = bonus;
            return item;
        }

        private static void Drink(NWGameSpace game, Item potion)
        {
            var hero = game.Player;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(-1, hero.Items.IndexOf(potion));
        }

        private static void CheckCharges(Player hero, int fire, int wishing, int tools)
        {
            Assert.AreEqual(fire, hero.FindItem("Wand_Fire").Bonus);
            Assert.AreEqual(wishing, hero.FindItem("Wand_Wishing").Bonus);
            Assert.AreEqual(tools, hero.FindItem("BarbedWhip").Bonus);
            Assert.AreEqual(tools, hero.FindItem("WoodenFlute").Bonus);
            Assert.AreEqual(2, hero.FindItem("FlintKnife").Bonus);
            var bag = hero.FindItem("RedBag");
            Assert.AreEqual(1, bag.Contents.Count);
            var packed = (Item)bag.Contents[0];
            Assert.AreSame(bag, packed.Owner);
            Assert.AreEqual("Wand_Ice", packed.Entry.Sign);
            Assert.AreEqual(7, packed.Bonus);
        }

        // Characterize C# charge changes with a supplied kit. The village
        // Viking drinks the starting cure either before the read or after reload.
        private static void ReadAfterMead(bool cureFirst)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (new SeededEngine(58)) {
                int fire, wishing = cureFirst ? 3 : 0, tools = cureFirst ? 6 : 0;
                using (var game = HarnessBootstrap.Init(root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var target = Supply(hero, "Wand_Fire", 12);
                    Supply(hero, "Wand_Wishing", 3);
                    Supply(hero, "BarbedWhip", 6);
                    Supply(hero, "WoodenFlute", 6);
                    Supply(hero, "FlintKnife", 2);
                    var bag = Supply(hero, "RedBag");
                    Assert.IsTrue(hero.PutInBag(bag, Supply(hero, "Wand_Ice", 7)));
                    var scroll = Supply(hero, "Scroll_Recharging");

                    Drink(game, Supply(hero, "Potion_Mead"));
                    Assert.IsTrue(hero.Confused);
                    if (cureFirst) Drink(game, hero.FindItem("Potion_Curing"));
                    Assert.AreEqual(!cureFirst, hero.Confused);
                    CheckCharges(hero, 12, 3, 6);
                    FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, target);
                    Assert.IsNull(hero.FindItem("Scroll_Recharging"));
                    fire = target.Bonus;
                    if (cureFirst) Assert.That(fire - 12, Is.InRange(5, 15));
                    else Assert.AreEqual(0, fire);
                    CheckCharges(hero, fire, wishing, tools);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.AreEqual(!cureFirst, hero.Confused);
                    Assert.IsNull(hero.FindItem("Scroll_Recharging"));
                    CheckCharges(hero, fire, wishing, tools);
                    if (!cureFirst) Drink(game, hero.FindItem("Potion_Curing"));
                    Assert.IsFalse(hero.Confused);
                    Assert.IsNull(hero.FindItem("Potion_Curing"));

                    // Recharging also revives an empty wand before it is used.
                    var wand = hero.FindItem("Wand_Wishing");
                    FieldPlay.UseScrollOn(game, Supply(hero, "Scroll_Recharging"), EffectID.eid_Recharging, wand);
                    CheckCharges(hero, fire, wishing + 1, tools);
                    Assert.IsNull(hero.FindItem("Amulet_SertrudEye"));
                    QuestAcquisitionTests.Wish(hero, wand, "amulet of Sertrud Eye", spendTurn: true);
                    Assert.IsNotNull(hero.FindItem("Amulet_SertrudEye"));
                    CheckCharges(hero, fire, wishing, tools);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void CureBeforeReading_AddsChargesOnlyToSelectedWand()
        {
            ReadAfterMead(true);
        }

        [Test]
        public void ConfusedReading_DrainsLooseWandsAndToolsButSpareInBagSurvives()
        {
            ReadAfterMead(false);
        }

        // BUILD-02. Supply a one-charge wand and a normal scroll in the village.
        private static void TrySpentWand(bool rechargeFirst)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            const string wandSign = "Wand_Wishing";
            const string scrollSign = "Scroll_Recharging";
            const string ringSign = "Ring_Regeneration";
            const string wish = "ring of regeneration";
            string root = AppDomain.CurrentDomain.BaseDirectory;
            using (new SeededEngine(58)) {
                using (var game = HarnessBootstrap.Init(root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.IsNull(hero.FindItem(wandSign));
                    Assert.IsNull(hero.FindItem(ringSign));
                    Supply(hero, scrollSign);
                    var wand = Supply(hero, wandSign, 1);
                    QuestAcquisitionTests.Wish(hero, wand, wish, spendTurn: true);
                    Assert.AreSame(wand, hero.FindItem(wandSign));
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var host = (TestHost)GlobalVars.nwrHost;
                    var wand = hero.FindItem(wandSign);
                    var scroll = hero.FindItem(scrollSign);
                    Assert.IsNotNull(wand);
                    Assert.IsNotNull(scroll);
                    Assert.AreEqual(0, wand.Bonus);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    Assert.IsNull(host.PendingInput);

                    if (rechargeFirst) {
                        FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, wand);
                        Assert.AreEqual(1, wand.Bonus);
                        Assert.AreSame(wand, hero.FindItem(wandSign));
                        QuestAcquisitionTests.Wish(hero, wand, wish, spendTurn: true);
                        Assert.AreSame(wand, hero.FindItem(wandSign));
                    } else {
                        FieldPlay.RequireControl(game);
                        int turn = hero.Turn;
                        game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                        game.ProcessGameStep();
                        FieldPlay.RequireSurvival(hero, turn);
                        Assert.AreEqual(turn + 1, hero.Turn);
                        CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NoCharges));
                        Assert.IsNull(hero.FindItem(wandSign));
                        Assert.AreSame(scroll, hero.FindItem(scrollSign));
                    }
                    Assert.IsNull(host.PendingInput);
                    Assert.AreEqual(rechargeFirst ? 2 : 1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var wand = hero.FindItem(wandSign);
                    FieldPlay.RequireSurvival(hero, hero.Turn);
                    Assert.AreEqual(rechargeFirst ? 2 : 1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    Assert.AreEqual(rechargeFirst ? 0 : 1, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    Assert.AreEqual(rechargeFirst ? 1 : 0, QuestAcquisitionTests.CountItems(hero, wandSign));
                    if (wand != null) Assert.AreEqual(0, wand.Bonus);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void SpentWishingWand_RechargeRestoresWishButEmptyActivationDestroysWand()
        {
            TrySpentWand(rechargeFirst: true);
            TrySpentWand(rechargeFirst: false);
        }
    }
}
