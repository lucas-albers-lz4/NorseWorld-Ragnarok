using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class CloakSightTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            DisruptionHornTests.Chamber(game);
            return game;
        }

        private static Item Supply(Player hero, string sign)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            item.State = ItemState.is_Normal;
            item.Bonus = 0;
            return item;
        }

        [Test]
        public void GreyCloakHidesFromAnOrdinaryGiantButNotSixthSense()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            int armor = hero.ArmorClass;
            var cloak = Supply(hero, "GreyCloak");
            VillageShop.Equip(game, cloak, true);
            var giant = hero.CurrentField.AddCreature(8, 7, game.FindDataEntry("HillGiant").GUID);

            void Hidden()
            {
                Assert.AreEqual(armor + 2, hero.ArmorClass);
                Assert.AreSame(cloak, hero.GetItemByEquipmentKind(BodypartType.bp_Body));
                Assert.AreSame(cloak, hero.Effects.FindEffectByID(EffectID.eid_Invisibility).Source);
                Assert.IsTrue(giant.IsEnemy(hero));
                Assert.IsFalse(giant.CheckVisible(hero));
                Assert.IsNull(giant.FindEnemy());
            }

            Hidden();
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            cloak = hero.FindItem("GreyCloak");
            giant = (NWCreature)hero.CurrentField.FindCreature(8, 7);
            Hidden();
            giant.SetAbility(AbilityID.Ab_SixthSense, 1);
            Assert.IsTrue(giant.CheckVisible(hero));
            Assert.AreSame(hero, giant.FindEnemy());
            giant.SetAbility(AbilityID.Ab_SixthSense, 0);
            Hidden();

            // Observe reacquisition before the giant can take a turn.
            hero.RemoveItem(cloak);
            Assert.AreEqual(armor, hero.ArmorClass);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invisibility));
            Assert.IsTrue(giant.CheckVisible(hero));
            Assert.AreSame(hero, giant.FindEnemy());
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void BlazingCapeLeavesDarkRoomUnlitWhileTorchDestroysPhausq()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            int armor = hero.ArmorClass, survey = hero.Survey;
            var cape = Supply(hero, "BlazingCape");

            void Check(bool worn)
            {
                Assert.IsTrue(hero.CurrentField.Dark);
                Assert.IsNotNull(hero.FindDungeonRoom());
                Assert.AreEqual(armor + (worn ? 1 : 0), hero.ArmorClass);
                Assert.AreSame(worn ? cape : null, hero.GetItemByEquipmentKind(BodypartType.bp_Head));
                Assert.AreEqual(0, hero.LightRadius);
                Assert.AreEqual(survey, hero.Survey);
            }

            Check(false);
            VillageShop.Equip(game, cape, true);
            Check(true);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            cape = hero.FindItem("BlazingCape");
            Check(true);

            var foe = hero.CurrentField.AddCreature(8, 7, game.FindDataEntry("Phausq").GUID);
            QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            Assert.AreEqual(CreatureState.Alive, foe.State);
            var torch = Supply(hero, "Torch");
            torch.Bonus = 4;
            VillageShop.Equip(game, torch, true);
            Assert.AreEqual(4, hero.LightRadius);
            Assert.AreEqual(CreatureState.Dead, foe.State);
            VillageShop.Equip(game, torch, false);
            Check(true);
            VillageShop.Equip(game, cape, false);
            Check(false);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
