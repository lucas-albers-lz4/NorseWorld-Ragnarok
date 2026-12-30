using System;
using System.IO;
using System.Linq;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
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
    public class TransformationTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Potion = "Potion_Transformation";
        private const string Wand = "Wand_Restoration";

        private static Item Supply(Player hero, string sign)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            item.State = ItemState.is_Normal;
            return item;
        }

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            var hero = game.Player;
            hero.Experience = 137;
            hero.HPCur = hero.HPMax_Renamed - 2;
            hero.Morality = 3;
            hero.SetSkill(SkillID.Sk_Alchemy, 2);
            var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
            hero.RecruitMercenary(guard, guard, false);
            hero.WearItem(Supply(hero, "Ring_Ashes"));
            var immunity = Supply(hero, "Ring_Immunity");
            immunity.State = ItemState.is_Cursed;
            hero.WearItem(immunity);
            Supply(hero, Potion);
            return game;
        }

        private static void Step(NWGameSpace game, CreatureAction action, int id)
        {
            int turn = game.Player.Turn;
            game.DoPlayerAction(action, id);
            Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, game.Player.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void Progress(Player hero)
        {
            Assert.AreEqual("HarnessHero", hero.Name);
            Assert.AreEqual(137, hero.Experience);
            var quest = QuestValidationTests.RequireQuest(hero.Space, GlobalVars.iid_SoulTrapping_Ring);
            Assert.AreEqual(GlobalVars.cid_Hela, quest.DeityID);
            Assert.IsFalse(quest.IsComplete);
            Assert.AreEqual(2250 - hero.Turn, hero.Satiety);
            Assert.AreEqual(2, hero.GetSkill(SkillID.Sk_Alchemy));
            Assert.AreEqual(3, hero.Morality);
            Assert.That(hero.HPCur, Is.InRange(1, hero.HPMax_Renamed));
            Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            var party = ((LeaderBrain)hero.Brain).Members;
            Assert.AreEqual(2, party.Count);
            Assert.AreEqual(GlobalVars.cid_Guardsman, party[1].CLSID);
            Assert.IsTrue(((NWCreature)party[1]).Mercenary);
        }

        // ITEM-15, #124. A saved AC includes permanent Scaling, even when a dragon
        // forces every armor piece onto the floor. Compare packed enchantments.
        [Test]
        public void EnchantedPack_DragonDropsArmorAndRestorationKeepsScaling()
        {
            foreach (string sign in new[] { "LeatherArmor", "ChainMail", "PlateMail" })
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                var leather = hero.FindItem("LeatherArmor");
                Step(game, CreatureAction.caItemRemove, leather.UID);
                var armor = sign == "LeatherArmor" ? leather : Supply(hero, sign);
                var bracers = Supply(hero, "Bracers");
                int baseline = hero.ArmorClass;
                foreach (var piece in new[] { armor, bracers }) {
                    piece.State = ItemState.is_Cursed;
                    piece.Bonus = 0;
                    FieldPlay.UseScrollOn(game, Supply(hero, "Scroll_Enchantment"), EffectID.eid_Enchantment, piece);
                    Assert.IsFalse(piece.InUse);
                    Assert.AreEqual(ItemState.is_Normal, piece.State);
                    Assert.Greater(piece.Bonus, 0);
                    Assert.AreEqual(baseline, hero.ArmorClass);
                }
                int torsoBonus = armor.Bonus, handBonus = bracers.Bonus;
                // Current AC is base defense plus one per piece. Only bracers
                // include the enchantment. Keep the expected totals independent
                // of GetAttribute so a future migration has to revisit this save.
                int torso = armor.Entry.Attributes[ItemAttribute.ia_Defense - 1] + 1;
                int hands = bracers.Entry.Attributes[ItemAttribute.ia_Defense - 1] + 1 + handBonus;
                Step(game, CreatureAction.caItemWear, armor.UID);
                Assert.AreEqual(baseline + torso, hero.ArmorClass);
                Step(game, CreatureAction.caItemWear, bracers.UID);
                Assert.AreEqual(baseline + torso + hands, hero.ArmorClass);
                Step(game, CreatureAction.caItemUse, Supply(hero, "Potion_Scaling").UID);
                var wand = Supply(hero, Wand);
                wand.Bonus = 2;
                Step(game, CreatureAction.caItemWear, wand.UID);
                Assert.AreEqual(baseline + torso + hands + 1, hero.ArmorClass);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(baseline + torso + hands + 1, hero.ArmorClass);
                Assert.IsTrue(hero.FindItem(sign).InUse);
                Assert.IsTrue(hero.FindItem("Bracers").InUse);

                using (new SeededEngine(2))
                    Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                Assert.AreEqual("IceDragon", hero.Entry.Sign);
                Assert.AreEqual(21, hero.ArmorClass);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual("IceDragon", hero.Entry.Sign);
                Assert.AreEqual(21, hero.ArmorClass);
                Step(game, CreatureAction.caItemUse, hero.FindItem(Wand).UID);
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(1, hero.ArmorClass);

                armor = OnFloor(hero, hero.Location, sign);
                bracers = OnFloor(hero, hero.Location, "Bracers");
                Assert.AreEqual(torsoBonus, armor.Bonus);
                Assert.AreEqual(handBonus, bracers.Bonus);
                foreach (var piece in new[] { armor, bracers }) {
                    Step(game, CreatureAction.caItemPickup, piece.UID);
                    Step(game, CreatureAction.caItemWear, piece.UID);
                    Assert.IsTrue(piece.InUse);
                }
                Console.WriteLine("{0} +{1}, bracers +{2}, AC after pickup and wear {3}", sign, torsoBonus, handBonus, hero.ArmorClass);
                Assert.AreEqual(1 + torso + hands, hero.ArmorClass);
                Step(game, CreatureAction.caItemRemove, bracers.UID);
                Assert.AreEqual(1 + torso, hero.ArmorClass);
                Step(game, CreatureAction.caItemRemove, armor.UID);
                Assert.AreEqual(1, hero.ArmorClass);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Assert.AreEqual(1, game.Player.ArmorClass);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // FORM-03. Compare the actual potion with a self-aimed ray from
        // the same equipped save. No Restoration wand has been supplied.
        [Test]
        public void PotionAndSelfRay_FromOneSave_OnlyPotionChangesForm()
        {
            using (new SeededEngine(48))
            using (var game = Start()) {
                Supply(game.Player, "Wand_Polymorph").Bonus = 2;
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var wand = hero.FindItem("Wand_Polymorph");
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                ((TestHost)GlobalVars.nwrHost).AnswerDirection(Directions.DtPlace);
                game.ProcessGameStep();
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(1, wand.Bonus);
                Progress(hero);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                int armor = hero.ArmorClass, hunger = hero.Satiety;
                using (new SeededEngine(1))
                    Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                Assert.AreEqual("HillGiant", hero.Entry.Sign);
                Assert.AreEqual(armor + 10, hero.ArmorClass);
                Assert.AreEqual(31, hero.Strength);
                Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_Hillgiant_Crush));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                Assert.IsNull(hero.FindItem(Potion));
                Assert.IsNull(hero.FindItem(Wand));
                Assert.IsNotNull(hero.FindItem("Vial"));
                Assert.Less(hero.Satiety, hunger);
                Progress(hero);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual("HillGiant", hero.Entry.Sign);
                Progress(hero);
                var wand = Supply(hero, Wand);
                wand.Bonus = 2;
                Step(game, CreatureAction.caItemUse, wand.UID);
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Hillgiant_Crush));
                Progress(hero);
            }
        }

        [Test]
        public void WieldedRestoration_RepeatedChangesKeepDropsOnOriginalTileUntilPickup()
        {
            int health, armor, count;
            ExtPoint start;
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                start = hero.Location;
                hero.Body.AddPart((int)BodypartType.bp_Finger);
                var wand = Supply(hero, Wand);
                wand.Bonus = 3;
                armor = hero.ArmorClass;
                health = hero.HPMax_Renamed;
                var bag = Supply(hero, "RedBag");
                Assert.IsTrue(hero.PutInBag(bag, hero.FindItem("Potion_Curing")));
                Step(game, CreatureAction.caItemWear, wand.UID);
                CheckWand(hero, 3);
                Assert.AreEqual(armor, hero.ArmorClass);
                Step(game, CreatureAction.caItemDrop, hero.FindItem("FoodRation").UID);
                count = hero.Items.Count;
                using (new SeededEngine(1))
                    Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                Assert.AreEqual("HillGiant", hero.Entry.Sign);
                Assert.AreEqual(armor + 10, hero.ArmorClass);
                Assert.AreEqual(27, hero.DBMin);
                Assert.AreEqual(63, hero.DBMax);
                Assert.AreSame(bag, hero.FindItem("RedBag"));
                CheckBag(bag);
                CheckWand(hero, 3);
                Assert.AreEqual(count, hero.Items.Count);
                OnFloor(hero, start, "FoodRation");
                Progress(hero);
                game.SaveGame(Slot);
                CheckRevision(24);
            }
            using (new SeededEngine(48))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual("HillGiant", hero.Entry.Sign);
                Assert.AreEqual(armor + 10, hero.ArmorClass);
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
                CheckBag(hero.FindItem("RedBag"));
                CheckWand(hero, 3);
                Progress(hero);
                var bag = hero.FindItem("RedBag");
                var second = Supply(hero, Potion);
                Assert.IsTrue(hero.PutInBag(bag, second));
                using (new SeededEngine(2)) Step(game, CreatureAction.caItemUse, second.UID);
                CheckDragon(hero, start, count);
                game.SaveGame(Slot);
                CheckRevision(24);
            }
            using (new SeededEngine(48))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                CheckDragon(hero, start, count);
                Step(game, CreatureAction.caMove, Directions.DtWest);
                Assert.AreEqual(start.X - 1, hero.PosX);
                Step(game, CreatureAction.caItemUse, hero.FindItem(Wand).UID);
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Icedragon_Breath));
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Cold));
                Assert.AreEqual(health, hero.HPMax_Renamed);
                Assert.AreEqual(0, hero.ArmorClass);
                Assert.AreEqual(15, hero.DBMin);
                Assert.AreEqual(25, hero.DBMax);
                Assert.AreEqual(1, hero.Items.Count);
                CheckWand(hero, 2);
                Progress(hero);
                CheckDrops(hero, start, count);
                game.SaveGame(Slot);
                CheckRevision(23);
            }
            using (new SeededEngine(48))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(start.X - 1, hero.PosX);
                CheckWand(hero, 2);
                CheckDrops(hero, start, count);
                Step(game, CreatureAction.caMove, Directions.DtEast);
                Assert.AreEqual(start, hero.Location);
                foreach (string sign in new[] { "FoodRation", "RedBag", "Ring_Immunity", "Mace" }) {
                    var item = OnFloor(hero, start, sign);
                    Step(game, CreatureAction.caItemPickup, item.UID);
                    Assert.AreSame(item, hero.FindItem(sign));
                    Assert.AreSame(hero, item.Owner);
                    Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(item));
                    Assert.IsFalse(item.InUse);
                }
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                Step(game, CreatureAction.caItemWear, hero.FindItem("Ring_Immunity").UID);
                Step(game, CreatureAction.caItemWear, hero.FindItem("Mace").UID);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                CheckWand(hero, 2);
                Assert.AreEqual(ItemState.is_Cursed, hero.FindItem("Ring_Immunity").State);
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                Assert.AreEqual(17, hero.DBMin);
                Assert.AreEqual(33, hero.DBMax);
                CheckBag(hero.FindItem("RedBag"));
                Progress(hero);
            }
        }

        private static void CheckWand(Player hero, int charges)
        {
            var wand = hero.FindItem(Wand);
            Assert.IsNotNull(wand);
            Assert.AreSame(hero, wand.Owner);
            Assert.IsTrue(wand.InUse);
            Assert.AreEqual((int)BodypartType.bp_LHand, hero.Body.GetOccupiedPart(wand).Type);
            Assert.AreEqual(charges, wand.Bonus);
            Assert.AreEqual(11, hero.Body.Parts.Count(p => p.Type == (int)BodypartType.bp_Finger));
        }

        private static Item OnFloor(Player hero, ExtPoint position, string sign, int expected = 1)
        {
            var field = hero.CurrentField;
            Item found = null;
            int count = 0;
            for (int i = 0; i < field.Items.Count; i++) {
                var item = field.Items[i];
                if (item.Entry.Sign != sign || !item.Location.Equals(position)) continue;
                Assert.AreSame(field, item.Owner);
                Assert.IsFalse(item.InUse, sign);
                Assert.IsNull(hero.Body.GetOccupiedPart(item));
                Assert.AreEqual(-1, hero.Items.IndexOf(item));
                found = item;
                count += item.Count;
            }
            Assert.AreEqual(expected, count, sign);
            return found;
        }

        private static void CheckBag(Item bag)
        {
            Assert.AreEqual(1, bag.Contents.Count);
            Assert.AreSame(bag, bag.Contents[0].Owner);
            Assert.AreEqual("Potion_Curing", ((Item)bag.Contents[0]).Entry.Sign);
        }

        private static void CheckDrops(Player hero, ExtPoint position, int count)
        {
            int floor = 0;
            for (int i = 0; i < hero.CurrentField.Items.Count; i++)
                if (hero.CurrentField.Items[i].Location.Equals(position)) floor++;
            Assert.AreEqual(count + 1, floor);
            OnFloor(hero, position, "FoodRation");
            OnFloor(hero, position, "Mace");
            OnFloor(hero, position, "LeatherArmor");
            OnFloor(hero, position, "Ring_SoulTrapping");
            OnFloor(hero, position, "Ring_Ashes");
            OnFloor(hero, position, "Vial", 2);
            OnFloor(hero, position, "Coin", 1000);
            OnFloor(hero, position, Wand, 0);
            OnFloor(hero, position, Potion, 0);
            var ring = OnFloor(hero, position, "Ring_Immunity");
            Assert.AreEqual(ItemState.is_Cursed, ring.State);
            CheckBag(OnFloor(hero, position, "RedBag"));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
        }

        private static void CheckDragon(Player hero, ExtPoint position, int count)
        {
            Progress(hero);
            Assert.AreEqual(position, hero.Location);
            Assert.AreEqual("IceDragon", hero.Entry.Sign);
            Assert.AreEqual(20, hero.ArmorClass);
            Assert.AreEqual(18, hero.DBMin);
            Assert.AreEqual(34, hero.DBMax);
            Assert.AreEqual(1, hero.Items.Count);
            Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_Icedragon_Breath));
            Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Hillgiant_Crush));
            Assert.AreEqual(100, hero.GetAbility(AbilityID.Resist_Cold));
            CheckWand(hero, 3);
            CheckDrops(hero, position, count);
        }

        // SKILL-05. Learn Diagnosis from its potion, then borrow Crush.
        // Both cost a turn without mana. Only Diagnosis survives Restoration.
        [Test]
        public void LearnedDiagnosisAndBorrowedCrush_OnlyLearnedSkillSurvivesRestoration()
        {
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                Step(game, CreatureAction.caItemUse, Supply(hero, "Potion_Diagnosis").UID);
                Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Diagnosis));
                using (new SeededEngine(1)) Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                game.SaveGame(Slot);
            }
            using (new SeededEngine(48))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                rat.HPCur = rat.HPMax_Renamed = 100;
                Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_Hillgiant_Crush));
                UseSkill(game, SkillID.Sk_Hillgiant_Crush, rat);
                Assert.Less(rat.HPCur, 100);
                var wand = Supply(hero, Wand);
                wand.Bonus = 1;
                Step(game, CreatureAction.caItemUse, wand.UID);
                Assert.AreEqual(0, wand.Bonus);
                Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Hillgiant_Crush));
                Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Diagnosis));
                UseSkill(game, SkillID.Sk_Diagnosis, hero);
                Assert.IsTrue(((TestHost)GlobalVars.nwrHost).Messages.Exists(text =>
                    text.Contains(BaseLocale.GetStr(RS.rs_HP) + ": " + hero.HPCur + "/" + hero.HPMax_Renamed)));
            }
        }

        private static void UseSkill(NWGameSpace game, SkillID skill, NWCreature target)
        {
            var hero = game.Player;
            int turn = hero.Turn, mp = hero.MPCur;
            game.DoPlayerAction(CreatureAction.caSkillUse, (int)skill);
            ((TestHost)GlobalVars.nwrHost).AnswerCreatureTarget(target);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(mp, hero.MPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void RestrictedForm_DrinksDroppedSecondDose_ProtectsOnlyWieldedWand()
        {
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                int initial = hero.HPMax_Renamed;
                var wand = Supply(hero, Wand);
                wand.Bonus = 2;
                Step(game, CreatureAction.caItemWear, wand.UID);
                var first = hero.FindItem(Potion);
                Supply(hero, Potion);
                hero.ClearSkills();
                Assert.AreEqual(0, hero.SkillsCount);
                using (new SeededEngine(2)) Step(game, CreatureAction.caItemUse, first.UID);
                Assert.AreEqual("IceDragon", hero.Entry.Sign);
                Assert.AreEqual(1, hero.SkillsCount, "skills menu must open");
                var second = OnFloor(hero, hero.Location, Potion);
                var curing = OnFloor(hero, hero.Location, "Potion_Curing");
                Assert.IsFalse(hero.CanTake(curing, true));
                Step(game, CreatureAction.caItemUse, curing.UID);
                Assert.AreSame(curing, OnFloor(hero, hero.Location, "Potion_Curing"));
                Step(game, CreatureAction.caItemRemove, wand.UID);
                Step(game, CreatureAction.caItemDrop, wand.UID);
                Assert.AreSame(wand, hero.FindItem(Wand));
                Assert.IsTrue(wand.InUse);
                Assert.AreEqual(2, wand.Bonus);
                // InventoryWindow can activate a ground potion on this tile.
                using (new SeededEngine(1)) Step(game, CreatureAction.caItemUse, second.UID);
                Assert.AreEqual("HillGiant", hero.Entry.Sign);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Cold));
                Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Icedragon_Breath));
                Assert.IsNotNull(hero.FindItem("Vial"));
                OnFloor(hero, hero.Location, "Vial");
                OnFloor(hero, hero.Location, Potion, 0);
                int max = hero.HPMax_Renamed, level = hero.Level;
                hero.Experience = 200;
                int gained = hero.HPMax_Renamed - max;
                Assert.Greater(gained, 0);
                Step(game, CreatureAction.caItemUse, wand.UID);
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(0, hero.SkillsCount);
                Assert.AreEqual(initial + gained, hero.HPMax_Renamed);
                Assert.AreEqual(level + 1, hero.Level);
                Assert.AreEqual(200, hero.Experience);
                Assert.AreEqual(2, hero.Items.Count);
            }
        }

        [Test]
        public void RestrictedForm_SaveRefusesMissingWandOrProwlingBeforeOverwrite()
        {
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                var wand = Supply(hero, Wand);
                wand.Bonus = 2;
                Step(game, CreatureAction.caItemWear, wand.UID);
                using (new SeededEngine(2)) Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                Assert.AreEqual("IceDragon", hero.Entry.Sign);
                game.SaveGame(Slot);
                string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
                byte[] saved = File.ReadAllBytes(path);
                wand.Bonus = 0;
                Assert.Throws<InvalidDataException>(() => game.SaveGame(Slot));
                CollectionAssert.AreEqual(saved, File.ReadAllBytes(path));
                wand.Bonus = 2;
                hero.ProwlingBegin(EffectID.eid_Lycanthropy);
                Assert.Throws<InvalidOperationException>(() => game.SaveGame(Slot));
                CollectionAssert.AreEqual(saved, File.ReadAllBytes(path));
                hero.ProwlingEnd();
                Assert.AreEqual("IceDragon", hero.Entry.Sign);
                Assert.AreEqual(2, hero.FindItem(Wand).Bonus);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Step(game, CreatureAction.caItemUse, hero.FindItem(Wand).UID);
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(1, hero.FindItem(Wand).Bonus);
            }
        }

        [Test]
        public void RestorationOnFloorOrEmptyInHand_CannotStrandHero()
        {
            foreach (bool empty in new[] { false, true }) {
                using (new SeededEngine(48))
                using (var game = Start()) {
                    var hero = game.Player;
                    var wand = Supply(hero, Wand);
                    wand.Bonus = empty ? 0 : 3;
                    Step(game, empty ? CreatureAction.caItemWear : CreatureAction.caItemDrop, wand.UID);
                    using (new SeededEngine(2)) Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                    Assert.AreEqual("FireGiant", hero.Entry.Sign);
                    if (empty) {
                        Step(game, CreatureAction.caItemUse, wand.UID);
                        Assert.IsNull(hero.FindItem(Wand));
                        Assert.IsNull(hero.Body.GetOccupiedPart(wand));
                    } else {
                        Assert.AreSame(wand, OnFloor(hero, hero.Location, Wand));
                        Assert.IsNull(hero.FindItem(Wand));
                        Assert.AreEqual(3, wand.Bonus);
                        Step(game, CreatureAction.caItemPickup, wand.UID);
                        Step(game, CreatureAction.caItemUse, wand.UID);
                        Assert.AreEqual("Viking", hero.Entry.Sign);
                        Assert.AreEqual(2, wand.Bonus);
                    }
                }
            }
        }

        private static void CheckRevision(int expected)
        {
            using (var reader = new BinaryReader(File.OpenRead(NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot)))) {
                var header = new FileHeader();
                header.Read(reader);
                Assert.AreEqual(expected, header.Version.Revision);
            }
        }

        [Test]
        public void FireGiant_QuickeningAndWornHeatSurviveReload_InvalidTrailersRejected()
        {
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                hero.SetSourceForm();
                hero.WearItem(Supply(hero, "Amulet_Quickening"));
                int speed = hero.Speed;
                using (new SeededEngine(2)) Step(game, CreatureAction.caItemUse, hero.FindItem(Potion).UID);
                Assert.AreEqual("FireGiant", hero.Entry.Sign);
                Assert.AreEqual(101, hero.GetAbility(AbilityID.Resist_Heat));
                game.SaveGame(Slot);
                CheckRevision(24);
                game.LoadGame(Slot);
                Assert.AreEqual(speed - 2, hero.Speed);
                Assert.AreEqual(101, hero.GetAbility(AbilityID.Resist_Heat));
                Step(game, CreatureAction.caItemRemove, hero.FindItem("Ring_Ashes").UID);
                Assert.AreEqual(100, hero.GetAbility(AbilityID.Resist_Heat));
                var wand = Supply(hero, Wand);
                wand.Bonus = 2;
                Step(game, CreatureAction.caItemUse, wand.UID);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                Assert.AreEqual(speed, hero.Speed);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
                byte[] bytes = File.ReadAllBytes(path);
                foreach (int offset in new[] { 4, 8, 12 }) {
                    File.WriteAllBytes(path, bytes);
                    using (var writer = new BinaryWriter(File.OpenWrite(path))) {
                        writer.BaseStream.Seek(-offset, SeekOrigin.End);
                        writer.Write(offset == 12 ? GlobalVars.cid_Sage : -1);
                    }
                    Assert.Throws<InvalidDataException>(() => game.LoadGame(Slot));
                }
                File.WriteAllBytes(path, bytes);
                using (var stream = File.OpenWrite(path)) stream.SetLength(bytes.Length - 1);
                Assert.Throws<EndOfStreamException>(() => game.LoadGame(Slot));
            }
        }
    }
}
