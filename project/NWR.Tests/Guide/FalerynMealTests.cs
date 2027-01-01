using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Effects;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class FalerynMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static Item Meal(NWGameSpace game)
        {
            var meal = TestWorld.SpawnItem(game.Player, "DeadBody", 1, true);
            var corpse = new NWCreature(game, null);
            corpse.InitEx(game.FindDataEntry("Faleryn").GUID, true, false);
            corpse.State = CreatureState.Dead;
            corpse.Turn = -10;
            meal.Contents.Add(corpse);
            return meal;
        }

        [Test]
        public void Faleryn_PackMealCannotBeEatenAgainAfterThePackDrops()
        {
            Check("pack");
        }

        [Test]
        public void Faleryn_FloorAndBagMealsDropGearAndLeaveOneBagAfterReload()
        {
            foreach (string source in new[] { "floor", "bag" }) Check(source);
        }

        private static void Check(string source)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            hero.Satiety = 1000;
            hero.Experience = 137;
            hero.Morality = 3;
            hero.SetSkill(SkillID.Sk_Alchemy, 2);
            // Keep the adjacent guard from picking up dropped equipment.
            var guard = (NWCreature)hero.CurrentField.FindCreature(hero.PosX + 1, hero.PosY);
            guard.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 50, "");
            var ring = TestWorld.SpawnItem(hero, "Ring_Immunity", 1, true);
            var ringState = source == "bag" ? ItemState.is_Cursed : ItemState.is_Normal;
            ring.State = ringState;
            VillageShop.Equip(game, ring, true);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
            var wand = TestWorld.SpawnItem(hero, "Wand_Restoration", 1, true);
            wand.State = ItemState.is_Normal;
            wand.Bonus = 3;
            bool held = source != "pack";
            if (held) VillageShop.Equip(game, wand, true);
            else Act(game, CreatureAction.caItemDrop, wand.UID);
            Assert.AreEqual(held, wand.InUse);
            var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
            Assert.IsTrue(hero.PutInBag(bag, hero.FindItem("Potion_Curing")));
            var meal = Meal(game);
            if (source == "bag") Assert.IsTrue(hero.PutInBag(bag, meal));
            if (source == "floor") Act(game, CreatureAction.caItemDrop, meal.UID);
            Assert.AreEqual(14, meal.Satiety);
            object owner = source == "floor" ? hero.CurrentField : source == "bag" ? bag : hero;
            Assert.AreSame(owner, meal.Owner);
            int before = hero.Satiety, level = hero.Level, max = hero.HPMax;
            Act(game, CreatureAction.caItemUse, meal.UID);
            CheckState("Faleryn", before + 13, 3);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            CheckState("Faleryn", before + 13, 3);

            // The form lasts until restoration. A wand left on this tile
            // remains usable even when the new body cannot pick it up.
            for (int i = 1; i <= 3; i++) {
                Act(game, CreatureAction.caWait, 0);
                CheckState("Faleryn", before + 13 - i, 3);
            }
            wand = held ? hero.FindItem("Wand_Restoration") : Drop("Wand_Restoration");
            Act(game, CreatureAction.caItemUse, wand.UID);
            CheckState("Viking", before + 9, 2);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            CheckState("Viking", before + 9, 2);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void CheckState(string form, int food, int charges)
            {
                Assert.AreEqual(form, hero.Entry.Sign);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(form == "Faleryn", hero.RestrictedForm);
                if (form == "Viking") Assert.AreEqual(max, hero.HPMax);
                Assert.AreEqual(food, hero.Satiety);
                Assert.AreEqual(137, hero.Experience);
                Assert.AreEqual(level, hero.Level);
                Assert.AreEqual(2, hero.GetSkill(SkillID.Sk_Alchemy));
                Assert.AreEqual(3, hero.Morality);
                Assert.AreEqual(held ? 1 : 0, hero.Items.Count);
                Assert.IsNull(hero.FindItem("DeadBody"));
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                Drop("LeatherArmor");
                Drop("Mace");
                Assert.AreEqual(ringState, Drop("Ring_Immunity").State);
                Drop("FoodRation");
                var equipped = hero.FindItem("Wand_Restoration");
                if (held) {
                    Drop("Wand_Restoration", 0);
                    Assert.AreSame(hero, equipped.Owner);
                    Assert.IsTrue(equipped.InUse);
                    Assert.AreSame(equipped, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                    Assert.AreEqual((int)BodypartType.bp_LHand, hero.Body.GetOccupiedPart(equipped).Type);
                    Assert.AreEqual(charges, equipped.Bonus);
                } else {
                    Assert.IsNull(equipped);
                    Assert.AreEqual(charges, Drop("Wand_Restoration").Bonus);
                }
                var droppedBag = Drop("RedBag");
                Assert.AreEqual(1, droppedBag.Contents.Count);
                Assert.AreSame(droppedBag, droppedBag.Contents[0].Owner);
                Assert.AreEqual("Potion_Curing", ((Item)droppedBag.Contents[0]).Entry.Sign);
            }

            Item Drop(string sign, int expected = 1)
            {
                var field = hero.CurrentField;
                Item found = null;
                int count = 0;
                for (int i = 0; i < field.Items.Count; i++) {
                    var item = field.Items[i];
                    if (item.Entry.Sign != sign || !item.Location.Equals(hero.Location)) continue;
                    Assert.AreSame(field, item.Owner);
                    Assert.IsFalse(item.InUse);
                    Assert.IsNull(hero.Body.GetOccupiedPart(item));
                    Assert.AreEqual(1, item.Count);
                    found = item;
                    count++;
                }
                Assert.AreEqual(expected, count, sign);
                return found;
            }
        }
    }
}
