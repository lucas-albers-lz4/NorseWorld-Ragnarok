using System;
using System.IO;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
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

        private static void Fill(NWGameSpace game, int x, int y, string expected)
        {
            var player = game.Player;
            var vial = player.FindItem("Vial");
            AssertInventoryItem(player, vial, "Vial", ItemState.is_Normal);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(player, "Vial"));
            var host = (TestHost)GlobalVars.nwrHost;
            FieldPlay.RequireControl(game);
            int turn = player.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, vial.UID);
            Assert.IsNotNull(host.PendingTarget);
            Assert.AreSame(vial, host.PendingTarget.Source);
            Assert.AreEqual(EffectID.eid_FillVial, host.PendingTarget.EffID);
            var source = new ExtPoint(x, y);
            Assert.IsTrue(player.IsNear(source));
            host.AnswerPlace(source);
            Assert.IsNull(host.PendingTarget);
            game.ProcessGameStep();
            FieldPlay.RequireSurvival(player, turn);
            Assert.AreEqual(turn + 1, player.Turn);
            AssertInventoryItem(player, vial, expected, ItemState.is_Normal);
            Console.WriteLine("Vial at {0},{1} on turn {2} became {3}", x, y, player.Turn, vial.Entry.Sign);
            AssertHealthyLog();
        }

        // MIX-07. Stage the Flask and the two positions in Mimer's Realm.
        [Test]
        public void VillageAndMimerWells_FillAVialButNotAFlask()
        {
            foreach (bool mimer in new[] { false, true }) {
                using (new SeededEngine(58)) {
                    int turn;
                    ExtPoint well;
                    using (var game = LoadVillage()) {
                        var hero = game.Player;
                        Assert.IsNull(hero.FindItem("Vial"));
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
                        var flask = Supply(hero, "Flask");
                        var host = (TestHost)GlobalVars.nwrHost;
                        if (mimer) {
                            hero.TransferTo(GlobalVars.Layer_Midgard, 5, 2, 53, 2, StaticData.MapArea, true, false);
                            Assert.AreEqual(PlaceID.pid_Water, hero.CurrentField.GetTile(54, 2).BackBase);
                            host.Messages.Clear();
                            Fill(game, 54, 2, "Vial");
                            CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_WaterSourceNotFound));
                            hero.TransferTo(GlobalVars.Layer_Midgard, 5, 2, 38, 10, StaticData.MapArea, true, false);
                        } else {
                            QuestAcquisitionTests.WalkTo(hero, 46, 12, 64);
                        }
                        well = mimer ? game.MimerWellEntrance.Location : new ExtPoint(46, 11);
                        Assert.AreEqual(PlaceID.pid_Well, hero.CurrentField.GetTile(well.X, well.Y).ForeBase);
                        Assert.IsTrue(hero.IsNear(well));
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, flask.UID);
                        Assert.IsNull(host.PendingTarget);
                        AssertInventoryItem(hero, flask, "Flask", ItemState.is_Normal);
                        Assert.IsNull(hero.FindItem("Potion_DrinkingWater"));
                        Fill(game, well.X, well.Y, "Potion_DrinkingWater");
                        turn = hero.Turn;
                        game.SaveGame(Slot);
                        AssertHealthyLog();
                    }
                    using (var game = LoadVillage(false)) {
                        var hero = game.Player;
                        Assert.AreEqual(turn, hero.Turn);
                        Assert.AreEqual(mimer ? GlobalVars.Land_MimerRealm : GlobalVars.Land_Village, hero.CurrentField.LandID);
                        Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                        Assert.IsTrue(hero.IsNear(well));
                        Assert.AreEqual(PlaceID.pid_Well, hero.CurrentField.GetTile(well.X, well.Y).ForeBase);
                        if (mimer) Assert.AreEqual(well, game.MimerWellEntrance.Location);
                        AssertInventoryItem(hero, hero.FindItem("Flask"), "Flask", ItemState.is_Normal);
                        var water = hero.FindItem("Potion_DrinkingWater");
                        AssertInventoryItem(hero, water, "Potion_DrinkingWater", ItemState.is_Normal);
                        Assert.IsNull(hero.FindItem("Vial"));
                        Assert.IsNull(hero.FindItem("Potion_Curing"));
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, water.UID);
                        Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
                        Assert.IsNull(hero.FindItem("Potion_DrinkingWater"));
                        AssertHealthyLog();
                    }
                }
            }
        }

        private static void LakeDrink(NWGameSpace game, int x, int y, string sign)
        {
            var hero = game.Player;
            var lake = (NWTile)hero.CurrentField.GetTile(x, y);
            Assert.AreEqual(PlaceID.pid_Liquid, lake.BackBase);
            int liquid = game.FindDataEntry(sign).GUID;
            Assert.AreEqual(liquid, lake.Lake_LiquidID);
            Assert.IsNull(hero.FindItem(sign));
            Fill(game, x, y, sign);
            Assert.IsNull(hero.FindItem("Vial"));
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem(sign).UID);
            Assert.IsNull(hero.FindItem(sign));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
            Assert.AreEqual(PlaceID.pid_Liquid, lake.BackBase);
            Assert.AreEqual(liquid, lake.Lake_LiquidID);
        }

        // MIX-09. The cursed scroll and selected seed land the Viking in
        // Alfheim. The driver knows which banks reach the three potions.
        [Test]
        public void Alfheim_RecycleOneVialToLearnThreePowersAndReturnHome()
        {
            using (new SeededEngine(58)) {
                int turn;
                using (var game = LoadVillage()) {
                    var hero = game.Player;
                    Assert.IsNull(hero.FindItem("Vial"));
                    var scroll = Supply(hero, "Scroll_Traveling", ItemState.is_Cursed);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, scroll.UID);
                    Assert.AreEqual(GlobalVars.Land_Alfheim, hero.CurrentField.LandID);
                    Assert.IsNull(hero.FindItem("Scroll_Traveling"));
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_MusicalAcuity));
                    Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Diagnosis));
                    Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Terraforming));
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Acid));
                    QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    QuestAcquisitionTests.WalkTo(hero, 27, 16, 64);
                    LakeDrink(game, 28, 16, "Potion_Music");
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_MusicalAcuity));
                    QuestAcquisitionTests.WalkTo(hero, 14, 14, 64);
                    LakeDrink(game, 13, 14, "Potion_Diagnosis");
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Diagnosis));
                    LakeDrink(game, 14, 15, "Potion_Geology");
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Terraforming));
                    turn = hero.Turn;
                    game.SaveGame(Slot);
                    AssertHealthyLog();
                }
                using (var game = LoadVillage(false)) {
                    var hero = game.Player;
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.AreEqual(GlobalVars.Land_Alfheim, hero.CurrentField.LandID);
                    Assert.AreSame(hero, hero.CurrentField.FindCreature(14, 14));
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_MusicalAcuity));
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Diagnosis));
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Terraforming));
                    LakeDrink(game, 14, 15, "Potion_Geology");
                    Assert.AreEqual(2, hero.GetSkill(SkillID.Sk_Terraforming));

                    // Supply only the instrument for the return journey.
                    var ocarina = Supply(hero, "GlassOcarina");
                    var host = (TestHost)GlobalVars.nwrHost;
                    game.DoPlayerAction(CreatureAction.caItemUse, ocarina.UID);
                    Assert.IsNotNull(host.PendingTarget);
                    Assert.AreSame(ocarina, host.PendingTarget.Source);
                    host.AnswerLand(GlobalVars.Land_Village);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 3, hero.Turn);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                    Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                    Assert.AreSame(ocarina, hero.FindItem("GlassOcarina"));
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
                    Console.WriteLine("Alfheim return on turn {0}, Terraforming {1}", hero.Turn,
                        hero.GetSkill(SkillID.Sk_Terraforming));
                    AssertHealthyLog();
                }
            }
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
