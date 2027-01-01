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
    public class StackRangeTests
    {
        [Test]
        public void CrudeSpear_RangeUsesStackWeight() => CheckRange("CrudeSpear", 7, 3);

        [Test]
        public void FlintKnife_RangeUsesStackWeight() => CheckRange("FlintKnife", 9, 6);

        private static void CheckRange(string sign, int single, int stacked)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8",
                SaveLoadScenarios.TestSlot);
            Fire(1, single);
            Fire(1, single + 1);
            Fire(10, stacked);
            Fire(10, stacked + 1);

            void Fire(int count, int distance)
            {
                using var seed = new SeededEngine(59);
                using var game = TravelTests.Load();
                var hero = game.Player;
                hero.DropAll();
                hero.Strength = 18;
                var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
                TestWorld.ClearCreatures(field);
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
                hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, 5, 8, StaticData.MapArea, true, false);
                var stack = TestWorld.SpawnItem(hero, sign, count, true);
                stack.State = ItemState.is_Normal;
                hero.WearItem(stack);
                Assert.IsTrue(stack.InUse);
                Assert.AreEqual(count, CountItems(hero, sign));
                var target = game.AddCreatureEx(hero.LayerID, 1, 1, 5 + distance, 8, game.FindDataEntry("Rat").GUID);
                target.HPMax = target.HPCur = 100;
                int turn = hero.Turn;
                using (new SeededEngine(61))
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
                // LastAttacker records contact even when the accuracy roll misses.
                Assert.AreSame(distance == (count == 1 ? single : stacked) ? hero : null, target.LastAttacker,
                    $"{sign} x{count}, target {distance} tiles away");
                Assert.AreEqual(count - 1, CountItems(hero, sign));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
