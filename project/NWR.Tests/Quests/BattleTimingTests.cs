using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class BattleTimingTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private enum Start { Village, Vigrid, HandIn }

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
                if (start == Start.Vigrid) {
                    hero.TransferTo(GlobalVars.Layer_Asgard, 1, 0, 12, 10, StaticData.MapArea, true, false);
                    hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 200, "");
                }
                Assert.AreEqual(start == Start.Vigrid ? GlobalVars.Land_Vigrid : GlobalVars.Land_Village,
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

                    // Compare the same fighter at the same elapsed time in all four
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
