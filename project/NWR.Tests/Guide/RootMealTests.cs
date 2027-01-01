using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class RootMealTests
    {
        [Test]
        public void GnarledRootAndCuringShareHealingAndFullHealthGain()
        {
            using var seed = new SeededEngine(71);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (bool full in new[] { false, true }) {
                int? healed = null;
                foreach (string sign in new[] { "Potion_Curing", "GnarledRoot" }) {
                    using var game = TravelTests.Load();
                    var hero = game.Player;
                    int carried = NWR.Tests.Quests.QuestAcquisitionTests.CountItems(hero, sign);
                    var item = TestWorld.SpawnItem(hero, sign, 1, true);
                    item.State = ItemState.is_Normal;
                    hero.Satiety = 500;
                    int max = hero.HPMax_Renamed, turn = hero.Turn;
                    int start = full ? max : max - 10;
                    hero.HPCur = start;
                    using (new SeededEngine(27))
                        game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
                    // Measure before natural recovery or hunger ticks.
                    Assert.Greater(hero.HPCur, start);
                    Assert.AreEqual(full ? max + 1 : max, hero.HPMax_Renamed);
                    healed ??= hero.HPCur - start;
                    Assert.AreEqual(healed.Value, hero.HPCur - start);
                    Assert.AreEqual(sign == "GnarledRoot" ? 530 : 500, hero.Satiety);
                    Assert.AreEqual(carried, NWR.Tests.Quests.QuestAcquisitionTests.CountItems(hero, sign));
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    game.SaveGame(9);
                    game.LoadGame(9);
                    Assert.AreEqual(full ? max + 1 : max, game.Player.HPMax_Renamed);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void BleachedRootChangesConstitutionByItemState()
        {
            using var seed = new SeededEngine(71);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (var (state, gain) in new[] {
                (ItemState.is_Normal, 1), (ItemState.is_Blessed, 2), (ItemState.is_Cursed, -1)
            }) {
                using var game = TravelTests.Load();
                var hero = game.Player;
                hero.Satiety = 500;
                int initial = hero.Constitution;
                foreach (int roll in new[] { 12, 35 }) {
                    var root = TestWorld.SpawnItem(hero, "BleachedRoot", 1, true);
                    root.State = state;
                    int food = hero.Satiety, turn = hero.Turn;
                    using (new SeededEngine(roll))
                        game.DoPlayerAction(CreatureAction.caItemUse, root.UID);
                    Assert.AreEqual(food + 4, hero.Satiety);
                    Assert.IsNull(hero.FindItem("BleachedRoot"));
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    initial += gain;
                    Assert.AreEqual(initial, hero.Constitution);
                }
                game.SaveGame(9);
                game.LoadGame(9);
                Assert.AreEqual(initial, game.Player.Constitution);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
