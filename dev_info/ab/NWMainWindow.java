package nwr.main;

import nwr.core.RS;
import nwr.core.types.EventID;
import nwr.core.types.GameState;
import nwr.core.types.LogFeatures;
import nwr.effects.EffectExt;
import nwr.effects.EffectID;
import nwr.effects.InvokeMode;
import nwr.engine.SoundEngine;
import nwr.gui.IInputAcceptProc;

/**
 * Message sink for the headless v0.11 effect probes. Compiled only into the
 * private helper classpath. The real window constructor starts native SDL.
 */
public final class NWMainWindow {
    private TargetObj pendingTarget;
    private IInputAcceptProc pendingInput;
    private int messageCount;

    private static final class Messages extends jzrlib.core.BaseLocale {
        static void init() {
            initList(RS.rs_Last + 1);
            loadStr(RS.rs_WandsDrained, "");
            loadStr(RS.rs_WandPulsates, "");
            loadStr(RS.rs_Unknown, "");
            loadStr(RS.rs_YouRead, "");
            loadStr(RS.rs_ScrollDisappears, "");
            loadStr(RS.rs_GarbleWords, "");
            loadStr(RS.rs_Blessed, "Blessed");
            loadStr(RS.rs_Cursed, "Cursed");
            loadStr(RS.rs_YouveBlessed, "");
            loadStr(RS.rs_ItemGlows, "");
            loadStr(RS.rs_NewfoundBeauty, "");
            loadStr(RS.rs_YouveGetASecondLife, "");
            loadStr(RS.rs_SecondLife, "");
            loadStr(RS.rs_YouEat, "");
            loadStr(RS.rs_MeatWasOld, "");
            loadStr(RS.rs_Unsavoury, "{0}");
            loadStr(RS.rs_YouAreInvulnerable, "");
            loadStr(RS.rs_YouAreBeingCrushed, "");
            loadStr(RS.rs_YouTriggerPhaseTrap, "");
            loadStr(RS.rs_YouInVeryConfinedSpace, "");
            loadStr(RS.rs_YouFeelLessSubstantial, "");
            loadStr(RS.rs_YouSolidAgain, "");
            loadStr(RS.rs_FazingActionFinishes, "");
            loadStr(RS.rs_Vidur_IsAngered, "");
            loadStr(RS.rs_VictimKill, "");
            loadStr(RS.rs_ItemTaked, "");
        }
    }

    public NWMainWindow() {
        Messages.init();
    }

    public void showText(String text) { showText(null, text); }

    public void showText(Object sender, String text) { messageCount++; }

    public void showText(Object sender, String text, LogFeatures features) { showText(sender, text); }

    public int getMessageCount() { return messageCount; }

    public void initTarget(EffectID id, Object source, InvokeMode mode, EffectExt ext) {
        if (pendingTarget != null) throw new IllegalStateException("Unanswered target request");
        pendingTarget = new TargetObj();
        pendingTarget.EffID = id;
        pendingTarget.Source = source;
        pendingTarget.InvMode = mode;
        pendingTarget.Ext = ext;
    }

    public TargetObj takeTarget() {
        TargetObj result = pendingTarget;
        pendingTarget = null;
        return result;
    }

    public void hideInventory() { }

    public void showInput(String caption, IInputAcceptProc accept) {
        if (pendingInput != null) throw new IllegalStateException("Unanswered text input");
        pendingInput = accept;
    }

    public boolean hasInput() { return pendingInput != null; }

    public void answer(String input) {
        if (pendingInput == null) throw new IllegalStateException("No pending text input");
        IInputAcceptProc accept = pendingInput;
        pendingInput = null;
        accept.invoke(input);
    }

    public void doEvent(EventID event, Object sender, Object receiver, Object data) { }

    public GameState getGameState() { return GameState.gsDefault; }

    public int getStyle() { return 0; }

    public void repaint(int delayInterval) { }

    public String getLangExt() { return "en"; }

    public boolean getExtremeMode() { return false; }

    public void setSoundsReverb(SoundEngine.Reverb reverb) { }

    public boolean getCircularFOV() { return false; }
}
