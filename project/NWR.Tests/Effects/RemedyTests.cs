using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Map;

namespace NWR.Tests.Effects
{
    // Ragnarok Strategy Guide, Remedies, printed pp. 62–64.
    // Isolate item use from the route that caused each condition.
    [TestFixture]
    public class RemedyTests
    {
        private static Player WithConditions(params EffectID[] conditions)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            NWGameSpace game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            Player player = game.Player;
            foreach (EffectID id in conditions) {
                TestWorld.ApplyEffect(player, id);
                Assert.IsNotNull(player.Effects.FindEffectByID(id), id.ToString());
            }
            return player;
        }

        private static void Consume(Player player, string sign, ItemState state)
        {
            Item item = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            player.UseItem(item, null);
            Assert.AreEqual(-1, player.Items.IndexOf(item), sign + " was not consumed");
        }

        private static void CheckLastTick(EffectID condition, ItemState? remedy, CreatureState expected)
        {
            Player player = WithConditions();
            player.AddEffect(condition, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
            Assert.AreEqual(1, player.Effects.FindEffectByID(condition).Duration);
            Assert.AreEqual(CreatureState.Alive, player.State);
            if (remedy.HasValue) {
                Consume(player, "Potion_Curing", remedy.Value);
            }
            player.DoTurn();
            Assert.AreEqual(expected, player.State, condition + " with " + remedy);
            Assert.IsNull(player.Effects.FindEffectByID(condition));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // Guide pp. 62–63. The remake models missing eyes and legs as effects.
        // Probe actual field of view and a step, independently of the status text.
        [Test]
        public void RegenerationAndCuring_SeparateSightFromWalkingAfterReload()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using (new SeededEngine(63))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                int x = hero.PosX - 1, y = hero.PosY;
                var tile = hero.CurrentField.GetTile(x, y);
                Assert.IsNull(hero.CurrentField.FindCreature(x, y));
                Assert.IsTrue(hero.CanMove(hero.CurrentField, x, y));
                hero.WaitTurn();
                Assert.IsTrue(tile.HasState(BaseTile.TS_SEEN));
                var ring = TestWorld.SpawnItem(hero, "Ring_Regeneration", 1, true);
                ring.State = ItemState.is_Normal;
                hero.WearItem(ring);
                Assert.IsTrue(ring.InUse);
                hero.Strength = 20;
                hero.HPCur = 3;
                foreach (var id in new[] { EffectID.eid_EyesMissing, EffectID.eid_LegsMissing,
                                           EffectID.eid_Blindness }) {
                    hero.AddEffect(id, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                }
                hero.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 1, "");
                Assert.IsFalse(hero.HasTurn());
                game.TurnState = TurnState.Skip;
                game.ProcessGameStep();
                Assert.IsTrue(hero.HasTurn());
                Assert.AreEqual(8, hero.HPCur);
                Assert.AreEqual(TurnState.Done, game.TurnState);
                game.ProcessGameStep();
                hero.WaitTurn();
                Assert.IsFalse(tile.HasState(BaseTile.TS_SEEN));
                hero.MoveTo(x, y);
                Assert.AreEqual(x + 1, hero.PosX);
                DrinkCure(game, ItemState.is_Normal);
                Assert.IsFalse(hero.Blindness);
                game.SaveGame(slot);
            }
            using (new SeededEngine(63))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                int x = hero.PosX - 1, y = hero.PosY;
                Assert.IsTrue(hero.FindItem("Ring_Regeneration").InUse);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_EyesMissing));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_LegsMissing));
                hero.WaitTurn();
                Assert.IsTrue(hero.CurrentField.GetTile(x, y).HasState(BaseTile.TS_SEEN));
                hero.MoveTo(x, y);
                Assert.AreEqual(x + 1, hero.PosX);
                DrinkCure(game, ItemState.is_Blessed);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_EyesMissing));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_LegsMissing));
                hero.MoveTo(x, y);
                Assert.AreEqual(x, hero.PosX);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void DrinkCure(NWGameSpace game, ItemState state)
        {
            var hero = game.Player;
            var potion = TestWorld.SpawnItem(hero, "Potion_Curing", 1, true);
            potion.State = state;
            int vials = QuestAcquisitionTests.CountItems(hero, "Vial");
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
            Assert.AreEqual(-1, hero.Items.IndexOf(potion));
            Assert.AreEqual(vials + 1, QuestAcquisitionTests.CountItems(hero, "Vial"));
        }

        [Test]
        public void Fever_LastTickIsFatalUnlessCured()
        {
            CheckLastTick(EffectID.eid_Fever, null, CreatureState.Dead);
            CheckLastTick(EffectID.eid_Fever, ItemState.is_Normal, CreatureState.Alive);
        }

        [Test]
        public void Contamination_LastTickRequiresBlessedCure()
        {
            CheckLastTick(EffectID.eid_Contamination, ItemState.is_Normal, CreatureState.Dead);
            CheckLastTick(EffectID.eid_Contamination, ItemState.is_Blessed, CreatureState.Alive);
        }

        [Test]
        public void NormalCuring_RemovesFeverAndWithering_ButLeavesContaminationAndLycanthropy()
        {
            Player player = WithConditions(EffectID.eid_Fever, EffectID.eid_Withered,
                EffectID.eid_Contamination, EffectID.eid_Lycanthropy);
            Consume(player, "Potion_Curing", ItemState.is_Normal);
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Fever));
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Withered));
            Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Contamination));
            Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Lycanthropy));
        }

        [Test]
        public void BlessedCuring_RemovesContaminationLycanthropyAndVertigo_ButLeavesStoning()
        {
            Player player = WithConditions(EffectID.eid_Contamination, EffectID.eid_Lycanthropy,
                EffectID.eid_Vertigo, EffectID.eid_Stoning);
            Assert.IsFalse(player.Prowling);
            Consume(player, "Potion_Curing", ItemState.is_Blessed);
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Contamination));
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Lycanthropy));
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Vertigo));
            Assert.IsTrue(player.Stoning);
        }

        [Test]
        public void ClayLump_StopsPetrificationAndRestoresTurn_GreenLumpDoesNot()
        {
            Player player = WithConditions(EffectID.eid_Stoning, EffectID.eid_Fever);
            Assert.IsFalse(player.HasTurn());
            Consume(player, "GreenLump", ItemState.is_Normal);
            Assert.IsTrue(player.Stoning);
            Assert.IsFalse(player.HasTurn());
            Consume(player, "ClayLump", ItemState.is_Normal);
            Assert.IsFalse(player.Stoning);
            Assert.IsTrue(player.HasTurn());
            Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Fever));
        }

        [Test]
        public void PhasingPotion_AllowsEscapeFromPhaseTrapThroughRock()
        {
            Player player = WithConditions(EffectID.eid_PhaseTrap);
            int x = player.PosX - 1;
            int y = player.PosY;
            var field = player.CurrentField;
            Assert.IsNull(field.FindCreature(x, y));
            field.GetTile(x, y).Background = PlaceID.pid_Rock;
            string message = "";
            Assert.AreEqual(TrapResult.EscapeBreak, player.GetEntrapRes(ref message));
            Assert.IsFalse(player.CanMove(field, x, y));

            Consume(player, "Potion_Phasing", ItemState.is_Normal);
            Assert.AreEqual(TrapResult.Absent, player.GetEntrapRes(ref message));
            player.MoveTo(x, y);
            Assert.AreEqual(x, player.PosX);
            Assert.AreEqual(y, player.PosY);
        }
    }
}
