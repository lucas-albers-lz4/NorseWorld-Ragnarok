using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class BattleTimingTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private enum Start { Village, Vigrid, Valhalla, HandIn }

        [Test]
        public void CrossingAsgard_TimeStopFollowsHeroAndEachFieldTicksOnce()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            using (new SeededEngine(58))
            using (var game = HarnessBootstrap.Init(root)) {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", Slot);
                game.LoadGame(Slot);
                var hero = game.Player;
                var horn = TestWorld.SpawnItem(hero, "Gjall", 1, true);
                // Stage a walkable border. All four crossings below use normal movement.
                var west = game.GetField(GlobalVars.Layer_Asgard, 0, 0).GetTile(StaticData.FieldWidth - 1, 10);
                var east = game.GetField(GlobalVars.Layer_Asgard, 1, 0).GetTile(0, 10);
                west.Background = east.Background = PlaceID.pid_Floor;
                west.Foreground = east.Foreground = PlaceID.pid_Undefined;
                hero.TransferTo(GlobalVars.Layer_Asgard, 0, 0, StaticData.FieldWidth - 1, 10,
                    StaticData.MapArea, true, false);
                hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 4, "");
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, horn.UID);
                Assert.IsTrue(game.IsRagnarok);
                Cross(game, true, 2);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Cross(game, false, 1);
                Cross(game, true, 0);
                Cross(game, false, 0);
                var loki = game.FindCreature(GlobalVars.cid_Loki);
                int before = loki.Turn;
                game.Player.TransferTo(GlobalVars.Layer_Midgard, 3, 1, 7, 8, StaticData.MapArea, true, false);
                TestWorld.RunTurns(game, 1);
                Assert.AreEqual(GlobalVars.Layer_Midgard, game.Player.LayerID);
                Assert.Greater(loki.Turn, before);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void Cross(NWGameSpace game, bool east, int remaining)
        {
            var valhalla = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
            var vigrid = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
            var home = (NWTile)valhalla.GetTile(1, 1);
            var battle = (NWTile)vigrid.GetTile(1, 1);
            home.ScentAge = battle.ScentAge = 9;
            var loki = game.FindCreature(GlobalVars.cid_Loki);
            int before = loki.Turn;
            int rounds = (loki.Stamina + loki.Speed) / game.Player.Speed;
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, east ? Directions.DtEast : Directions.DtWest);
            Assert.AreSame(east ? vigrid : valhalla, game.Player.CurrentField, "crossing with " + remaining + " ticks left");
            Assert.AreEqual(remaining, Remaining(game));
            Assert.AreEqual(east && remaining > 0 ? 0 : rounds, loki.Turn - before, "Loki turns");
            Assert.AreEqual(remaining == 0 ? 8 : 9, home.ScentAge);
            Assert.AreEqual(east && remaining > 0 ? 9 : 8, battle.ScentAge);
        }

        [Test]
        public void Gjall_FirstDamageAndOutcomeAfterPersonalUseOrThreeDeliveries()
        {
            Fight(Start.Village, false);
            Fight(Start.HandIn, false);
        }

        [Test]
        public void TimeStop_PausesLocalFightersWhileRemoteCombatContinues()
        {
            Fight(Start.Village, true);
            Fight(Start.Vigrid, false);
            Fight(Start.Vigrid, true);
            Fight(Start.Valhalla, false);
            Fight(Start.Valhalla, true);
        }

        private static int Remaining(NWGameSpace game)
        {
            var effect = game.Player.Effects.FindEffectByID(EffectID.eid_TimeStop);
            return effect == null ? 0 : effect.Duration;
        }

        private static void Fight(Start start, bool stop)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            using (new SeededEngine(58))
            using (var game = HarnessBootstrap.Init(root)) {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", Slot);
                game.LoadGame(Slot);
                var hero = game.Player;
                var horn = TestWorld.SpawnItem(hero, "Gjall", 1, true);
                if (start == Start.HandIn) {
                    // Stage the recipients in the village. Each takes the actual gift on a wait.
                    Assert.AreEqual(QuestItemState.Completed, TestWorld.HandInArtefact(game,
                        "Gungnir", GlobalVars.iid_Gungnir, GlobalVars.cid_Odin, 1));
                    Assert.AreEqual(QuestItemState.Completed, TestWorld.HandInArtefact(game,
                        "Mjollnir", GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor, 1));
                    TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Heimdall);
                } else if (stop) {
                    var scroll = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
                    scroll.State = ItemState.is_Normal;
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
                    Assert.Greater(Remaining(game), 1);
                } else {
                    TestWorld.RunTurns(game, 1);
                }
                // Read in Midgard first to avoid summoning a gate on Vigrid.
                if (start == Start.Vigrid || start == Start.Valhalla) {
                    bool local = start == Start.Vigrid;
                    hero.TransferTo(GlobalVars.Layer_Asgard, local ? 1 : 0, 0, local ? 12 : 36, 10,
                        StaticData.MapArea, true, false);
                    hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 200, "");
                }
                Assert.AreEqual(start == Start.Vigrid ? GlobalVars.Land_Vigrid :
                    start == Start.Valhalla ? GlobalVars.Land_Valhalla : GlobalVars.Land_Village,
                    hero.CurrentField.LandID);
                Assert.AreEqual(start == Start.HandIn ? 2 : 1, hero.Turn);
                Assert.IsFalse(game.IsRagnarok);
                Assert.AreSame(hero, horn.Owner);

                // Match the starting deployment, not the random draws on later field turns.
                using (new SeededEngine(59)) {
                    int duration = Remaining(game);
                    int before = hero.Turn;
                    if (start == Start.HandIn) {
                        TestWorld.RunTurns(game, 1);
                        Assert.AreSame(game.FindCreature(GlobalVars.cid_Heimdall), horn.Owner);
                    } else {
                        game.DoPlayerAction(CreatureAction.caItemUse, horn.UID);
                        Assert.IsTrue(game.IsRagnarok);
                        CheckFighters(game, false);
                        game.ProcessGameStep();
                        Assert.AreSame(hero, horn.Owner);
                    }
                    Assert.IsTrue(game.IsRagnarok);
                    Assert.AreEqual(before + 1, game.Player.Turn);
                    bool paused = start == Start.Vigrid && stop;
                    int firstTurn = CheckFighters(game, !paused);
                    game.SaveGame(Slot);
                    game.LoadGame(Slot);
                    Assert.IsTrue(game.IsRagnarok);
                    Assert.AreEqual(before + 1, game.Player.Turn);
                    Assert.AreEqual(start == Start.HandIn ? QuestItemState.Completed : QuestItemState.Founded,
                        game.CheckQuestItem(GlobalVars.iid_Gjall, GlobalVars.cid_Heimdall));
                    Assert.AreEqual(firstTurn, CheckFighters(game, !paused));
                    Assert.AreEqual(Math.Max(0, duration - 1), Remaining(game));

                    // Compare the same fighter at the same elapsed time in all
                    // personal uses, including the first wait after restoring the slot.
                    var heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
                    for (int i = 2; i <= Math.Max(2, duration); i++) {
                        int previous = heimdall.Turn;
                        TestWorld.RunTurns(game, 1);
                        Assert.AreEqual(before + i, game.Player.Turn);
                        Assert.AreEqual(Math.Max(0, duration - i), Remaining(game));
                        Assert.AreEqual(!paused || i == duration, heimdall.Turn > previous);
                        if (paused) CheckFighters(game, i == duration);
                    }
                    Finish(game, start, before, duration, paused ? duration : 1);
                }
            }
        }

        private static int CheckFighters(NWGameSpace game, bool active)
        {
            var field = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
            int count = 0;
            bool damage = false;
            for (int i = 0; i < field.Creatures.Count; i++) {
                var actor = field.Creatures[i];
                if (actor.IsPlayer) continue;
                count++;
                Assert.AreEqual(active, actor.Turn > 0, actor.Entry.Sign);
                if (actor.HPCur < actor.HPMax_Renamed) damage = true;
            }
            Assert.AreEqual(10, count);
            Assert.AreEqual(active, damage);
            return game.FindCreature(GlobalVars.cid_Heimdall).Turn;
        }

        private static string Survivors(NWGameSpace game, params int[] ids)
        {
            var names = new List<string>();
            foreach (int id in ids) {
                if (game.GetVolatileState(id) == VolatileState.Destroyed) continue;
                var actor = game.FindCreature(id);
                Assert.IsNotNull(actor);
                Assert.AreEqual(CreatureState.Alive, actor.State);
                names.Add(actor.Entry.Sign);
            }
            return string.Join(", ", names);
        }

        private static void Finish(NWGameSpace game, Start start, int before, int duration, int firstDamage)
        {
            var outcomes = ((TestHost)GlobalVars.nwrHost).RagnarokOutcomes;
            Assert.IsEmpty(outcomes);
            while (outcomes.Count == 0 && game.Player.Turn - before < 120) {
                int turn = game.Player.Turn;
                TestWorld.RunTurns(game, 1);
                Assert.AreEqual(turn + 1, game.Player.Turn);
                Assert.AreEqual(CreatureState.Alive, game.Player.State);
            }
            Assert.AreEqual(1, outcomes.Count);
            string gods = Survivors(game, GlobalVars.cid_Heimdall, GlobalVars.cid_Thor,
                GlobalVars.cid_Tyr, GlobalVars.cid_Freyr, GlobalVars.cid_Odin);
            string foes = Survivors(game, GlobalVars.cid_Jormungand, GlobalVars.cid_Garm,
                GlobalVars.cid_Loki, GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir);
            Assert.AreNotEqual(gods.Length == 0, foes.Length == 0);
            Assert.AreEqual(foes.Length == 0 ? EventID.event_Victory : EventID.event_Defeat, outcomes[0]);
            Console.WriteLine("Gjall {0}, stop {1}, first damage {2}, {3} on battle turn {4}, gods [{5}], foes [{6}]",
                start, duration, firstDamage, outcomes[0], game.Player.Turn - before, gods, foes);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            int last = game.Player.Turn;
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(last + 1, game.Player.Turn);
            Assert.AreEqual(1, outcomes.Count, "repeated outcome");
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
