using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Ghosts;
using NWR.Game.Types;

namespace NWR.Tests
{
    /// <summary>
    /// Minimal INwrHost for unit tests that need NWGameSpace / DB.
    /// </summary>
    public sealed class TestHost : INwrHost
    {
        private readonly GhostsList fGhosts = new GhostsList();

        public TestHost()
        {
            LangExt = "en";
            GameState = GameState.gsDefault;
            Style = GraphicsStyle.Classic;
        }

        public System.Collections.Generic.List<string> Messages { get; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<EventID> RagnarokOutcomes { get; } = new System.Collections.Generic.List<EventID>();

        // Route tests can opt in to the same NPC reactions as desktop and touch.
        public bool ForwardQueuedEvents { get; set; }

        public Action OnPlayerDeath { get; set; }

        public void DoEvent(EventID eventID, object sender, object receiver, object extData)
        {
            if (ForwardQueuedEvents && eventID >= EventID.event_First && eventID <= EventID.event_Last) {
                var entry = StaticData.dbEvent[(int)eventID];
                if (entry.Flags.Contains(EventFlags.InQueue))
                    GlobalVars.nwrGame.SendEvent(eventID, entry.Priority, sender, receiver);
            }
            if (eventID == EventID.event_Dead) OnPlayerDeath?.Invoke();
            if (eventID == EventID.event_Victory || eventID == EventID.event_Defeat) {
                RagnarokOutcomes.Add(eventID);
            }
        }

        public void ShowText(string text) { Messages.Add(text); }
        public void ShowText(object sender, string text) { Messages.Add(text); }
        public void ShowText(object sender, string text, LogFeatures features) { Messages.Add(text); }
        public void ShowTextAux(string text) { Messages.Add(text); }
        public void ShowMessage(string text) { Messages.Add(text); }

        public void ProgressInit(int stageCount) { }
        public Action OnProgressLabel { get; set; }
        public void ProgressLabel(string stageLabel) { OnProgressLabel?.Invoke(); }
        public Action OnProgressStep { get; set; }
        public void ProgressStep() { OnProgressStep?.Invoke(); }
        public void ProgressDone() { }

        public TargetObj PendingTarget { get; private set; }

        public void InitTarget(EffectID effectID, object source, InvokeMode invokeMode, EffectExt ext)
        {
            CancelTarget();
            PendingTarget = new TargetObj { EffID = effectID, Source = source, InvMode = invokeMode, Ext = ext };
        }

        public void CancelTarget()
        {
            PendingTarget?.Dispose();
            PendingTarget = null;
        }

        public void AnswerItemTarget(NWR.Items.Item item)
        {
            AnswerTarget(EffectParams.ep_Item, item);
        }

        public void AnswerCreatureTarget(NWR.Creatures.NWCreature creature)
        {
            AnswerTarget(EffectParams.ep_Creature, creature);
        }

        public void AnswerLand(int land)
        {
            AnswerTarget(EffectParams.ep_Land, land);
        }

        public void AnswerPlace(BSLib.ExtPoint place)
        {
            AnswerTarget(EffectParams.ep_Place, place);
        }

        public void AnswerDirection(int direction)
        {
            AnswerTarget(EffectParams.ep_Direction, direction);
        }

        private void AnswerTarget(int parameter, object value)
        {
            if (PendingTarget == null || !PendingTarget.Ext.IsRequire(parameter))
                throw new InvalidOperationException("No request for target parameter " + parameter);
            using (var target = PendingTarget) {
                PendingTarget = null;
                target.Ext.SetParam(parameter, value);
                if (target.Source is NWR.Items.Item tool &&
                    (target.EffID == EffectID.eid_Imprisoning ||
                     target.EffID == EffectID.eid_BlackGemUse && tool.Entry.Sign == "BlackGem"))
                    GlobalVars.nwrGame.DoPlayerAction(CreatureAction.caItemUse, tool.UID, target.Ext);
                else
                    GlobalVars.nwrGame.Player.UseEffect(target.EffID, target.Source, target.InvMode, target.Ext);
            }
        }

        public bool ShowNPCDialog(NWR.Creatures.NWCreature collocutor) { return false; }
        public NWCreature InventoryCollocutor { get; private set; }
        public void ShowInventory(NWCreature collocutor) { InventoryCollocutor = collocutor; }
        public void HideInventory() { InventoryCollocutor = null; }
        public IInputAcceptProc PendingInput { get; private set; }

        public void ShowInput(string caption, IInputAcceptProc acceptProc)
        {
            PendingInput = acceptProc;
        }

        public void Answer(string input)
        {
            var accept = PendingInput;
            PendingInput = null;
            if (accept == null) throw new InvalidOperationException("No pending input");
            accept(input);
        }

        public bool AutoPickup { get; set; }
        public bool CircularFOV { get; set; }
        public bool ExtremeMode { get; set; }
        public int Style { get; set; }
        public string LangExt { get; internal set; }
        public GameState GameState { get; set; }

        public GhostsList GhostsList { get { return fGhosts; } }

        public void SetScreen(GameScreen screen) { }
        public Action OnRepaint { get; set; }
        public void Repaint(int delayInterval) { OnRepaint?.Invoke(); }
        public void PlaySound(string fileName, int kind, int sX, int sY) { }
        public Reverb SoundsReverb { set { } }

        public void ShowDivination() { }
        public void ShowTextRes(object sender, int textID, object[] args)
        {
            ShowText(sender, GlobalVars.nwrGame.ParseMessage(ZRLib.Core.BaseLocale.GetStr(textID), args));
        }

        public static NWGameSpace CreateGameSpace(string logPath)
        {
            if (!string.IsNullOrEmpty(logPath)) {
                ZRLib.Core.Logger.LogInit(logPath);
            }
            var locale = new Locale();
            NWResourceManager.Load();
            GlobalVars.nwrHost = new TestHost();
            GlobalVars.DisableGameplayOverrides();
            var game = new NWGameSpace(null);
            // The locale applies translations to the database owned by this game.
            if (!locale.SetLang("English")) {
                // EnsureGame would otherwise reuse this fully built, untranslated world.
                game.Dispose();
                GlobalVars.nwrGame = null;
                GlobalVars.nwrDB = null;
                throw new InvalidOperationException("Failed to initialize the English locale");
            }
            return game;
        }
    }

    public static class TestBootstrap
    {
        public static NWGameSpace EnsureGame(string logPath)
        {
            // Disposal clears the library singleton but leaves nwrGame pointing
            // to a world whose layer list has already been released.
            var game = GlobalVars.nwrGame;
            if (game != null && game == ZRLib.Core.GameSpace.Instance && game.LayersCount > 0) {
                return game;
            }
            return TestHost.CreateGameSpace(logPath);
        }
    }
}
