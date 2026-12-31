using System;
using NUnit.Framework;
using BSLib;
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
    // Ragnarok Strategy Guide, printed pp. 33–34 and 46–47.
    [TestFixture]
    public class GuideProgressionTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private static TestHost Host => (TestHost)GlobalVars.nwrHost;

        private static NWGameSpace Load()
        {
            var game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            return game;
        }

        private static void SupplyAndDrink(NWGameSpace game, string sign)
        {
            var player = game.Player;
            var potion = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(potion, sign);
            potion.State = ItemState.is_Normal;
            int turn = player.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, player.Turn);
            Assert.AreEqual(CreatureState.Alive, player.State);
            Assert.AreEqual(-1, player.Items.IndexOf(potion));
            Assert.IsNotNull(player.FindItem("Vial"));
        }

        // Fuzz replay 100851357. The potion supplies its skill ID through
        // the item database, without a target or a skill-selection prompt.
        [Test]
        public void AnimationPotion_GrantsItsConfiguredSkillAndLeavesAVialAfterReload()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (new SeededEngine(58)) {
                using (var game = Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Animation));
                    Assert.IsNull(hero.FindItem("Vial"));
                    SupplyAndDrink(game, "Potion_Animation");
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Animation));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(1, hero.Turn);
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Animation));
                    Assert.IsNull(hero.FindItem("Potion_Animation"));
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void CheckStartingSpecialty(Player player, string hero, string armor,
            int alchemy, int writing, int spellcasting)
        {
            Assert.AreEqual(hero, player.Entry.Sign);
            Assert.AreEqual(alchemy, player.GetSkill(SkillID.Sk_Alchemy));
            Assert.AreEqual(writing, player.GetSkill(SkillID.Sk_Writing));
            Assert.AreEqual(spellcasting, player.GetSkill(SkillID.Sk_Spellcasting));
            Assert.AreEqual(writing == 1, player.FindItem("Stylus") != null);
            Assert.AreEqual(spellcasting == 1 ? 5 : 0, player.MPMax);
            Assert.IsNotNull(player.FindItem(armor));
        }

        private static void CheckLevelUp(string hero, string armor, int alchemy, int writing, int spellcasting)
        {
            using (new SeededEngine(58)) {
                const int levelElevenXP = 16964;
                int maxHealth;
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.InitBegin();
                    game.SelectHero(hero, "Progression " + hero);
                    game.InitEnd();
                    var player = game.Player;
                    Assert.AreEqual(0, player.Turn);
                    Assert.AreEqual(10, player.Level);
                    Assert.AreEqual(0, player.Experience);
                    CheckStartingSpecialty(player, hero, armor, alchemy, writing, spellcasting);
                    var startingArmor = player.FindItem(armor);
                    game.DoPlayerAction(CreatureAction.caItemWear, startingArmor.UID);
                    game.ProcessGameStep();
                    Assert.IsTrue(startingArmor.InUse);

                    // Stage XP near the threshold so ordinary potion use crosses it.
                    player.Experience = levelElevenXP - 2;
                    player.HPCur = player.HPMax_Renamed - 5;
                    int oldMaxHealth = player.HPMax_Renamed;
                    SupplyAndDrink(game, "Potion_Experience");
                    Assert.AreEqual(levelElevenXP - 1, player.Experience);
                    Assert.AreEqual(10, player.Level);
                    Assert.AreEqual(oldMaxHealth, player.HPMax_Renamed);
                    Assert.Less(player.HPCur, oldMaxHealth);

                    SupplyAndDrink(game, "Potion_Experience");
                    Assert.AreEqual(levelElevenXP, player.Experience);
                    Assert.AreEqual(11, player.Level);
                    maxHealth = player.HPMax_Renamed;
                    Assert.That(maxHealth - oldMaxHealth, Is.InRange(7, 11));
                    Assert.AreEqual(maxHealth, player.HPCur);
                    Assert.IsTrue(startingArmor.InUse);
                    CheckStartingSpecialty(player, hero, armor, alchemy, writing, spellcasting);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(11, player.Level);
                    Assert.AreEqual(levelElevenXP, player.Experience);
                    Assert.AreEqual(maxHealth, player.HPMax_Renamed);
                    Assert.AreEqual(maxHealth, player.HPCur);
                    CheckStartingSpecialty(player, hero, armor, alchemy, writing, spellcasting);
                    Assert.IsTrue(player.FindItem(armor).InUse);
                    if (spellcasting > 0) {
                        Assert.AreEqual(5, player.MPCur);
                        game.DoPlayerAction(CreatureAction.caSpellUse, (int)EffectID.eid_SetRecall);
                        game.ProcessGameStep();
                        Assert.AreEqual(4, player.MPCur);
                        Assert.IsNotNull(player.Memory.Find("RecallPos"));
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void AlchemistSageAndConjurer_LevelUpAndRetainStartingSpecialties()
        {
            CheckLevelUp("Alchemist", "LeatherArmor", alchemy: 1, writing: 0, spellcasting: 0);
            CheckLevelUp("Sage", "GreyCloak", alchemy: 0, writing: 1, spellcasting: 0);
            CheckLevelUp("Conjurer", "GreyCloak", alchemy: 0, writing: 0, spellcasting: 1);
        }

        internal static void ReadFortressKnowledge(NWGameSpace game, int lessonSeed)
        {
            var hero = game.Player;
            // A Conjurer may already carry a randomly generated Knowledge scroll.
            int carried = QuestAcquisitionTests.CountItems(hero, "Scroll_Knowledge");
            var scroll = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry("Scroll_Knowledge").GUID);
            Assert.IsNotNull(scroll);
            QuestAcquisitionTests.WalkTo(hero, scroll.PosX, scroll.PosY);
            QuestAcquisitionTests.Collect(hero, scroll);
            int turn = hero.Turn;
            using (new SeededEngine(lessonSeed))
                game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(-1, hero.Items.IndexOf(scroll));
            Assert.AreEqual(carried, QuestAcquisitionTests.CountItems(hero, "Scroll_Knowledge"));
        }

        [Test]
        public void Conjurer_FortressLessonsAndMagicPotionsEnableIllusorySelfAfterReload()
        {
            using (new SeededEngine(69)) {
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.InitBegin();
                    // Pin a starting pack with one spare Knowledge scroll, independently of world generation.
                    using (new SeededEngine(18)) {
                        game.SelectHero("Conjurer", "Student");
                        game.InitEnd();
                    }
                    var hero = game.Player;
                    var spare = hero.FindItem("Scroll_Knowledge");
                    Assert.IsNotNull(spare);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Scroll_Knowledge"));
                    Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Spellcasting));
                    // Stage travel and the two Knowledge rolls, never skill or MP.
                    hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 40, 11,
                        StaticData.MapArea, true, false);
                    for (int skill = 2; skill <= 3; skill++) {
                        ReadFortressKnowledge(game, lessonSeed: 52);
                        Assert.AreSame(spare, hero.FindItem("Scroll_Knowledge"));
                        Assert.AreEqual(skill, hero.GetSkill(SkillID.Sk_Spellcasting));
                        Assert.AreEqual(5, hero.MPMax);
                        Assert.AreEqual(5, hero.MPCur);
                    }
                    SupplyAndDrink(game, "Potion_RaiseMagic");
                    Assert.AreEqual(6, hero.MPMax);
                    Assert.AreEqual(5, hero.MPCur);
                    SupplyAndDrink(game, "Potion_RestoreMagic");
                    Assert.AreEqual(6, hero.MPCur);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var hero = game.Player;
                    Assert.AreEqual("Conjurer", hero.Entry.Sign);
                    Assert.AreEqual(3, hero.GetSkill(SkillID.Sk_Spellcasting));
                    Assert.AreEqual(6, hero.MPMax);
                    Assert.AreEqual(6, hero.MPCur);
                    var creatures = hero.CurrentField.Creatures;
                    int before = creatures.Count;
                    QuestAcquisitionTests.Act(game, CreatureAction.caSpellUse, (int)EffectID.eid_IllusorySelf);
                    Assert.AreEqual(0, hero.MPCur);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Scroll_Knowledge"));
                    Assert.AreEqual(before + 1, creatures.Count);
                    Assert.IsTrue(creatures[before].Illusion);
                    Assert.AreEqual(hero.CLSID, creatures[before].CLSID);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void KnowledgeTwice_VikingLearnsSwimmingAndEntersWellAfterReload()
        {
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int turn;
                using (var game = Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Swimming));
                    Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
                    // Stage travel only. Use existing fortress scrolls and the
                    // same random lesson twice, without granting an ability.
                    hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 40, 11,
                        StaticData.MapArea, true, false);
                    var items = hero.CurrentField.Items;
                    for (int level = 1; level <= 2; level++) {
                        ReadFortressKnowledge(game, lessonSeed: 7);
                        Assert.AreEqual(level, hero.GetAbility(AbilityID.Ab_Swimming));
                    }
                    // An unprotected swimmer died on the first world tick in
                    // the well. Bring an actual fortress scroll for the dive.
                    var stop = (Item)items.FindByCLSID(game.FindDataEntry("Scroll_TimeStop").GUID);
                    Assert.IsNotNull(stop);
                    QuestAcquisitionTests.WalkTo(hero, stop.PosX, stop.PosY);
                    QuestAcquisitionTests.Collect(hero, stop);
                    turn = hero.Turn;
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var hero = game.Player;
                    Assert.AreEqual("Viking", hero.Entry.Sign);
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Ab_Swimming));
                    Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
                    Assert.IsNull(hero.FindItem("Skidbladnir"));
                    Assert.IsFalse(GlobalVars.Debug_Swim || GlobalVars.Debug_Fly);
                    game.DoPlayerAction(CreatureAction.caItemUse, hero.FindItem("Scroll_TimeStop").UID);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.IsTrue(game.TimeStop);
                    Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
                    var gate = game.MimerWellEntrance;
                    hero.TransferTo(GlobalVars.Layer_Midgard, 5, 2, gate.PosX, gate.PosY,
                        StaticData.MapArea, true, false);
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 2, hero.Turn);
                    Assert.AreEqual(GlobalVars.Layer_MimerWell, hero.LayerID);
                    Assert.AreEqual(PlaceID.pid_Water, hero.CurrentField.GetTile(hero.PosX, hero.PosY).BackBase);
                    Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                    Assert.IsFalse(hero.Sail);
                    FieldPlay.RequireSurvival(hero, turn + 1);
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtZenith);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 3, hero.Turn);
                    Assert.AreEqual(GlobalVars.Land_MimerRealm, hero.CurrentField.LandID);
                    Assert.AreEqual(gate.Location, hero.Location);
                    FieldPlay.RequireSurvival(hero, turn + 2);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void MusicPotion_AllowsChoosingAVisitedLandAfterReload()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(0, player.GetAbility(AbilityID.Ab_MusicalAcuity));
                    Assert.AreEqual(GlobalVars.Land_Village, player.CurrentField.LandID);
                    Assert.IsTrue(player.CurrentField.Visited);
                    Assert.IsNotNull(TestWorld.SpawnItem(player, "GlassOcarina", 1, true));
                    SupplyAndDrink(game, "Potion_Music");
                    Assert.AreEqual(1, player.GetAbility(AbilityID.Ab_MusicalAcuity));
                    Assert.IsNull(Host.PendingTarget);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(1, player.GetAbility(AbilityID.Ab_MusicalAcuity));
                    Assert.IsNull(player.FindItem("Potion_Music"));
                    // Stage the departure in another field. The ocarina makes the return trip.
                    player.TransferTo(GlobalVars.Layer_Midgard, 2, 3, -1, -1, StaticData.MapArea, true, false);
                    var departure = player.CurrentField;
                    Assert.AreNotEqual(GlobalVars.Land_Village, departure.LandID);
                    var ocarina = player.FindItem("GlassOcarina");
                    Assert.IsNotNull(ocarina);
                    int turn = player.Turn;
                    game.DoPlayerAction(CreatureAction.caItemUse, ocarina.UID);
                    Assert.IsNotNull(Host.PendingTarget);
                    Assert.AreEqual(EffectID.eid_OcarinaUse, Host.PendingTarget.EffID);
                    Assert.AreSame(ocarina, Host.PendingTarget.Source);
                    Assert.IsTrue(Host.PendingTarget.Ext.IsRequire(EffectParams.ep_Land));
                    Assert.AreSame(departure, player.CurrentField);
                    Host.AnswerLand(GlobalVars.Land_Village);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, player.Turn);
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    Assert.AreEqual(GlobalVars.Land_Village, player.CurrentField.LandID);
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Assert.AreSame(ocarina, player.FindItem("GlassOcarina"));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void DiagnosisPotion_SkillReportsTargetHealthAfterReload()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(0, player.GetSkill(SkillID.Sk_Diagnosis));
                    var guard = (NWCreature)player.CurrentField.FindCreature(34, 11);
                    Assert.IsNotNull(guard);
                    Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
                    Host.Messages.Clear();
                    game.ShowPlaceInfo(guard.PosX, guard.PosY, true);
                    Assert.IsTrue(Host.Messages.Exists(message => message.Contains("@" + guard.Name + "@")));
                    Assert.IsFalse(Host.Messages.Exists(message => message.Contains(HealthLine(guard))));
                    SupplyAndDrink(game, "Potion_Diagnosis");
                    Assert.AreEqual(1, player.GetSkill(SkillID.Sk_Diagnosis));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(1, player.GetSkill(SkillID.Sk_Diagnosis));
                    Assert.IsNull(player.FindItem("Potion_Diagnosis"));
                    var guard = (NWCreature)player.CurrentField.Creatures.FindByCLSID(GlobalVars.cid_Guardsman);
                    Assert.IsNotNull(guard);
                    Host.Messages.Clear();
                    game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Diagnosis);
                    var target = Host.PendingTarget;
                    Assert.IsNotNull(target);
                    Assert.AreEqual(EffectID.eid_Diagnosis, target.EffID);
                    Assert.IsTrue(target.Ext.IsRequire(EffectParams.ep_Creature));
                    target.Ext.SetParam(EffectParams.ep_Creature, guard);
                    player.UseEffect(target.EffID, target.Source, target.InvMode, target.Ext);
                    Assert.IsTrue(Host.Messages.Exists(message => message.Contains("@" + guard.Name + "@") &&
                        message.Contains(HealthLine(guard))));
                    game.ProcessGameStep();
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static string HealthLine(NWCreature creature)
        {
            return BaseLocale.GetStr(RS.rs_HP) + ": " + creature.HPCur + "/" + creature.HPMax_Renamed;
        }

        [Test]
        public void GeologyPotion_TerraformingMakesWaterWalkableAfterReload()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                const int x = 32, y = 11;
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(0, player.GetSkill(SkillID.Sk_Terraforming));
                    var field = player.CurrentField;
                    Assert.IsNull(field.FindCreature(x, y));
                    var tile = field.GetTile(x, y);
                    tile.Background = PlaceID.pid_Water;
                    tile.Foreground = PlaceID.pid_Undefined;
                    Assert.IsFalse(player.CanMove(field, x, y));
                    SupplyAndDrink(game, "Potion_Geology");
                    Assert.AreEqual(1, player.GetSkill(SkillID.Sk_Terraforming));
                    Assert.AreEqual(PlaceID.pid_Water, tile.BackBase);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(1, player.GetSkill(SkillID.Sk_Terraforming));
                    Assert.IsNull(player.FindItem("Potion_Geology"));
                    var field = player.CurrentField;
                    Assert.AreEqual(PlaceID.pid_Water, field.GetTile(x, y).BackBase);
                    Assert.AreEqual(x + 1, player.PosX);
                    Assert.AreEqual(y, player.PosY);
                    Assert.IsFalse(player.CanMove(field, x, y));
                    game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Terraforming);
                    var target = Host.PendingTarget;
                    Assert.IsNotNull(target);
                    Assert.AreEqual(EffectID.eid_Geology, target.EffID);
                    Assert.IsTrue(target.Ext.IsRequire(EffectParams.ep_Place));
                    Assert.IsTrue(target.Ext.IsRequire(EffectParams.ep_TileID));
                    target.Ext.SetParam(EffectParams.ep_Place, new ExtPoint(x, y));
                    // The selection index is boxed as an int by the terrain menu.
                    target.Ext.SetParam(EffectParams.ep_TileID, PlaceID.pid_Grass);
                    player.UseEffect(target.EffID, target.Source, target.InvMode, target.Ext);
                    game.ProcessGameStep();
                    Assert.AreEqual(PlaceID.pid_Grass, field.GetTile(x, y).BackBase);
                    Assert.IsTrue(player.CanMove(field, x, y));
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtWest);
                    game.ProcessGameStep();
                    Assert.AreSame(player, field.FindCreature(x, y));
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
