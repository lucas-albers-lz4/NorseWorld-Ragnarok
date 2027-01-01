using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class WishArmorTests
    {
        private static void Check(Player hero, int baseline, bool worn)
        {
            var togs = hero.FindItem("GoldenTogs");
            var strap = hero.FindItem("ChinStrap");
            Assert.AreEqual(BodypartType.bp_None, strap.EquipmentKind);
            Assert.IsFalse(hero.CanBeUsed(strap));
            Assert.IsFalse(strap.InUse);
            Assert.IsNull(hero.Body.GetOccupiedPart(strap));
            Assert.AreEqual(BodypartType.bp_Body, togs.EquipmentKind);
            Assert.AreEqual(worn, togs.InUse);
            Assert.AreSame(worn ? togs : null, hero.GetItemByEquipmentKind(BodypartType.bp_Body));
            Assert.AreEqual(baseline + (worn ? 1 : 0), hero.ArmorClass);
            foreach (var item in new[] { togs, strap }) {
                Assert.AreEqual(ItemState.is_Normal, item.State);
                Assert.IsFalse(item.Identified, item.Entry.Sign);
                Assert.AreEqual(item.Entry.Name, item.GetName(false));
            }
        }

        // The guide describes a first-combat reveal, -50 AC and three dispels.
        [Test]
        public void TabooArmorShowsItsNameBeforeCombatAndOnlyTheTogsCanBeWorn()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var wand = PickUpWand(hero, 56);
            DisruptionHornTests.Chamber(game);
            int baseline = hero.ArmorClass;
            foreach (string sign in new[] { "WarVest", "KnowledgeHelm" }) {
                Wish(hero, wand, game.FindDataEntry(sign).Name, spendTurn: true);
                Assert.IsNull(hero.FindItem(sign));
            }
            Assert.AreEqual(1, CountItems(hero, "GoldenTogs"));
            Assert.AreEqual(1, CountItems(hero, "ChinStrap"));
            var strap = hero.FindItem("ChinStrap");
            Check(hero, baseline, false);
            var head = hero.GetItemByEquipmentKind(BodypartType.bp_Head);
            Act(game, CreatureAction.caItemWear, strap.UID);
            Assert.AreSame(head, hero.GetItemByEquipmentKind(BodypartType.bp_Head));
            Check(hero, baseline, false);
            VillageShop.Equip(game, hero.FindItem("GoldenTogs"), true);
            Check(hero, baseline, true);

            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            hero.ToHit = 200;
            rat.HPCur = 1;
            using (new SeededEngine(12))
                Act(game, CreatureAction.caAttackMelee, Directions.DtWest);
            Assert.AreEqual(CreatureState.Dead, rat.State);
            Check(hero, baseline, true);
            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Check(hero, baseline, true);
            VillageShop.Equip(game, hero.FindItem("GoldenTogs"), false);
            Check(hero, baseline, false);

            // An actual curse from a confused reading prevents removal. One
            // ordinary reading is sufficient to undo it on both substitutes.
            VillageShop.Equip(game, hero.FindItem("GoldenTogs"), true);
            wand = hero.FindItem("Wand_Wishing");
            string scroll = game.FindDataEntry("Scroll_DispelHex").Name;
            Wish(hero, wand, scroll, spendTurn: true);
            Wish(hero, wand, scroll, spendTurn: true);
            hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 1, "");
            Assert.IsTrue(hero.Confused);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_DispelHex").UID);
            Assert.IsFalse(hero.Confused);
            game.SaveGame(10);
            game.LoadGame(10);
            hero = game.Player;
            var togs = hero.FindItem("GoldenTogs");
            Assert.AreEqual(ItemState.is_Cursed, togs.State);
            Assert.AreEqual(ItemState.is_Cursed, hero.FindItem("ChinStrap").State);
            Act(game, CreatureAction.caItemRemove, togs.UID);
            Assert.IsTrue(togs.InUse);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_DispelHex").UID);
            Assert.IsNull(hero.FindItem("Scroll_DispelHex"));
            Check(hero, baseline, true);
            VillageShop.Equip(game, togs, false);
            game.SaveGame(10);
            game.LoadGame(10);
            Check(game.Player, baseline, false);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
