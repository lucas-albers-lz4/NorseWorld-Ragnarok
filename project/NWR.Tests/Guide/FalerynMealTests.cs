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
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var meal = Meal(game);
            Assert.AreSame(game.Player, meal.Owner);
            int id = meal.CLSID;
            Assert.IsNull(game.Player.CurrentField.Items.FindByCLSID(id));
            Act(game, CreatureAction.caItemUse, meal.UID);
            Consumed();
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Consumed();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void Consumed()
            {
                Assert.IsNull(game.Player.FindItem("DeadBody"));
                Assert.IsNull(game.Player.CurrentField.Items.FindByCLSID(id));
            }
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
            ring.State = ItemState.is_Normal;
            VillageShop.Equip(game, ring, true);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
            var wand = TestWorld.SpawnItem(hero, "Wand_Restoration", 1, true);
            wand.State = ItemState.is_Normal;
            wand.Bonus = 3;
            VillageShop.Equip(game, wand, true);
            Assert.IsTrue(wand.InUse);
            var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
            Assert.IsTrue(hero.PutInBag(bag, hero.FindItem("Potion_Curing")));
            var meal = Meal(game);
            if (source == "bag") Assert.IsTrue(hero.PutInBag(bag, meal));
            if (source == "floor") Act(game, CreatureAction.caItemDrop, meal.UID);
            Assert.AreEqual(14, meal.Satiety);
            Assert.AreSame(source == "floor" ? (object)hero.CurrentField : bag, meal.Owner);
            int before = hero.Satiety;
            Act(game, CreatureAction.caItemUse, meal.UID);
            CheckDrops();
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            CheckDrops();

            // #102 concerns potion forms. Record what the corpse currently does
            // to progress and recovery without prescribing the same rules.
            Console.WriteLine($"{source}: satiety {before} to {hero.Satiety}, XP 137 to {hero.Experience}, " +
                $"Alchemy 2 to {hero.GetSkill(SkillID.Sk_Alchemy)}, morality 3 to {hero.Morality}");
            Act(game, CreatureAction.caItemPickup, Drop("Wand_Restoration").UID);
            Console.WriteLine("Recovered wand: " + (hero.FindItem("Wand_Restoration") != null));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void CheckDrops()
            {
                Assert.AreEqual("Faleryn", hero.Entry.Sign);
                Assert.AreEqual(0, hero.Items.Count);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                Drop("DeadBody", 0);
                Drop("LeatherArmor");
                Drop("Mace");
                Drop("Ring_Immunity");
                Drop("FoodRation");
                Assert.AreEqual(3, Drop("Wand_Restoration").Bonus);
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
