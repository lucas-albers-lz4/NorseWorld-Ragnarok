using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class DisperserHelmTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            return TravelTests.Load();
        }

        [Test]
        public void IdenticalHelmetArtworkButDistinctNamesBeforeIdentification()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            var ordinary = TestWorld.SpawnItem(hero, "Helmet", 1, false);
            var helm = TestWorld.SpawnItem(hero, "DisperserHelm", 1, false);
            Assert.IsFalse(ordinary.Identified);
            Assert.IsFalse(helm.Identified);
            Assert.AreEqual(ordinary.Entry.ImageName, helm.Entry.ImageName);
            Assert.AreNotEqual(ordinary.Name, helm.Name);
            string name = helm.Name;
            Console.WriteLine($"Unidentified: {ordinary.Name} / {name}");

            var scroll = TestWorld.SpawnItem(hero, "Scroll_Identification", 1, true);
            scroll.State = ItemState.is_Normal;
            int turn = hero.Turn;
            using var target = new EffectExt();
            target.SetParam(EffectParams.ep_Item, helm);
            game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID, target);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.IsTrue(helm.Identified);
            Assert.IsFalse(ordinary.Identified);
            Assert.AreEqual(name, helm.Name);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.IsFalse(game.Player.FindItem("Helmet").Identified);
            Assert.IsTrue(game.Player.FindItem("DisperserHelm").Identified);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void BothHelmetsAddTwoArmorWithoutPsionicResistance()
        {
            using var seed = new SeededEngine(58);
            foreach (string sign in new[] { "Helmet", "DisperserHelm" }) {
                using var game = Start();
                int armor = game.Player.ArmorClass;
                var helm = TestWorld.SpawnItem(game.Player, sign, 1, true);
                helm.State = ItemState.is_Normal;
                helm.Bonus = 0;
                VillageShop.Equip(game, helm, true);
                Assert.AreEqual(armor + 2, game.Player.ArmorClass);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                var hero = game.Player;
                Assert.AreEqual(sign, hero.GetItemByEquipmentKind(BodypartType.bp_Head).Entry.Sign);
                Assert.AreEqual(armor + 2, hero.ArmorClass);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Psionic));
                Assert.IsTrue(hero.HasAffect(EffectID.eid_Zardon_PsiBlast));

                using var target = new EffectExt();
                target.SetParam(EffectParams.ep_Creature, hero);
                using var zardon = new NWCreature(game, null);
                zardon.InitEx(game.FindDataEntry("Zardon").GUID, true, false);
                int estimate = 0, hp = hero.HPCur;
                var blast = zardon.GetAttackSkill(3, ref estimate);
                Assert.AreEqual(SkillID.Sk_Zardon_PsiBlast, blast);
                Assert.Greater(estimate, 0);
                zardon.UseSkill(blast, target);
                Assert.AreEqual(hp, hero.HPCur);
                Assert.AreEqual(CreatureState.Alive, hero.State);

                var demon = game.FindCreature(GlobalVars.cid_Vanseril);
                Assert.AreEqual(SkillID.Sk_None, demon.GetAttackSkill(3, ref estimate));
                Assert.AreEqual(0, demon.GetSkill(SkillID.Sk_PsiBlast));
                Assert.AreEqual(0, demon.GetSkill(SkillID.Sk_Zardon_PsiBlast));

                // Isolate the separate generic Psi Blast as a positive control.
                // Neither enemy uses this skill in the encounters above.
                hero.SetAbility(AbilityID.Resist_Psionic, 100);
                zardon.UseSkill(SkillID.Sk_PsiBlast, target);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                hero.SetAbility(AbilityID.Resist_Psionic, 0);
                zardon.UseSkill(SkillID.Sk_PsiBlast, target);
                Assert.AreEqual(CreatureState.Dead, hero.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
