using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class TimeStopTests
    {
        private const string Scroll = "Scroll_TimeStop";

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private sealed class DurationRoll(bool maximum) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue is 21 or 27 ? (maximum ? maxValue - 1 : 0) : base.Next(maxValue);
        }

        private static void Read(NWGameSpace game, ItemState state, bool maximum = false)
        {
            var scroll = TestWorld.SpawnItem(game.Player, Scroll, 1, true);
            scroll.State = state;
            using (new SeededEngine(new DurationRoll(maximum)))
                game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            Assert.IsNull(game.Player.FindItem(Scroll));
        }

        [Test]
        public void Village_DurationEndpointsAndCursedReaderRecovery()
        {
            foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed })
            foreach (bool maximum in new[] { false, true }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var hero = game.Player;
                var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
                int before = guard.Turn;
                int duration = state == ItemState.is_Blessed ? (maximum ? 126 : 100) : (maximum ? 30 : 10);
                bool cursed = state == ItemState.is_Cursed;
                var effect = cursed ? EffectID.eid_HurtleThroughTime : EffectID.eid_TimeStop;
                Read(game, state, maximum);
                Assert.AreEqual(!cursed, game.TimeStop);
                Assert.AreEqual(duration, hero.Effects.FindEffectByID(effect).Duration);
                Assert.AreEqual(cursed ? TurnState.Skip : TurnState.Done, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(duration - 1, hero.Effects.FindEffectByID(effect).Duration);
                Assert.AreEqual(1, hero.Turn);
                if (cursed) {
                    Assert.Greater(guard.Turn, before);
                    game.SaveGame(9);
                    game.LoadGame(9);
                    hero = game.Player;
                    for (int left = duration - 1; left > 0; left--) {
                        Assert.AreEqual(TurnState.Skip, game.TurnState);
                        Assert.AreEqual(left, hero.Effects.FindEffectByID(effect).Duration);
                        game.ProcessGameStep(delayForcedTurn: false);
                    }
                    Assert.IsNull(hero.Effects.FindEffectByID(effect));
                    Assert.AreEqual(duration, hero.Turn);
                    Assert.AreEqual(TurnState.Done, game.TurnState);
                    game.ProcessGameStep(delayForcedTurn: false);
                    Assert.AreEqual(duration + 1, hero.Turn);
                    Assert.IsTrue(hero.Location.Equals(33, 11));
                    Assert.IsNull(hero.FindItem(Scroll));
                } else {
                    Assert.AreEqual(before, guard.Turn);
                }
                FieldPlay.RequireControl(game);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void BazaarAndMimerWell_AllThreeStatesSpendOneTurnWithoutEitherEffect()
        {
            foreach (bool well in new[] { false, true }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var hero = game.Player;
                if (well) {
                    hero.SetAbility(AbilityID.Ab_Swimming, 2);
                    // Keep Aspenth from killing the reader before the first scroll.
                    game.FindCreature(GlobalVars.cid_Aspenth).AddEffect(EffectID.eid_Paralysis,
                        ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                    var gate = game.MimerWellEntrance;
                    hero.TransferTo(GlobalVars.Layer_Midgard, 5, 2, gate.PosX, gate.PosY, StaticData.MapArea, true, false);
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
                    game.ProcessGameStep();
                } else {
                    hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 2, 2, 8, 6, StaticData.MapArea, true, false);
                }
                foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed }) {
                    Assert.AreEqual(well ? GlobalVars.Land_MimerWell : GlobalVars.Land_Bazaar, hero.CurrentField.LandID);
                    int turn = hero.Turn;
                    var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                    messages.Clear();
                    Read(game, state);
                    Assert.IsFalse(game.TimeStop);
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime));
                    CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_YouOpenedMagicGate));
                    Assert.AreEqual(TurnState.Done, game.TurnState);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    FieldPlay.RequireControl(game);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void HillGiant_OnlyTheTransformedPlayerCanStopTime()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            var potion = TestWorld.SpawnItem(hero, "Potion_Transformation", 1, true);
            using (new SeededEngine(1)) {
                game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
                game.ProcessGameStep();
            }
            Assert.AreEqual("HillGiant", hero.Entry.Sign);
            Assert.IsFalse(hero.RestrictedForm);
            var giant = hero.CurrentField.AddCreature(32, 11, hero.CLSID);
            Item.GenItem(giant, game.FindDataEntry(Scroll).GUID, 1, true);
            var scroll = giant.FindItem(Scroll);
            scroll.State = ItemState.is_Normal;
            giant.UseItem(scroll, null);
            Assert.IsNull(giant.FindItem(Scroll));
            Assert.IsNull(giant.Effects.FindEffectByID(EffectID.eid_TimeStop));
            Assert.IsFalse(game.TimeStop);
            Read(game, ItemState.is_Normal);
            game.ProcessGameStep();
            Assert.IsTrue(game.TimeStop);
            Assert.AreEqual(9, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
            Assert.AreEqual(2, hero.Turn);
            game.SaveGame(9);
            game.LoadGame(9);
            Assert.AreEqual("HillGiant", game.Player.Entry.Sign);
            Assert.AreEqual(9, game.Player.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CheckOccupants(NWField field)
        {
            for (int i = 0; i < field.Creatures.Count; i++) {
                var actor = field.Creatures[i];
                Assert.AreSame(actor, field.FindCreature(actor.PosX, actor.PosY),
                    actor.Entry.Sign + " displaced at " + actor.Location);
            }
        }

        [Test]
        public void CrowdedGate_UsesOnlyFreeCornerWithoutDisplacingTheReader()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (new SeededEngine(58))
            using (var game = HarnessBootstrap.Init(root)) {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                game.LoadGame(slot);
                var hero = game.Player;
                var field = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
                for (int y = 0; y <= 6; y++) {
                    for (int x = 0; x <= 6; x++) {
                        var tile = field.GetTile(x, y);
                        tile.Background = (ushort)(x == y && x <= 1 ? PlaceID.pid_Grass : PlaceID.pid_Rock);
                        tile.Foreground = PlaceID.pid_Undefined;
                    }
                }
                Assert.IsNull(field.FindCreature(0, 0));
                Assert.IsNull(field.FindCreature(1, 1));
                hero.TransferTo(GlobalVars.Layer_Asgard, 0, 0, 1, 1, StaticData.MapArea, true, false);
                int before = field.Creatures.Count;
                var scroll = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
                scroll.State = ItemState.is_Normal;
                game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                game.ProcessGameStep();
                Assert.IsTrue(game.TimeStop);
                Assert.AreSame(hero, field.FindCreature(1, 1));
                Assert.AreEqual(before + 1, field.Creatures.Count);
                Assert.IsNotNull(field.FindCreature(0, 0));
                CheckOccupants(field);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ValhallaGate_HasDistinctOccupantsWhileTimeIsStoppedAndAfterReload()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (new SeededEngine(58)) {
                int count, duration;
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    hero.TransferTo(GlobalVars.Layer_Asgard, 0, 0, 36, 10, StaticData.MapArea, true, false);
                    var field = hero.CurrentField;
                    Assert.AreEqual(GlobalVars.Land_Valhalla, field.LandID);
                    CheckOccupants(field);
                    int before = field.Creatures.Count;
                    var scroll = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
                    scroll.State = ItemState.is_Blessed;
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    Assert.AreEqual(1, hero.Turn);
                    Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
                    Assert.IsTrue(game.TimeStop);
                    duration = hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration;
                    Assert.GreaterOrEqual(duration, 99);
                    Assert.LessOrEqual(duration, 126);
                    count = field.Creatures.Count;
                    Console.WriteLine("Valhalla gate added {0} creatures, {1} turns left", count - before, duration);
                    Assert.GreaterOrEqual(count - before, 5);
                    Assert.LessOrEqual(count - before, 17);
                    CheckOccupants(field);
                    game.SaveGame(slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.AreEqual(count, hero.CurrentField.Creatures.Count);
                    CheckOccupants(hero.CurrentField);
                    Assert.AreEqual(duration, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(duration - 1, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                    CheckOccupants(hero.CurrentField);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
