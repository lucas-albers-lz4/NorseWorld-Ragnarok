using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class LethalConsumptionTests
    {
        [Test]
        public void FatalScrollAndPotionConsumeOnlyTheUsedItemInsideOrOutsideABag()
        {
            using var seed = new SeededEngine(58);
            foreach (string sign in new[] { "Scroll_Flame", "Potion_Curing" })
            foreach (bool packed in new[] { false, true }) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
                using var game = TravelTests.Load();
                var hero = game.Player;
                var field = hero.CurrentField;
                var spare = TestWorld.SpawnItem(hero, sign, 1, true);
                var dose = TestWorld.SpawnItem(hero, sign, 1, true);
                spare.State = dose.State = sign == "Scroll_Flame" ? ItemState.is_Normal : ItemState.is_Cursed;
                var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                if (packed) {
                    Assert.IsTrue(hero.PutInBag(bag, spare));
                    Assert.IsTrue(hero.PutInBag(bag, dose));
                }

                hero.HPCur = 1;
                game.DoPlayerAction(CreatureAction.caItemUse, dose.UID);
                Assert.AreEqual(CreatureState.Dead, hero.State, sign);
                Assert.AreSame(field, bag.Owner);
                Assert.AreEqual(-1, field.Items.IndexOf(dose));
                Assert.AreEqual(-1, bag.Contents.IndexOf(dose));
                if (packed) {
                    Assert.AreEqual(1, bag.Contents.Count);
                    Assert.AreSame(spare, bag.Contents[0]);
                    Assert.AreSame(bag, spare.Owner);
                } else {
                    Assert.AreSame(field, spare.Owner);
                    Assert.GreaterOrEqual(field.Items.IndexOf(spare), 0);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
