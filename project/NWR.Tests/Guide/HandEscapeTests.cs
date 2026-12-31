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
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // TRAP-04, guide pp. 63–64. Characterize the remake independently of
    // the guide's hand-dependent escape rules. Both kits carry the same gear.
    [TestFixture]
    public class HandEscapeTests
    {
        private static NWGameSpace Start(bool occupied)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            var game = HarnessBootstrap.Init(root);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            field.Creatures.Clear();
            field.Items.Clear();
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            hero.TransferTo(field.Layer.EntryID, 4, 4, 10, 10, StaticData.MapArea, true, false);
            var shield = TestWorld.SpawnItem(hero, "Shield_1", 1, true);
            shield.State = ItemState.is_Normal;
            if (occupied) hero.WearItem(shield);
            else hero.RemoveItem(hero.PrimaryWeapon);
            CheckHands(hero, occupied);
            return game;
        }

        private static void CheckHands(Player hero, bool occupied)
        {
            var mace = hero.FindItem("Mace");
            var shield = hero.FindItem("Shield_1");
            Assert.IsNotNull(mace);
            Assert.IsNotNull(shield);
            Assert.AreSame(occupied ? mace : null, hero.PrimaryWeapon);
            Assert.AreSame(occupied ? shield : null, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
        }

        private static void WalkAway(NWGameSpace game, bool occupied)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            string message = "";
            Assert.AreEqual(TrapResult.Absent, hero.GetEntrapRes(ref message));
            // First move out, then take another ordinary step under player control.
            for (int x = 10; x >= 9; x--) {
                Assert.AreSame(hero, field.FindCreature(x, 10));
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                Assert.AreSame(field, hero.CurrentField);
                Assert.AreEqual(x - 1, hero.PosX);
                Assert.AreEqual(10, hero.PosY);
                Assert.AreSame(hero, field.FindCreature(x - 1, 10));
                Assert.AreNotSame(hero, field.FindCreature(x, 10));
                CheckHands(hero, occupied);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void RubbleAndTree_BlockEntryButPermitExitWithFreeOrOccupiedHands()
        {
            foreach (bool occupied in new[] { false, true })
            foreach (var obstacle in new[] { "tree", "rubble ground", "rubble cover" })
            using (new SeededEngine(58))
            using (var game = Start(occupied)) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var tile = field.GetTile(10, 10);
                // Stage terrain under the hero. Jagredin leaves background rubble
                // while the disruption horn can produce foreground rubble.
                if (obstacle == "rubble ground") tile.Background = PlaceID.pid_Rubble;
                else tile.Foreground = (ushort)(obstacle == "tree" ? PlaceID.pid_Tree : PlaceID.pid_Rubble);
                Assert.IsFalse(hero.CanMove(field, 10, 10), obstacle);
                WalkAway(game, occupied);
                Assert.IsFalse(hero.CanMove(field, 10, 10), obstacle);
            }
        }

        private static void CheckMelee(string sign, bool occupied, bool hit)
        {
            using (new SeededEngine(58))
            using (var game = Start(occupied)) {
                var hero = game.Player;
                var foe = hero.CurrentField.AddCreature(11, 10, game.FindDataEntry(sign).GUID);
                foe.ToHit = hit ? 150 : 0;
                foe.DBMin = foe.DBMax = 8;
                int hp = hero.HPCur;
                int turn = hero.Turn;
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                messages.Clear();
                using (new SeededEngine(1))
                    Assert.AreEqual(hit, foe.AttackTo(AttackKind.Melee, hero, null, null), sign);
                if (hit) Assert.Less(hero.HPCur, hp, sign);
                else Assert.AreEqual(hp, hero.HPCur, sign);
                Assert.AreEqual(turn, hero.Turn, sign);
                CheckHands(hero, occupied);
                WalkAway(game, occupied);
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_YouCannotBreakFree));
            }
        }

        [Test]
        public void RedOoze_HitAndMissAllowImmediateMovementWithoutAFalseHoldWarning()
        {
            // AttackSpecialEffect runs before the hit roll. Neither outcome
            // currently applies a restraint, regardless of the hero's equipment.
            foreach (bool occupied in new[] { false, true }) {
                CheckMelee("RedOoze", occupied, true);
                CheckMelee("RedOoze", occupied, false);
            }
        }

        [Test]
        public void Roc_MeleeDoesNotEstablishAGrabWithEitherHandSetup()
        {
            // The Roc's carry attack remains a stub. No release is needed.
            foreach (bool occupied in new[] { false, true })
                CheckMelee("Roc", occupied, true);
        }

        [Test]
        public void PitTrap_FailedClimbThenEscapeWithZeroOneOrTwoHandsFree() => CheckPitEscape(Pause.None);

        [Test]
        public void PitTrap_WaitDoesNotTrapTheHeroTwice() => CheckPitEscape(Pause.Wait);

        [Test]
        public void PitTrap_LoadDoesNotTrapTheHeroTwice() => CheckPitEscape(Pause.Reload);

        private enum Pause { None, Wait, Reload }

        private static void CheckPitEscape(Pause pause)
        {
            foreach (bool right in new[] { false, true })
            foreach (bool left in new[] { false, true })
            using (new SeededEngine(58))
            using (var game = Start(false)) {
                var hero = game.Player;
                var mace = hero.FindItem("Mace");
                var shield = hero.FindItem("Shield_1");
                if (right) hero.WearItem(mace);
                if (left) hero.WearItem(shield);
                void CheckPosition(int x)
                {
                    Assert.AreEqual(x, hero.PosX);
                    Assert.AreEqual(10, hero.PosY);
                    Assert.AreSame(hero, hero.CurrentField.FindCreature(x, 10));
                    Assert.AreSame(right ? mace : null, hero.PrimaryWeapon);
                    Assert.AreSame(left ? shield : null, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                }
                CheckPosition(10);
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                var pit = (NWTile)hero.CurrentField.GetTile(9, 10);
                pit.Foreground = PlaceID.pid_PitTrap;
                pit.Trap_Discovered = false;
                // Reset the roll before each real move so all four kits face
                // the same pit depth, failed climb and successful climb.
                void West(int seed)
                {
                    using var roll = new SeededEngine(seed);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                }
                West(58);
                CheckPosition(9);
                Assert.IsTrue(pit.Trap_Discovered);
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_YouFallIntoPit));
                var trapped = hero.Effects.FindEffectByID(EffectID.eid_PitTrap);
                Assert.IsNotNull(trapped);
                int duration = trapped.Duration;
                messages.Clear();
                West(8);
                CheckPosition(9);
                Assert.AreEqual(duration - 1, trapped.Duration);
                Assert.IsTrue(messages.Exists(text => {
                    for (int id = RS.rs_PitTrapGetoutBreak_First; id <= RS.rs_PitTrapGetoutBreak_Last; id++)
                        if (text == BaseLocale.GetStr(id)) return true;
                    return false;
                }), "Missing failed climb message");
                int PitCount()
                {
                    int count = 0;
                    for (int i = 0; i < hero.Effects.Count; i++)
                        if (hero.Effects[i].CLSID == (int)EffectID.eid_PitTrap) count++;
                    return count;
                }
                Assert.AreEqual(1, PitCount());
                messages.Clear();
                if (pause == Pause.Wait) {
                    QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                } else if (pause == Pause.Reload) {
                    game.SaveGame(9);
                    game.LoadGame(9);
                    hero = game.Player;
                    mace = hero.FindItem("Mace");
                    shield = hero.FindItem("Shield_1");
                    pit = (NWTile)hero.CurrentField.GetTile(9, 10);
                }
                CheckPosition(9);
                Assert.AreEqual(1, PitCount(), "Only one fall on entering the pit");
                Assert.AreEqual(duration - (pause == Pause.Wait ? 2 : 1),
                    hero.Effects.FindEffectByID(EffectID.eid_PitTrap).Duration);
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_YouFallIntoPit));
                West(14);
                CheckPosition(8);
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_PitTrapGetoutOk));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_PitTrap));
                // The previously unsuccessful roll must now move freely.
                West(8);
                CheckPosition(7);
                Assert.AreEqual(PlaceID.pid_PitTrap, pit.ForeBase);
                // Walking back in is a fresh fall, even after discovering the pit.
                messages.Clear();
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                CheckPosition(8);
                Assert.AreEqual(0, PitCount());
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                CheckPosition(9);
                Assert.AreEqual(1, PitCount());
                Assert.AreEqual(1, messages.FindAll(m => m == BaseLocale.GetStr(RS.rs_YouFallIntoPit)).Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void PhaseTrap_StopsMovementUntilPhasingWithFreeOrOccupiedHands()
        {
            // Positive control for a real movement restraint on the same open path.
            foreach (bool occupied in new[] { false, true })
            using (new SeededEngine(58))
            using (var game = Start(occupied)) {
                var hero = game.Player;
                TestWorld.ApplyEffect(hero, EffectID.eid_PhaseTrap);
                string message = "";
                Assert.AreEqual(TrapResult.EscapeBreak, hero.GetEntrapRes(ref message));
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                Assert.AreEqual(10, hero.PosX);
                Assert.AreEqual(10, hero.PosY);
                var potion = TestWorld.SpawnItem(hero, "Potion_Phasing", 1, true);
                potion.State = ItemState.is_Normal;
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
                Assert.AreEqual(-1, hero.Items.IndexOf(potion));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
                CheckHands(hero, occupied);
                WalkAway(game, occupied);
            }
        }
    }
}
