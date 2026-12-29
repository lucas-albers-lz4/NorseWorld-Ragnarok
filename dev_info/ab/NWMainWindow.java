package nwr.main;

import nwr.core.RS;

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
        }
    }

    public NWMainWindow() {
        Messages.init();
    }

    public void showText(Object sender, String text) { }
}
