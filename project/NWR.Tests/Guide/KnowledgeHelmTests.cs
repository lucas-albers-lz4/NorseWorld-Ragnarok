using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class KnowledgeHelmTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void KnowledgeHelm_SameRollsTeachTheSameLessonsIncludingRepeatsAcrossReload()
        {
            foreach (bool wear in new[] { false, true }) {
                CheckLessons(wear, cartographyFirst: true);
                CheckLessons(wear, cartographyFirst: false);
            }
        }

        private static void CheckLessons(bool wear, bool cartographyFirst)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            int armor = hero.ArmorClass;
            Assert.IsNull(hero.FindItem("KnowledgeHelm"));
            if (wear) {
                var helm = TestWorld.SpawnItem(hero, "KnowledgeHelm", 1, true);
                helm.State = ItemState.is_Normal;
                VillageShop.Equip(game, helm, true);
            } else {
                Act(game, CreatureAction.caWait, 0);
            }

            void Check(int maps, int spells, int swimming)
            {
                Assert.AreEqual(maps, hero.GetSkill(SkillID.Sk_Cartography));
                Assert.AreEqual(spells, hero.GetSkill(SkillID.Sk_Spellcasting));
                Assert.AreEqual(swimming, hero.GetAbility(AbilityID.Ab_Swimming));
                // Generic defense adds one to the listed 30.
                Assert.AreEqual(armor + (wear ? 31 : 0), hero.ArmorClass);
                if (wear) {
                    var equipped = hero.GetItemByEquipmentKind(BodypartType.bp_Head);
                    Assert.AreSame(hero.FindItem("KnowledgeHelm"), equipped);
                    Assert.AreSame(hero, equipped.Owner);
                    Assert.IsTrue(equipped.InUse);
                }
            }

            void Read(int lesson)
            {
                var scroll = TestWorld.SpawnItem(hero, "Scroll_Knowledge", 1, true);
                scroll.State = ItemState.is_Normal;
                int turn = hero.Turn;
                using (new SeededEngine(lesson))
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
            }

            Check(0, 0, 0);
            Read(cartographyFirst ? 11 : 52);
            Check(cartographyFirst ? 1 : 0, cartographyFirst ? 0 : 1, 0);
            Read(cartographyFirst ? 52 : 11);
            Check(1, 1, 0);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            Check(1, 1, 0);
            Read(11);
            Check(2, 1, 0);
            Read(7);
            Check(2, 1, 1);

            // Same incoming physical attack. The helmet changes its result
            // through armor, even though the learning order stayed the same.
            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.ToHit = 65 + 2 * armor;
            rat.DBMin = rat.DBMax = 5;
            int hp = hero.HPCur;
            using (new SeededEngine(12))
                Assert.AreEqual(!wear, rat.AttackTo(AttackKind.Melee, hero, null, null));
            Assert.AreEqual(wear ? hp : hp - 5, hero.HPCur);
            if (wear) {
                VillageShop.Equip(game, hero.FindItem("KnowledgeHelm"), false);
                Assert.IsNull(hero.GetItemByEquipmentKind(BodypartType.bp_Head));
                wear = false;
                Check(2, 1, 1);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
