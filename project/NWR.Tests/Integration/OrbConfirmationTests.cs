using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.GUI;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;
using ZRLib.Engine;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class OrbConfirmationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string Orb = "ImprisoningOrb";

        private static Item GiveOrb(Player hero, sbyte morality)
        {
            hero.Morality = morality;
            var orb = TestWorld.SpawnItem(hero, Orb, 1, false);
            orb.State = ItemState.is_Normal;
            return orb;
        }

        // Route a real target through the desktop handler without opening SDL.
        // Capture the same one-shot callback MessageWindow runs on Y.
        private static Action Aim(NWGameSpace game, Item orb, NWCreature target, bool warning)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, orb.UID);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            Assert.AreSame(orb, host.PendingTarget.Source);
            Assert.AreEqual(EffectID.eid_Imprisoning, host.PendingTarget.EffID);
            host.PendingTarget.Target = EffectTarget.et_Creature;
            var type = typeof(NWMainWindow);
            var window = (NWMainWindow)RuntimeHelpers.GetUninitializedObject(type);
            GC.SuppressFinalize(window);
            void Set(string name, object value) => type.GetField(name, Private).SetValue(window, value);
            Set("fGameSpace", game);
            Set("fTargetData", host.PendingTarget);
            Action accept = null;
            if (warning) {
                host.PendingTarget.Ext.SetParam(EffectParams.ep_Creature, target);
                Action<string, Action> confirm = (question, yes) => {
                    Assert.IsNull(accept);
                    Assert.AreEqual(BaseLocale.GetStr(RS.rs_OrbBackfireWarning) + " [Y/N]", question);
                    accept = yes;
                };
                type.GetMethod("RequestOrbUse", Private).Invoke(window, new object[] { orb, confirm });
                Assert.IsNotNull(accept);
            } else {
                Set("fMouseMapX", target.PosX);
                Set("fMouseMapY", target.PosY);
                type.GetMethod("ClickTarget", Private).Invoke(window, new object[] { new ShiftStates() });
                Assert.AreEqual(TurnState.Done, game.TurnState);
            }
            Assert.IsNull(window.TargetData);
            host.CancelTarget();
            return accept;
        }

        [Test]
        public void ActiveVampire_ClickBanishesAndUndeadCasterCanConfirmBackfire()
        {
            foreach (bool backfire in new[] { false, true })
            using (new SeededEngine(75))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var hero = game.Player;
                var origin = hero.CurrentField;
                if (backfire) hero.InitEx(game.FindDataEntry("Shade").GUID, true, false);
                var casterState = backfire ? CreatureState.Undead : CreatureState.Alive;
                Assert.AreEqual(casterState, hero.State);
                var vampire = origin.AddCreature(19, 10, game.FindDataEntry("Vampire").GUID);
                Assert.AreEqual(CreatureState.Undead, vampire.State);
                var orb = GiveOrb(hero, (sbyte)(backfire ? -10 : -9));

                var confirm = Aim(game, orb, vampire, backfire);
                if (backfire) {
                    Assert.AreEqual(TurnState.Wait, game.TurnState);
                    Assert.AreSame(origin, vampire.CurrentField);
                    Assert.AreSame(origin, hero.CurrentField);
                    Assert.AreSame(orb, hero.FindItem(Orb));
                    confirm();
                }
                var prison = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
                Assert.AreEqual(TurnState.Done, game.TurnState);
                Assert.AreSame(prison, vampire.CurrentField);
                Assert.AreSame(vampire, prison.FindCreature(vampire.PosX, vampire.PosY));
                Assert.AreEqual(CreatureState.Undead, vampire.State);
                Assert.AreSame(backfire ? prison : origin, hero.CurrentField);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                Assert.AreEqual(casterState, hero.State);
                Assert.AreSame(backfire ? null : orb, hero.FindItem(Orb));
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void DeadTarget_StaleConfirmationAndEngineSelectionAreFree()
        {
            foreach (bool desktop in new[] { true, false })
            using (new SeededEngine(75))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var hero = game.Player;
                var origin = hero.CurrentField;
                var vampire = origin.AddCreature(19, 10, game.FindDataEntry("Vampire").GUID);
                var orb = GiveOrb(hero, -10);
                bool identified = orb.Identified;
                Action commit;
                if (desktop) commit = Aim(game, orb, vampire, true);
                else {
                    game.DoPlayerAction(CreatureAction.caItemUse, orb.UID);
                    var host = (TestHost)GlobalVars.nwrHost;
                    Assert.AreSame(orb, host.PendingTarget.Source);
                    commit = () => host.AnswerCreatureTarget(vampire);
                }

                vampire.Death("Died while targeting", null);
                Assert.AreEqual(CreatureState.Dead, vampire.State);
                commit();
                Assert.AreEqual(TurnState.Wait, game.TurnState);
                game.ProcessGameStep();
                Assert.AreEqual(0, hero.Turn);
                Assert.AreSame(origin, hero.CurrentField);
                Assert.AreSame(origin, vampire.CurrentField);
                Assert.AreEqual(CreatureState.Dead, vampire.State);
                Assert.AreSame(orb, hero.FindItem(Orb));
                Assert.AreEqual(identified, orb.Identified);
                Assert.IsNull(hero.Memory.Find("OrbDeparture"));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Backfire_DeclineIsFreeAndAcceptanceCommitsOnce()
        {
            using (new SeededEngine(75))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var hero = game.Player;
                var origin = hero.CurrentField;
                var rat = origin.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                var orb = GiveOrb(hero, -10);
                bool identified = orb.Identified;
                Aim(game, orb, rat, true); // Dismissing the modal discards the callback.
                game.ProcessGameStep();
                Assert.AreEqual(0, hero.Turn);
                Assert.AreEqual(identified, orb.Identified);
                Assert.AreSame(orb, hero.FindItem(Orb));
                Assert.AreSame(origin, hero.CurrentField);
                Assert.AreSame(origin, rat.CurrentField);

                var accept = Aim(game, orb, rat, true);
                Assert.AreEqual(TurnState.Wait, game.TurnState);
                accept();
                Assert.AreEqual(TurnState.Done, game.TurnState);
                Assert.AreEqual(GlobalVars.Layer_Vanaheim, hero.LayerID);
                Assert.AreSame(hero.CurrentField, rat.CurrentField);
                Assert.IsNull(hero.FindItem(Orb));
                game.ProcessGameStep();
                accept();
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Backfire_RejectsChangedTargetAndUnreachableOrb()
        {
            using (new SeededEngine(75))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var rat = field.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                var orb = GiveOrb(hero, -11);
                var accept = Aim(game, orb, rat, true);
                rat.SetPos(18, 10);
                var other = field.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                accept();
                Assert.AreEqual(TurnState.Wait, game.TurnState);
                Assert.AreSame(field, rat.CurrentField);
                Assert.AreSame(field, other.CurrentField);
                accept = Aim(game, orb, other, true);
                hero.DropItem(orb);
                orb.SetPos(17, 10);
                accept();
                Assert.AreEqual(TurnState.Wait, game.TurnState);
                Assert.AreSame(field, hero.CurrentField);
                Assert.AreSame(field, other.CurrentField);
                Assert.AreEqual(0, hero.Turn);
            }
        }

        [Test]
        public void SafeTargetSelfAndResistantTarget_CommitWithoutBackfirePrompt()
        {
            foreach (string kind in new[] { "safe", "self", "resist" })
            using (new SeededEngine(75))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var hero = game.Player;
                var origin = hero.CurrentField;
                var orb = GiveOrb(hero, (sbyte)(kind == "safe" ? -9 : -10));
                NWCreature target = kind == "self" ? hero : kind == "resist"
                    ? DeathRayQuestTests.Place(game, GlobalVars.cid_Thokk, 1)
                    : origin.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                Aim(game, orb, target, false);
                Assert.AreEqual(kind == "self", hero.LayerID == GlobalVars.Layer_Vanaheim);
                Assert.AreEqual(kind != "resist", target.LayerID == GlobalVars.Layer_Vanaheim);
                Assert.AreSame(orb, hero.FindItem(Orb));
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
