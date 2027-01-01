using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class GungnirMeleeTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            return TravelTests.Load();
        }

        private static Item Wield(NWGameSpace game, int level, int strength)
        {
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            hero.Level = level;
            hero.Strength = strength;
            var spear = TestWorld.SpawnItem(hero, "Gungnir", 1, true);
            spear.State = ItemState.is_Normal;
            int min = hero.DBMin, max = hero.DBMax;
            VillageShop.Equip(game, spear, true);
            Assert.AreEqual(level, hero.Level);
            Assert.AreEqual(strength, hero.Strength);
            Assert.AreSame(spear, hero.PrimaryWeapon);
            Assert.AreEqual(34, hero.DBMin - min);
            Assert.AreEqual(150, hero.DBMax - max);
            return spear;
        }

        // Force a hit and one endpoint of the equipped hero's damage range.
        private sealed class Endpoint(int width, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? 0 : base.Next(maxValue);
        }

        // Printed p. 21 lists level 35 and strength 35. Test each independently.
        [Test]
        public void CanWieldAndHitBelowAndAtBothListedRequirements()
        {
            using var seed = new SeededEngine(58);
            foreach (int level in new[] { 34, 35 })
            foreach (int strength in new[] { 34, 35 }) {
                using var game = Start();
                var hero = game.Player;
                var spear = Wield(game, level, strength);
                var field = hero.CurrentField;
                Assert.IsNull(field.FindCreature(hero.PosX - 1, hero.PosY));
                var rat = field.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                rat.HPMax = rat.HPCur = 300;
                int turn = hero.Turn, min = hero.DBMin, max = hero.DBMax;
                bool high = level == strength;
                using (new SeededEngine(new Endpoint(max - min + 1, high)))
                    game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                Console.WriteLine($"L{level} S{strength} {min}-{max}, hit {300 - rat.HPCur}");
                Assert.AreEqual(high ? max : min, 300 - rat.HPCur);
                Assert.AreSame(hero, rat.LastAttacker);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreSame(spear, hero.PrimaryWeapon);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void OdinTakesTheWieldedSpearAfterReload()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            Wield(game, 35, 35);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            var hero = game.Player;
            var spear = hero.FindItem("Gungnir");
            Assert.IsNotNull(spear);
            Assert.AreSame(spear, hero.PrimaryWeapon);
            int min = hero.DBMin, max = hero.DBMax;
            int id = GlobalVars.iid_Gungnir, recipient = GlobalVars.cid_Odin;
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, recipient));
            var odin = TestWorld.PlaceCreatureNearPlayer(game, recipient);
            for (int i = 0; i < 5 && spear.Owner == hero; i++) TestWorld.RunTurns(game, 1);
            Assert.AreSame(odin, spear.Owner);
            Assert.AreSame(spear, odin.FindItem("Gungnir"));
            Assert.IsNull(hero.FindItem("Gungnir"));
            Assert.IsNull(hero.PrimaryWeapon);
            Assert.AreEqual(34, min - hero.DBMin);
            Assert.AreEqual(150, max - hero.DBMax);
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(id, recipient));
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.IsNull(game.Player.FindItem("Gungnir"));
            Assert.IsNull(game.Player.PrimaryWeapon);
            Assert.IsNotNull(game.FindCreature(recipient).FindItem("Gungnir"));
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(id, recipient));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
