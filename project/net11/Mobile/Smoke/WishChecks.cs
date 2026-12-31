using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class WishChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var wand = TestWorld.SpawnItem(game.Player, "Wand_Wishing", 1, false);
        wand.State = ItemState.is_Normal;
        wand.Bonus = 2;
        Choice? Option()
        {
            var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == wand.UID);
            return app.Open(entry, false).Choices.SingleOrDefault(c => c.Command == Command.EnterWish);
        }
        Choice Prompt() => app.Open(Option()!, false).Choices.Single(c => c.Command == Command.Wish);
        if (Option() != null) throw new Exception("Revealed unidentified wand");
        wand.Identified = true;
        if (Environment.GetEnvironmentVariable("MIDGARD_WISH_FIXTURE") is string path)
            File.WriteAllBytes(path, app.Checkpoint());
        var canceled = Prompt();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(canceled, "glass ocarina") || app.Perform(Prompt(), " ") ||
            app.Turn != 0 || wand.Bonus != 2) throw new Exception("Free cancellation spent a charge");
        var stale = Prompt();
        wand.Bonus = 1;
        if (app.Perform(stale, "glass ocarina")) throw new Exception("Changed wand accepted");
        wand.Bonus = 2;
        var wish = Prompt();
        if (!app.Perform(wish, "glass ocarina") || app.Perform(wish, "glass ocarina") ||
            app.Turn != 1 || wand.Bonus != 1 || game.Player.FindItem("GlassOcarina")?.Owner != game.Player)
            throw new Exception("Expected one charged wish");
        // A recognized, non-countable item requested in bulk must not leave
        // the preceding success message on screen when no item was granted.
        var afterSuccess = app.Checkpoint();
        int items = game.Player.Items.Count;
        if (app.Message != BaseLocale.GetStr(RS.rs_WishedItemTaked) ||
            !app.Perform(Prompt(), "2 glass ocarina") || app.Turn != 2 || wand.Bonus != 0 ||
            game.Player.Items.Count != items || game.Player.FindItem("GlassOcarina")?.Count != 1 ||
            app.Message != BaseLocale.GetStr(RS.rs_NoSuchItem))
            throw new Exception("Rejected quantity did not replace the previous wish result");
        app.Restore(afterSuccess);
        wand = game.Player.FindItem("Wand_Wishing");
        var previous = Prompt();
        app.Restore(app.Checkpoint());
        wand = game.Player.FindItem("Wand_Wishing");
        if (app.Perform(previous, "Mjollnir") || game.Player.FindItem("GlassOcarina") == null ||
            !app.Perform(Prompt(), "Mjollnir") || game.Player.FindItem("Mjollnir") != null ||
            game.Player.FindItem("BlackSword") == null || app.Message != BaseLocale.GetStr(RS.rs_WishedItemTaked) ||
            app.Turn != 2 || wand.Bonus != 0 || Option() != null)
            throw new Exception("Reload, substitution or empty wand mismatch");
        Console.WriteLine("OK  Wishing cancellation, charges, rejected quantity, reload and quest item substitution");
    }
}
