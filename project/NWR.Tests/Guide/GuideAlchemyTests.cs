using System;
using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class GuideAlchemyTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace LoadVillage(bool restoreFixture = true)
        {
            var game = HarnessBootstrap.Init(Root);
            if (restoreFixture) SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        private static Item Supply(Player player, string sign, ItemState state = ItemState.is_Normal)
        {
            var item = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            return item;
        }

        private static Item Mix(Player player, params Item[] selection)
        {
            using (var ingredients = new EntityList<Item>(null)) {
                foreach (var item in selection) {
                    Assert.IsTrue(item.Ingredient, item.Entry.Sign);
                    Assert.AreSame(player, item.Owner);
                    Assert.GreaterOrEqual(player.Items.IndexOf(item), 0);
                    ingredients.Add(item);
                }
                try {
                    return player.Craft.Alchemy(ingredients);
                } finally {
                    foreach (var item in selection) ingredients.Extract(item);
                }
            }
        }

        private static void AssertInventoryItem(Player player, Item item, string sign, ItemState state)
        {
            Assert.IsNotNull(item, sign);
            Assert.AreEqual(sign, item.Entry.Sign);
            Assert.AreEqual(state, item.State);
            Assert.AreEqual(1, item.Count);
            Assert.AreSame(player, item.Owner);
            Assert.GreaterOrEqual(player.Items.IndexOf(item), 0);
            Assert.AreSame(item, player.Space.FindEntity(item.UID), sign);
        }

        private static void AssertHealthyLog()
        {
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            StringAssert.DoesNotContain("Craft.alchemy():", File.ReadAllText(HarnessBootstrap.LogPath));
        }

        // Craft's later Endurance recipe needs no corpse. Keep a second
        // eligible food in the pack to detect accidental consumption.
        [Test]
        public void EnduranceWithoutCorpse_ConsumesOnlySelectedIngredientsAndSurvivesReload()
        {
            using (new SeededEngine(58)) {
                int count;
                using (var game = LoadVillage()) {
                    var player = game.Player;
                    Assert.IsNull(player.FindItem("Vial"));
                    var vial = Supply(player, "Vial");
                    var water = Supply(player, "Potion_DrinkingWater", ItemState.is_Blessed);
                    var mushroom = Supply(player, "GreenMushroom");
                    var spare = Supply(player, "RedMushroom");
                    count = player.Items.Count;
                    Assert.IsNull(player.FindItem("DeadBody"));
                    Assert.IsNull(player.FindItem("Potion_Endurance"));

                    var product = Mix(player, water, mushroom);

                    AssertHealthyLog();
                    Assert.AreSame(vial, product);
                    AssertInventoryItem(player, product, "Potion_Endurance", ItemState.is_Normal);
                    AssertInventoryItem(player, water, "Vial", ItemState.is_Normal);
                    AssertInventoryItem(player, spare, "RedMushroom", ItemState.is_Normal);
                    Assert.AreEqual(-1, player.Items.IndexOf(mushroom));
                    Assert.AreEqual(count - 1, player.Items.Count);
                    game.SaveGame(Slot);
                    AssertHealthyLog();
                }
                using (var game = LoadVillage(false)) {
                    var player = game.Player;
                    AssertInventoryItem(player, player.FindItem("Potion_Endurance"), "Potion_Endurance", ItemState.is_Normal);
                    AssertInventoryItem(player, player.FindItem("Vial"), "Vial", ItemState.is_Normal);
                    AssertInventoryItem(player, player.FindItem("RedMushroom"), "RedMushroom", ItemState.is_Normal);
                    Assert.IsNull(player.FindItem("Potion_DrinkingWater"));
                    Assert.IsNull(player.FindItem("GreenMushroom"));
                    Assert.AreEqual(count - 1, player.Items.Count);
                    AssertHealthyLog();
                }
            }
        }

        [Test]
        public void RejuvenationRequiresTwoIngredientsAndAnEmptyVial()
        {
            using (new SeededEngine(58))
            using (var game = LoadVillage()) {
                var player = game.Player;
                var host = (TestHost)GlobalVars.nwrHost;
                var cure = player.FindItem("Potion_Curing");
                var restore = Supply(player, "Potion_RestoreMagic");
                Assert.IsNotNull(cure);
                var cureState = cure.State;
                Assert.IsNull(player.FindItem("Vial"));

                Assert.IsNull(Mix(player, cure, restore));
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NoFreeVial));
                var vial = Supply(player, "Vial");
                int count = player.Items.Count;
                Assert.IsNull(Mix(player, restore));
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_IngredientsLack));
                AssertInventoryItem(player, cure, "Potion_Curing", cureState);
                AssertInventoryItem(player, restore, "Potion_RestoreMagic", ItemState.is_Normal);
                AssertInventoryItem(player, vial, "Vial", ItemState.is_Normal);
                Assert.AreEqual(count, player.Items.Count);

                Assert.AreSame(vial, Mix(player, cure, restore));
                AssertInventoryItem(player, vial, "Potion_Rejuvenation", ItemState.is_Normal);
                AssertInventoryItem(player, cure, "Vial", ItemState.is_Normal);
                AssertInventoryItem(player, restore, "Vial", ItemState.is_Normal);
                Assert.AreEqual(count, player.Items.Count);
                AssertHealthyLog();
            }
        }

        private static Item SupplyCorpse(NWGameSpace game, string sign)
        {
            var corpse = Supply(game.Player, "DeadBody");
            var creature = new NWCreature(game, null);
            creature.InitEx(game.FindDataEntry(sign).GUID, true, false);
            creature.State = CreatureState.Dead;
            corpse.Contents.Add(creature);
            return corpse;
        }

        // Independent examples for every remaining named recipe. Use the
        // reverse selection order for the corpse and water combinations.
        [Test]
        public void RemainingRecipes_ConsumeSelectedFoodAndLeaveRegisteredVials()
        {
            string[][] examples = {
                new[] { "Lycanthropy", "Potion_Transformation", "_Werewolf" },
                new[] { "Curing", "GnarledRoot" },
                new[] { "Speed", "_Blur" },
                new[] { "Blindness", "RedMushroom", "_IvyCreeper" },
                new[] { "Constitution", "BleachedRoot" },
                new[] { "Hallucination", "Potion_Mead", "SpeckledGrowth" },
                new[] { "Transformation", "_Morph" },
                new[] { "Depredation", "_Nymph" },
                new[] { "Translucence", "_Stalker" },
                new[] { "Venom", "_Glard" },
                new[] { "Paralysis", "_Homunculus" },
                new[] { "Experience", "_Wraith" },
                new[] { "DimensionSwitch", "_Breleor" }
            };
            using (new SeededEngine(58))
            foreach (var recipe in examples) {
                using (var game = LoadVillage()) {
                    var player = game.Player;
                    var vial = Supply(player, "Vial");
                    var ingredients = new System.Collections.Generic.List<Item>();
                    if (recipe[0] != "Lycanthropy")
                        ingredients.Add(Supply(player, "Potion_DrinkingWater"));
                    for (int i = 1; i < recipe.Length; i++) {
                        var sign = recipe[i];
                        ingredients.Add(sign.StartsWith("_") ? SupplyCorpse(game, sign.Substring(1)) : Supply(player, sign));
                    }
                    var potions = ingredients.FindAll(item => item.Kind == ItemKind.ik_Potion);
                    var result = Mix(player, ingredients.ToArray());
                    AssertHealthyLog();
                    Assert.AreSame(vial, result, recipe[0]);
                    AssertInventoryItem(player, result, "Potion_" + recipe[0], ItemState.is_Normal);
                    foreach (var item in ingredients) {
                        if (potions.Contains(item)) AssertInventoryItem(player, item, "Vial", ItemState.is_Normal);
                        else Assert.AreEqual(-1, player.Items.IndexOf(item), recipe[0]);
                    }
                }
            }
        }

        // The recipe and its blessing requirements come from Craft. The
        // Guide p. 46 describes Second Life without specifying a formula.
        [Test]
        public void SecondLife_RequiresBlessingAndConsumesCorpseAndPotionContents()
        {
            using (new SeededEngine(58))
            using (var game = LoadVillage()) {
                var player = game.Player;
                var host = (TestHost)GlobalVars.nwrHost;
                Assert.IsNull(player.FindItem("Vial"));
                var vial = Supply(player, "Vial");
                var corpse = SupplyCorpse(game, "LowerDwarf");
                var cure = player.FindItem("Potion_Curing");
                Assert.IsNotNull(cure);
                cure.State = ItemState.is_Blessed;
                var holyWater = Supply(player, "Potion_HolyWater");
                int count = player.Items.Count;

                Assert.AreSame(vial, Mix(player, holyWater, corpse, cure));
                AssertInventoryItem(player, vial, "Potion_Mystery", ItemState.is_Normal);
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_MixtureBubblesHorribly));
                AssertInventoryItem(player, corpse, "DeadBody", ItemState.is_Normal);
                Assert.AreEqual(1, corpse.Contents.Count);
                Assert.AreEqual("LowerDwarf", ((NWCreature)corpse.Contents[0]).Entry.Sign);
                AssertInventoryItem(player, cure, "Potion_Curing", ItemState.is_Blessed);
                AssertInventoryItem(player, holyWater, "Potion_HolyWater", ItemState.is_Normal);
                Assert.AreEqual(count, player.Items.Count);
                Assert.AreEqual(CreatureState.Alive, player.State);

                holyWater.State = ItemState.is_Blessed;
                var freshVial = Supply(player, "Vial");
                Assert.AreSame(freshVial, Mix(player, holyWater, corpse, cure));
                AssertInventoryItem(player, freshVial, "Potion_SecondLife", ItemState.is_Normal);
                AssertInventoryItem(player, vial, "Potion_Mystery", ItemState.is_Normal);
                AssertInventoryItem(player, cure, "Vial", ItemState.is_Normal);
                AssertInventoryItem(player, holyWater, "Vial", ItemState.is_Normal);
                Assert.AreEqual(-1, player.Items.IndexOf(corpse));
                Assert.AreEqual(count, player.Items.Count);

                Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                int turn = player.Turn;
                game.DoPlayerAction(CreatureAction.caItemUse, freshVial.UID);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, player.Turn);
                Assert.AreEqual(-1, player.Items.IndexOf(freshVial));
                Assert.AreEqual(count, player.Items.Count);
                Assert.IsNull(player.FindItem("Potion_SecondLife"));
                Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                AssertHealthyLog();
            }
        }

        // The skill menu hides Alchemy at zero. Compare the same Craft call
        // before training and after one or two actual Knowledge lessons.
        [Test]
        public void SecondLife_BrewsTwiceAcrossReloadWithZeroOneOrTwoAlchemyLessons()
        {
            for (int lessons = 0; lessons <= 2; lessons++) {
                using (new SeededEngine(69)) {
                    int turn;
                    using (var game = LoadVillage()) {
                        var hero = game.Player;
                        Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Alchemy));
                        hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 40, 11,
                            StaticData.MapArea, true, false);
                        for (int i = 0; i < lessons; i++) {
                            GuideProgressionTests.ReadFortressKnowledge(game, lessonSeed: 9);
                            Assert.AreEqual(i + 1, hero.GetSkill(SkillID.Sk_Alchemy));
                        }

                        var extra = Supply(hero, "RedMushroom");
                        var cure = hero.FindItem("Potion_Curing");
                        Assert.IsNotNull(cure);
                        cure.State = ItemState.is_Blessed;
                        var holy = Supply(hero, "Potion_HolyWater", ItemState.is_Blessed);
                        Supply(hero, "Vial");
                        BrewAndSpendProtection(game, cure, holy, extra);
                        Assert.AreEqual(3, QuestAcquisitionTests.CountItems(hero, "Vial"));
                        turn = hero.Turn;
                        game.SaveGame(Slot);
                        AssertHealthyLog();
                    }

                    using (var game = LoadVillage(false)) {
                        var hero = game.Player;
                        Assert.AreEqual("Viking", hero.Entry.Sign);
                        Assert.AreEqual(lessons, hero.GetSkill(SkillID.Sk_Alchemy));
                        Assert.AreEqual(turn, hero.Turn);
                        Assert.AreEqual(3, QuestAcquisitionTests.CountItems(hero, "Vial"));
                        var extra = hero.FindItem("RedMushroom");
                        AssertInventoryItem(hero, extra, "RedMushroom", ItemState.is_Normal);
                        var cure = Supply(hero, "Potion_Curing", ItemState.is_Blessed);
                        var holy = Supply(hero, "Potion_HolyWater", ItemState.is_Blessed);
                        var rat = SupplyCorpse(game, "Rat");
                        int hp = hero.HPCur;
                        // Select a non-exploding failed experiment.
                        Item mystery;
                        using (new SeededEngine(1))
                            mystery = Mix(hero, rat, cure, holy);
                        Assert.AreEqual(CreatureState.Alive, hero.State);
                        AssertInventoryItem(hero, mystery, "Potion_Mystery", ItemState.is_Normal);
                        Assert.AreEqual(hp, hero.HPCur);
                        Assert.AreEqual(turn, hero.Turn);
                        Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, "Vial"));
                        AssertInventoryItem(hero, cure, "Potion_Curing", ItemState.is_Blessed);
                        AssertInventoryItem(hero, holy, "Potion_HolyWater", ItemState.is_Blessed);
                        AssertInventoryItem(hero, rat, "DeadBody", ItemState.is_Normal);
                        Assert.AreEqual("Rat", ((NWCreature)rat.Contents[0]).Entry.Sign);

                        BrewAndSpendProtection(game, cure, holy, extra);
                        Assert.AreEqual(4, QuestAcquisitionTests.CountItems(hero, "Vial"));
                        Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Potion_Mystery"));
                        AssertHealthyLog();
                    }
                }
            }
        }

        private static void BrewAndSpendProtection(NWGameSpace game, Item cure, Item holy, Item extra)
        {
            var hero = game.Player;
            int turn = hero.Turn;
            var dwarf = SupplyCorpse(game, "LowerDwarf");
            var potion = Mix(hero, extra, dwarf, cure, holy);
            AssertInventoryItem(hero, potion, "Potion_SecondLife", ItemState.is_Normal);
            AssertInventoryItem(hero, extra, "RedMushroom", ItemState.is_Normal);
            AssertInventoryItem(hero, cure, "Vial", ItemState.is_Normal);
            AssertInventoryItem(hero, holy, "Vial", ItemState.is_Normal);
            Assert.AreEqual(-1, hero.Items.IndexOf(dwarf));
            Assert.AreEqual(turn, hero.Turn);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));

            game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.IsNull(hero.FindItem("Potion_SecondLife"));
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
            int hp = hero.HPCur;
            Assert.Greater(hp, 0);
            hero.ApplyDamage(hp, DamageKind.Physical, null, BaseLocale.GetStr(RS.rs_KilledByArrowTrap));
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(hp, hero.HPCur);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
        }

        [Test]
        public void WrongCorpse_TwoExplosionsSpendSecondLifeThenDropBothMixtures()
        {
            using (new SeededEngine(69))
            using (var game = LoadVillage()) {
                var hero = game.Player;
                var host = (TestHost)GlobalVars.nwrHost;
                var life = Supply(hero, "Potion_SecondLife");
                game.DoPlayerAction(CreatureAction.caItemUse, life.UID);
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
                var cure = hero.FindItem("Potion_Curing");
                Assert.IsNotNull(cure);
                cure.State = ItemState.is_Blessed;
                var holy = Supply(hero, "Potion_HolyWater", ItemState.is_Blessed);
                var rat = SupplyCorpse(game, "Rat");
                hero.HPCur = 1;

                Item first;
                using (new SeededEngine(58))
                    first = Mix(hero, rat, cure, holy);
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_Boom));
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_SecondLife));
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(1, hero.HPCur);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                AssertInventoryItem(hero, first, "Potion_Mystery", ItemState.is_Normal);
                Assert.IsNull(hero.FindItem("Vial"));
                Assert.AreEqual(1, hero.Turn);

                // The failed recipe kept all three ingredients. Try them again.
                var field = hero.CurrentField;
                var second = Supply(hero, "Vial");
                using (new SeededEngine(58))
                    Assert.AreSame(second, Mix(hero, rat, cure, holy));
                Assert.AreEqual("Potion_Mystery", second.Entry.Sign);
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_KilledByExperiment));
                Assert.AreEqual(CreatureState.Dead, hero.State);
                Assert.Less(hero.Turn, 0, "Death replaces the turn count with a negative timer");
                Assert.AreEqual(0, hero.Items.Count);
                foreach (var item in new[] { first, second, rat, cure, holy }) {
                    Assert.AreSame(field, item.Owner);
                    Assert.GreaterOrEqual(field.Items.IndexOf(item), 0);
                    Assert.AreEqual(hero.Location, item.Location);
                }
                AssertHealthyLog();
            }
        }

        [Test]
        public void SecondLife_SurvivesReloadAndPreventsExactlyOneFatalHit()
        {
            using (new SeededEngine(58)) {
                int inventoryCount;
                using (var game = LoadVillage()) {
                    var player = game.Player;
                    Assert.IsNull(player.FindItem("Vial"));
                    Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                    var vial = Supply(player, "Vial");
                    var corpse = SupplyCorpse(game, "LowerDwarf");
                    var cure = player.FindItem("Potion_Curing");
                    Assert.IsNotNull(cure);
                    cure.State = ItemState.is_Blessed;
                    var holyWater = Supply(player, "Potion_HolyWater", ItemState.is_Blessed);
                    inventoryCount = player.Items.Count - 1;

                    Assert.AreSame(vial, Mix(player, corpse, cure, holyWater));
                    AssertInventoryItem(player, vial, "Potion_SecondLife", ItemState.is_Normal);
                    AssertInventoryItem(player, cure, "Vial", ItemState.is_Normal);
                    AssertInventoryItem(player, holyWater, "Vial", ItemState.is_Normal);
                    Assert.IsNull(player.FindItem("DeadBody"));
                    Assert.AreEqual(inventoryCount, player.Items.Count);

                    int turn = player.Turn;
                    game.DoPlayerAction(CreatureAction.caItemUse, vial.UID);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, player.Turn);
                    Assert.IsNull(player.FindItem("Potion_SecondLife"));
                    Assert.AreEqual(inventoryCount, player.Items.Count);
                    Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                    game.SaveGame(Slot);
                    AssertHealthyLog();
                }

                using (var game = LoadVillage(false)) {
                    var player = game.Player;
                    var host = (TestHost)GlobalVars.nwrHost;
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                    Assert.IsNull(player.FindItem("Potion_SecondLife"));
                    Assert.AreEqual(inventoryCount, player.Items.Count);
                    var possessions = new Item[inventoryCount];
                    int vials = 0;
                    for (int i = 0; i < inventoryCount; i++) {
                        var item = player.Items[i];
                        possessions[i] = item;
                        if (item.Entry.Sign == "Vial") {
                            AssertInventoryItem(player, item, "Vial", ItemState.is_Normal);
                            vials++;
                        }
                    }
                    Assert.AreEqual(3, vials, "Two mixing vials and the vial returned by drinking");

                    string deathMessage = BaseLocale.GetStr(RS.rs_KilledByArrowTrap);
                    string protectionMessage = BaseLocale.GetStr(RS.rs_SecondLife);
                    int health = player.HPCur;
                    Assert.Greater(health, 1);
                    player.ApplyDamage(health - 1, DamageKind.Physical, null, deathMessage);
                    Assert.AreEqual(1, player.HPCur);
                    Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));

                    // The remake cancels fatal damage at current HP.
                    player.ApplyDamage(1, DamageKind.Physical, null, deathMessage);
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    Assert.AreEqual(1, player.HPCur);
                    Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                    CollectionAssert.Contains(host.Messages, protectionMessage);
                    CollectionAssert.DoesNotContain(host.Messages, deathMessage);
                    Assert.AreEqual(inventoryCount, player.Items.Count);
                    foreach (var item in possessions) {
                        Assert.AreSame(player, item.Owner, item.Entry.Sign);
                        Assert.GreaterOrEqual(player.Items.IndexOf(item), 0, item.Entry.Sign);
                    }

                    var field = player.CurrentField;
                    player.ApplyDamage(1, DamageKind.Physical, null, deathMessage);
                    Assert.AreEqual(CreatureState.Dead, player.State);
                    Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Immortal));
                    CollectionAssert.Contains(host.Messages, deathMessage);
                    Assert.AreEqual(0, player.Items.Count);
                    foreach (var item in possessions) {
                        Assert.AreSame(field, item.Owner, item.Entry.Sign);
                        Assert.GreaterOrEqual(field.Items.IndexOf(item), 0, item.Entry.Sign);
                        Assert.AreEqual(player.PosX, item.PosX, item.Entry.Sign);
                        Assert.AreEqual(player.PosY, item.PosY, item.Entry.Sign);
                    }
                    AssertHealthyLog();
                }
            }
        }
    }
}
