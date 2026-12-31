using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class FumeFallbackTests
    {
        private static Item Supply(Player hero, string sign, int count = 1)
        {
            var item = TestWorld.SpawnItem(hero, sign, count, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            item.Bonus = 0;
            return item;
        }

        // Keep both actors stationary so the same first shot and the same
        // recoverable stack are available in each replay. Only wand charges vary.
        private static void Clear(sbyte charges, int turns, int xpGain, int chargesLeft)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using (new SeededEngine(59))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                int layer = GlobalVars.Layer_Svartalfheim3;
                var field = game.GetField(layer, 1, 2);
                TestWorld.ClearCreatures(field);
                // A stale actor behind the Fume makes the driver sidestep to
                // avoid hitting a bystander, adding a move each way for recovery.
                for (int x = 0; x < 19; x++) Assert.IsNull(field.FindCreature(x, 10));
                field.Items.Clear();
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
                hero.TransferTo(layer, 1, 2, 20, 10, StaticData.MapArea, true, false);
                var elder = game.FindCreature(GlobalVars.cid_Oldman);
                elder.TransferTo(layer, 1, 2, 21, 10, StaticData.MapArea, true, false);
                var fume = field.AddCreature(19, 10, game.FindDataEntry("WeirdFume").GUID);
                elder.Stamina = fume.Stamina = -1000;
                Assert.IsTrue(elder.IsEnemy(fume));
                Assert.IsFalse(elder.FieldCleared);
                int hp = elder.HPCur;

                // Give the Viking a Woodsman's starting longbow skill.
                hero.SetAbility(AbilityID.Ab_LongBow, 50);
                hero.RemoveItem(hero.PrimaryWeapon);
                var reserve = Supply(hero, "Arrow", 20);
                hero.DropItem(reserve);
                hero.WearItem(Supply(hero, "LongBow"));
                hero.WearItem(Supply(hero, "Arrow"));
                var ice = Supply(hero, "Wand_Ice");
                ice.Bonus = charges;
                Assert.AreEqual(1, hero.FindItem("Arrow").Count);
                Assert.IsTrue(hero.FindItem("Arrow").InUse);
                Assert.AreSame(reserve, field.FindItem(20, 10));
                Assert.AreEqual(20, reserve.Count);

                int turn = hero.Turn, xp = hero.Experience;
                using (new SeededEngine(1)) {
                    FieldPlay.ClearAndReturn(game, elder, 30, avoidTraps: true, requireXP: false, fightFume: true);
                }
                Assert.AreEqual(CreatureState.Dead, fume.State);
                Assert.AreEqual(turn + turns, hero.Turn);
                Assert.AreEqual(xp + xpGain, hero.Experience);
                Assert.AreEqual(chargesLeft, ice.Bonus);
                Assert.IsNull(hero.FindItem("Arrow"));
                if (chargesLeft > 0) {
                    Assert.AreSame(reserve, field.FindItem(20, 10));
                    Assert.AreEqual(20, reserve.Count);
                } else {
                    Assert.AreEqual(-1, field.Items.IndexOf(reserve));
                }
                Assert.AreEqual(hp, elder.HPCur);
                Assert.IsTrue(hero.IsNear(elder.Location));
                Assert.IsTrue(elder.FieldCleared);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void LastArrow_ChargedIceLeavesReserveOnFloor()
        {
            Clear(6, turns: 4, xpGain: 0, chargesLeft: 3);
        }

        [Test]
        public void LastArrow_EmptyIceRecoversAndFiresReserve()
        {
            Clear(0, turns: 23, xpGain: 12, chargesLeft: 0);
        }

        [Test]
        public void LastArrow_IceRunsOutAndFumeThawsBeforeRecoveryKill()
        {
            Clear(1, turns: 24, xpGain: 12, chargesLeft: 0);
        }
    }
}
