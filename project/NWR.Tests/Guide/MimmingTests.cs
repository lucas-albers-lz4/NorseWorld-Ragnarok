using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MimmingTests
    {
        [Test]
        public void WieldsBelowAndAtThirtyThenFreyrTakesTheUsedSword()
        {
            using var seed = new SeededEngine(58);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            foreach (int level in new[] { 29, 30 })
            foreach (int strength in new[] { 29, 30 }) {
                using var game = TravelTests.Load();
                var hero = game.Player;
                VillageShop.Equip(game, hero.PrimaryWeapon, false);
                hero.Level = level;
                hero.Strength = strength;
                int min = hero.DBMin, max = hero.DBMax;

                // Stage possession of Gymir's original sword. The acquisition
                // route tests the guardian fight and pickup independently.
                var gymir = game.FindCreature(GlobalVars.cid_Gymir);
                var sword = gymir.FindItem("Mimming");
                if (sword.InUse) gymir.RemoveItem(sword);
                gymir.Items.Extract(sword);
                hero.AddItem(sword);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(sword.CLSID, GlobalVars.cid_Freyr));
                VillageShop.Equip(game, sword, true);
                Assert.AreSame(sword, hero.PrimaryWeapon);
                Assert.AreEqual(level, hero.Level);
                Assert.AreEqual(strength, hero.Strength);
                Assert.AreEqual(min + 41, hero.DBMin);
                Assert.AreEqual(max + 215, hero.DBMax);

                // Select opposite ends of the Viking's 56–240 roll and inspect
                // the actual damage before recovery or movement can intervene.
                var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                rat.HPMax = rat.HPCur = 300;
                int turn = hero.Turn;
                bool high = level == strength;
                using (new SeededEngine(high ? 12 : 146))
                    game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                Console.WriteLine($"Mimming L{level} S{strength} dealt {300 - rat.HPCur}");
                Assert.AreEqual(high ? 240 : 56, 300 - rat.HPCur);
                Assert.AreSame(hero, rat.LastAttacker);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreSame(sword, hero.PrimaryWeapon);

                // Stage only the approach. Freyr must remove the equipped blade.
                var freyr = game.FindCreature(GlobalVars.cid_Freyr);
                var hall = freyr.CurrentField;
                hero.TransferTo(freyr.LayerID, hall.Coords.X, hall.Coords.Y, freyr.PosX - 1, freyr.PosY,
                    StaticData.MapArea, true, false);
                Act(game, CreatureAction.caWait, 0);
                Assert.AreSame(sword, freyr.FindItem("Mimming"));
                Assert.AreSame(freyr, sword.Owner);
                Assert.IsNull(hero.PrimaryWeapon);
                Assert.AreEqual(min, hero.DBMin);
                Assert.AreEqual(max, hero.DBMax);
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(sword.CLSID, GlobalVars.cid_Freyr));
                if (level == 30 && strength == 30) {
                    game.SaveGame(9);
                    game.LoadGame(9);
                    Assert.AreEqual(0, CountItems(game.Player, "Mimming"));
                    Assert.AreEqual(0, CountItems(game.FindCreature(GlobalVars.cid_Gymir), "Mimming"));
                    Assert.AreEqual(1, CountItems(game.FindCreature(GlobalVars.cid_Freyr), "Mimming"));
                    Assert.AreEqual(min, game.Player.DBMin);
                    Assert.AreEqual(max, game.Player.DBMax);
                    Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
