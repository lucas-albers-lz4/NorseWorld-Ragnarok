using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;

// Replay the Blacksmith's pre-purchase checkpoint exported by
// WastelandAccessTests with MIDGARD_WASTELAND_START. Only touch actions
// advance this route. The village stock rolls and red exit are seeded.
internal static class WastelandChecks
{
    internal static void BuyKit(Midgard app, TouchRoute touch)
    {
        var hero = GlobalVars.nwrGame.Player;
        const int ne = 2, wait = 4, east = 5, sw = 6, se = 8;

        void Refresh()
        {
            using var refresh = new SeededEngine(1329);
            touch.Move(wait);
        }

        touch.At(GlobalVars.Land_Village, 103, "48, 8");
        if (hero.Money != 2000 || hero.Entry.Sign != "Blacksmith") throw new Exception("Expected a Blacksmith with the full starting purse");
        using (new SeededEngine(1)) {
            touch.Buy("PickAxe", 480);
            touch.Move(ne);
            Refresh();
        }
        using (new SeededEngine(238)) {
            touch.Move(wait); touch.Move(east); touch.Move(se, 4);
            touch.Buy("Scroll_Recall", 600);
            touch.Buy("Scroll_Blessing", 600);
            touch.Move(sw);
            Refresh();
            using (new SeededEngine(35)) {
                touch.Move(wait); touch.Move(ne);
                touch.Buy("Scroll_Traveling", 258);
            }
        }
        touch.At(GlobalVars.Land_Village, 115, "54, 11");
        var travel = hero.FindItem("Scroll_Traveling");
        var targets = app.Open(touch.Option("Scroll_Blessing", Command.AimItemScroll), false);
        touch.Commit(targets.Choices.Single(c => c.Command == Command.ApplyItemScroll && c.Target == travel.UID));
        if (travel.State != ItemState.is_Blessed) throw new Exception("Traveling was not blessed");
    }

    public static void Run(string root, byte[] start)
    {
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var touch = new TouchRoute(app);
        BuyKit(app, touch);
        var hero = GlobalVars.nwrGame.Player;
        const int nw = 0, north = 1, west = 3, east = 5, sw = 6, se = 8;

        using var trip = new SeededEngine(6);
        touch.Commit(touch.Option("Scroll_Traveling", Command.Read));
        touch.At(GlobalVars.Land_Crossroads, 117, "65, 10");
        touch.Move(sw, 4); touch.Move(nw); touch.Move(sw, 2); touch.Move(nw); touch.Move(west); touch.Move(sw); touch.Move(nw); touch.Move(north);
        touch.Move(nw, 2); touch.Move(sw, 2); touch.Move(nw, 3); touch.Move(sw); touch.Move(west); touch.Move(sw); touch.Move(nw, 2);
        touch.Move(sw); touch.Move(nw, 5);
        touch.At(GlobalVars.Land_Crossroads, 147, "36, 6");
        if (hero.CurrentField.GetTile(37, 7).BackBase != PlaceID.pid_cr_r) throw new Exception("Missing red exit");
        touch.Move(se);

        touch.At(GlobalVars.Land_Wasteland, 148, "60, 10");
        touch.Move(west, 7); touch.Move(sw); touch.Move(west, 16); touch.Move(nw, 2); touch.Move(west); touch.Move(nw);
        touch.At(GlobalVars.Land_Wasteland, 176, "32, 8");
        var peak = hero.CurrentField.GetTile(33, 8);
        var treasure = hero.CurrentField.FindItem(33, 8) as NWR.Items.Item;
        if (peak.ForeBase != PlaceID.pid_Vulcan || treasure?.Entry.Sign != "WarVest")
            throw new Exception("Expected the generated War Vest on the volcano");
        var compass = app.Open(touch.Option("PickAxe", Command.AimPick), false);
        touch.Commit(compass.Choices.Single(c => c.Label == "→  East"));
        touch.Move(east);
        touch.Commit(touch.Ground().Choices.Single(c => c.Command == Command.PickUp && c.Id == treasure.UID));
        touch.Commit(touch.Option("Scroll_Recall", Command.Read));
        touch.At(GlobalVars.Land_Village, 180, "28, 14");
        app.Restore(app.Checkpoint());
        touch.At(GlobalVars.Land_Village, 180, "28, 14");
        if (hero.Money != 62 || hero.FindItem("WarVest")?.Owner != hero || hero.FindItem("PickAxe")?.Owner != hero ||
            hero.FindItem("Scroll_Recall") != null || hero.FindItem("Scroll_Blessing") != null ||
            hero.FindItem("Scroll_Traveling") != null)
            throw new Exception("Incorrect cargo or purse after Recall and reload");
        Console.WriteLine("OK  Blacksmith paid 1938 gold and returned with the War Vest on turn 180");
    }
}
