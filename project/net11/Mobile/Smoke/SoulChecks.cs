using NWR.Game;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class SoulChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        const string sign = "Ring_SoulTrapping";

        void Choose(Command action)
        {
            var ring = hero.FindItem(sign);
            var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Command == Command.Item && c.Id == ring.UID);
            var option = app.Open(entry, false).Choices.Single(c => c.Command == action);
            if (!app.Perform(option)) throw new Exception("Soul ring " + action);
        }

        if (!hero.FindItem(sign).InUse) Choose(Command.Equip);
        TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk).Death("", null);
        var saved = app.Checkpoint();
        string prompt = BaseLocale.GetStr(RS.rs_ThokkCaptured);
        app.Restore(saved);
        int turn = app.Turn;
        if (!game.ThokkRemovalPending || app.Message != prompt)
            throw new Exception("Missing Thokk removal prompt after reload");
        Choose(Command.Remove);
        if (app.Turn != turn + 1 || game.ThokkRemovalPending || hero.FindItem(sign).InUse)
            throw new Exception("Removing the ring must use one action");
        app.Restore(app.Checkpoint());
        if (app.Message == prompt || hero.FindItem(sign).Bonus != GlobalVars.cid_Thokk)
            throw new Exception("Thokk must stay in the packed ring without another prompt");
        Console.WriteLine("OK  Thokk prompt and inventory removal across reloads");
    }
}
