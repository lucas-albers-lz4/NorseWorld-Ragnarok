using NWR.Game;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;

internal static class EnchantmentChecks
{
    public static void Run(string root, byte[] start)
    {
        using var seed = new SeededEngine(91);
        using var app = new Midgard(root, start);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        if (!app.Ready || hero.Entry.Sign != "Blacksmith" || hero.CurrentField.LandID != GlobalVars.Land_DeepCaves ||
            hero.Money != 255 || hero.FindItem("Potion_Phasing") == null)
            throw new Exception("Expected the Blacksmith after collecting Enchantment in the Deep Caves");
        Upgrade(app);
        hero = game.Player;
        if (hero.Money != 255 || hero.CurrentField.LandID != GlobalVars.Land_DeepCaves ||
            !hero.FindItem("Ring_Invisibility").InUse || hero.FindItem("Potion_Phasing") == null)
            throw new Exception("Lost the cave kit upgrading the anvil");
        Console.WriteLine($"OK  Enchanted the purchased anvil in the Deep Caves on turn {app.Turn}");
    }

    public static void Upgrade(Midgard app)
    {
        var game = GlobalVars.nwrGame;
        var touch = new TouchRoute(app);
        int turn = app.Turn;
        Choice Aim()
        {
            var prompt = touch.Option("Scroll_Enchantment", Command.AimItemScroll);
            var options = app.Open(prompt, false).Choices;
            if (options.Any(c => c.Target == prompt.Id)) throw new Exception("Scroll targeted itself");
            return options.Single(c => c.Target == game.Player.FindItem("Anvil").UID);
        }
        var canceled = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(canceled) || app.Turn != turn || game.Player.FindItem("Scroll_Enchantment") == null)
            throw new Exception("Canceling Enchantment spent a scroll or turn");
        var stale = Aim();
        app.Restore(app.Checkpoint());
        if (app.Perform(stale)) throw new Exception("Used a pre-reload target");
        var anvil = game.Player.FindItem("Anvil");
        var use = Aim();
        touch.Commit(use);
        if (app.Perform(use) || game.Player.FindItem("PlatinumAnvil") != anvil)
            throw new Exception("Expected one upgrade of the original anvil");
        app.Restore(app.Checkpoint());
        var hero = game.Player;
        var platinum = hero.FindItem("PlatinumAnvil");
        if (app.Turn != turn + 1 || hero.FindItem("Scroll_Enchantment") != null ||
            hero.FindItem("Anvil") != null || platinum?.Owner != hero || platinum.Count != 1)
            throw new Exception("Enchanted anvil lost after reload");
    }
}
