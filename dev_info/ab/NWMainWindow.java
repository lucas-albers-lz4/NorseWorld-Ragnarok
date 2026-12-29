package nwr.main;

import nwr.core.RS;
import nwr.core.types.EventID;

/**
 * Message sink for the headless v0.11 effect probes. Compiled only into the
 * private helper classpath. The real window constructor starts native SDL.
 */
public final class NWMainWindow {
    private static final class Messages extends jzrlib.core.BaseLocale {
        static void init() {
            initList(RS.rs_Last + 1);
            loadStr(RS.rs_WandsDrained, "");
            loadStr(RS.rs_WandPulsates, "");
            loadStr(RS.rs_YouveBlessed, "");
            loadStr(RS.rs_ItemGlows, "");
            loadStr(RS.rs_NewfoundBeauty, "");
            loadStr(RS.rs_YouveGetASecondLife, "");
            loadStr(RS.rs_SecondLife, "");
        }
    }

    public NWMainWindow() {
        Messages.init();
    }

    public void showText(Object sender, String text) { }

    public void doEvent(EventID event, Object sender, Object receiver, Object data) { }

    public boolean getExtremeMode() { return false; }
}
