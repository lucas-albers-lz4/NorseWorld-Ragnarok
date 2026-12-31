using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class GiollAccessTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static void EquipOrDrink(NWGameSpace game, string sign, CreatureAction action)
        {
            var item = TestWorld.SpawnItem(game.Player, sign, 1, true);
            item.State = ItemState.is_Normal;
            QuestAcquisitionTests.Act(game, action, item.UID);
        }

        // Only the starting location and supplies are staged. Keep the generated
        // guard, fog, traps and gate in the slot8 Viking world.
        private static NWCreature Start(NWGameSpace game, bool insulated = false)
        {
            var hero = game.Player;
            if (insulated) EquipOrDrink(game, "Ring_Insulation", CreatureAction.caItemWear);
            hero.TransferTo(GlobalVars.Layer_Midgard, 5, 6, 57, 8, StaticData.MapArea, true, false);
            var field = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Land_GiollRiver, field.LandID);
            Assert.AreEqual(new ExtPoint(57, 8), hero.Location);
            Assert.AreEqual(PlaceID.pid_StairsDown, field.GetTile(63, 8).ForeBase);
            var guard = game.FindCreature(GlobalVars.cid_Harbard);
            Assert.IsNotNull(guard);
            Assert.AreSame(guard, field.FindCreature(63, 8));
            return guard;
        }

        private static void Step(NWGameSpace game, int direction)
        {
            game.DoPlayerAction(CreatureAction.caMove, direction);
            game.ProcessGameStep();
        }

        [Test]
        public void Harbard_InterceptsVisibleAndPhasingApproaches()
        {
            foreach (bool phase in new[] { false, true })
            using (new SeededEngine(59)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var guard = Start(game);
                    var hero = game.Player;
                    if (phase) EquipOrDrink(game, "Potion_Phasing", CreatureAction.caItemUse);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                    Assert.AreEqual(new ExtPoint(58, 8), hero.Location);
                    Assert.AreEqual(phase, hero.Effects.FindEffectByID(EffectID.eid_Phase) != null);
                    Assert.IsTrue(guard.CheckVisible(hero));
                    Step(game, Directions.DtEast);
                    Assert.AreEqual(new ExtPoint(59, 8), hero.Location);
                    Assert.AreSame(guard, hero.LastAttacker);
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    Assert.AreEqual(CreatureState.Alive, guard.State);
                }
            }
        }

        private static void ReachStair(NWGameSpace game, bool insulated)
        {
            var guard = Start(game, insulated);
            var hero = game.Player;
            EquipOrDrink(game, "Ring_Invisibility", CreatureAction.caItemWear);
            for (int x = 58; x <= 62; x++) {
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                Assert.AreEqual(new ExtPoint(x, 8), hero.Location);
                Assert.IsFalse(guard.CheckVisible(hero));
            }
            Assert.IsNull(hero.CurrentField.FindCreature(63, 8));
            Step(game, Directions.DtEast);
            Assert.AreEqual(new ExtPoint(63, 8), hero.Location);
            Assert.AreSame(hero.CurrentField, guard.CurrentField);
            Assert.AreEqual(CreatureState.Alive, guard.State);
        }

        [Test]
        public void Invisibility_StillRisksHarbardsReturnToHisPost()
        {
            using (new SeededEngine(59)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    ReachStair(game, false);
                    Assert.AreSame(game.FindCreature(GlobalVars.cid_Harbard), game.Player.LastAttacker);
                    Assert.AreEqual(CreatureState.Dead, game.Player.State);
                }
            }
        }

        private static void CheckLanding(NWGameSpace game)
        {
            var hero = game.Player;
            Assert.AreEqual(GlobalVars.Layer_Niflheim, hero.LayerID);
            Assert.AreEqual(new ExtPoint(2, 0), hero.CurrentField.Coords);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsTrue(hero.FindItem("Ring_Insulation").InUse);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Cold), 0);
            var guard = game.FindCreature(GlobalVars.cid_Harbard);
            Assert.AreEqual(CreatureState.Alive, guard.State);
            Assert.AreEqual(GlobalVars.Land_GiollRiver, guard.CurrentField.LandID);
        }

        [Test]
        public void Invisibility_PassLivingGuard_InsulationSurvivesNiflheimAndReload()
        {
            // A selected timing lets both variants pass the patrolling guard.
            foreach (bool insulated in new[] { false, true })
            using (new SeededEngine(63)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                ExtPoint landing;
                using (var game = TravelTests.Load()) {
                    ReachStair(game, insulated);
                    var hero = game.Player;
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
                    Assert.AreEqual(insulated, hero.GetAbility(AbilityID.Resist_Cold) > 0);
                    if (!insulated) {
                        Step(game, Directions.DtNadir);
                        Assert.AreEqual(GlobalVars.Layer_Niflheim, hero.LayerID);
                        Assert.AreEqual(new ExtPoint(2, 0), hero.CurrentField.Coords);
                        Assert.AreEqual(CreatureState.Dead, hero.State);
                        Assert.IsTrue(((TestHost)GlobalVars.nwrHost).Messages.Contains(BaseLocale.GetStr(RS.rs_FrozeToDeath)));
                        continue;
                    }
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
                    CheckLanding(game);
                    landing = hero.Location;
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    CheckLanding(game);
                    Assert.AreEqual(landing, game.Player.Location);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
