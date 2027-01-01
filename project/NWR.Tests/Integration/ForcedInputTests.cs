using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BSLib;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.GUI;
using NWR.GUI.Controls;
using NWR.Tests.Quests;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Engine;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class ForcedInputTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        // Route a real pending target through the desktop map handler without
        // opening SDL or loading artwork. Only attach its game and mouse state.
        private static NWMainWindow AimWest(NWGameSpace game, EffectTarget kind)
        {
            var target = ((TestHost)GlobalVars.nwrHost).PendingTarget;
            target.Target = kind;
            var window = (NWMainWindow)RuntimeHelpers.GetUninitializedObject(typeof(NWMainWindow));
            GC.SuppressFinalize(window);
            void Set(string name, object value) => typeof(NWMainWindow).GetField(name, Private).SetValue(window, value);
            Set("fGameSpace", game);
            Set("fTargetData", target);
            Set("fMouseMapX", 19);
            Set("fMouseMapY", 10);
            return window;
        }

        private static void Click(NWMainWindow window)
        {
            typeof(NWMainWindow).GetMethod("ClickTarget", Private).Invoke(window, new object[] { new ShiftStates() });
        }

        private static void Paralyze(Player hero)
        {
            hero.UseEffect(EffectID.eid_Paralysis, null, InvokeMode.im_ItSelf, null);
            hero.Effects.FindEffectByID(EffectID.eid_Paralysis).Duration = 2;
            Assert.IsFalse(hero.HasTurn());
        }

        [Test]
        public void BlackGem_EscapeIsFreeAndMapClickCommitsOneRay()
        {
            using var seed = new SeededEngine(59);
            using var game = DeathRayQuestTests.PrepareLane(3);
            var hero = game.Player;
            var rat = hero.CurrentField.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
            rat.HPCur = rat.HPMax = 100;
            var gem = TestWorld.SpawnItem(hero, "BlackGem", 1, false);
            gem.State = ItemState.is_Normal;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, gem.UID);
            var window = AimWest(game, EffectTarget.et_Direction);
            var type = typeof(NWMainWindow);
            type.GetField("fMainScreen", Private).SetValue(window, GameScreen.gsMain);
            type.GetMethod("DoKeyDownEvent", Private).Invoke(window, new object[] {
                new KeyEventArgs { Key = Keys.GK_ESCAPE }
            });
            Assert.IsNull(window.TargetData);
            game.ProcessGameStep();
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.IsFalse(gem.Identified);
            Assert.AreEqual(100, rat.HPCur);

            game.DoPlayerAction(CreatureAction.caItemUse, gem.UID);
            window = AimWest(game, EffectTarget.et_Direction);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            Assert.IsFalse(gem.Identified);
            Click(window);
            Assert.IsNull(window.TargetData);
            Assert.AreEqual(TurnState.Done, game.TurnState);
            Assert.That(100 - rat.HPCur, Is.InRange(25, 40), "Exactly one hit");
            Assert.IsTrue(gem.Identified);
            Assert.AreSame(gem, hero.FindItem("BlackGem"));
            game.ProcessGameStep();
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn + 1, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void PaidDeathWand_CannotFireUntilParalysisEnds()
        {
            using (new SeededEngine(59))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var player = game.Player;
                var wand = TestWorld.SpawnItem(player, "Wand_Death", 1, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                var window = AimWest(game, EffectTarget.et_Direction);
                var target = window.TargetData;
                Assert.AreSame(wand, target.Source);
                game.ProcessGameStep();
                var rat = player.CurrentField.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                rat.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                Paralyze(player);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                Assert.AreEqual(1, wand.Bonus);
                Click(window);
                Assert.AreEqual(CreatureState.Alive, rat.State);
                Assert.AreEqual(1, player.Turn);
                Assert.AreSame(target, window.TargetData);
                Assert.IsTrue(target.Ext.IsRequire(EffectParams.ep_Direction));
                // A fresh conversation must not replace the outstanding aim.
                window.DoEvent(EventID.event_Dialog, null, null, null);
                Assert.AreSame(target, ((TestHost)GlobalVars.nwrHost).PendingTarget);
                for (int i = 0; i < 3; i++) game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                Click(window);
                Assert.AreEqual(CreatureState.Dead, rat.State);
                Assert.IsNull(window.TargetData);
                Assert.AreEqual(1, wand.Bonus, "No second charge to finish aiming");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void LocusMastery_CanChooseLandingDuringParalysis()
        {
            using (new SeededEngine(59))
            using (var game = DeathRayQuestTests.PrepareLane(3)) {
                var hero = game.Player;
                var ring = TestWorld.SpawnItem(hero, "Ring_LocusMastery", 1, true);
                ring.State = ItemState.is_Normal;
                hero.WearItem(ring);
                Paralyze(hero);
                hero.AddEffect(EffectID.eid_Relocation, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                Assert.AreEqual(20, hero.PosX);
                var window = AimWest(game, EffectTarget.et_PlaceFar);
                Assert.AreEqual(EffectID.eid_Relocation, window.TargetData.EffID);
                // Capture the real desktop prompt without a renderer. A far
                // landing must not tell the player to choose a nearby square.
                var box = (TextBox)RuntimeHelpers.GetUninitializedObject(typeof(TextBox));
                GC.SuppressFinalize(box);
                using var lines = new StringList();
                typeof(TextControl).GetField("fLines", Private).SetValue(box, lines);
                typeof(NWMainWindow).GetField("fTextBox", Private).SetValue(window, box);
                var host = (TestHost)GlobalVars.nwrHost;
                var locale = new Locale();
                try {
                    window.UseTarget();
                    Assert.AreEqual("Define a place.", lines[0].Trim());
                    Assert.IsTrue(locale.SetLang("Русский"));
                    host.LangExt = "ru";
                    window.UseTarget();
                    Assert.AreEqual("Укажите место.", lines[1].Trim());
                } finally {
                    host.LangExt = "en";
                    Assert.IsTrue(locale.SetLang("English"));
                }
                Click(window);
                Assert.IsNull(window.TargetData);
                Assert.AreEqual(19, hero.PosX);
                Assert.AreEqual(10, hero.PosY);
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
