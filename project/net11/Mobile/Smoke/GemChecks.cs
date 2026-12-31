using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class GemChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var gem = TestWorld.SpawnItem(hero, "BlackGem", 1, true);
        gem.State = ItemState.is_Normal;
        hero.HPCur = 10;
        // The ray starts one tile west and can roll just one more tile of range.
        var rat = hero.CurrentField.AddCreature(31, 11, game.FindDataEntry("Rat").GUID);
        rat.HPCur = rat.HPMax = 100;
        Choice Aim()
        {
            var list = app.Open(new("", Command.Inventory), false);
            var details = app.Open(list.Choices.Single(c => c.Command == Command.Item && c.Id == gem.UID), false);
            var aim = details.Choices.Single(c => c.Command == Command.AimGem);
            var panel = app.Open(aim, false);
            if (!aim.OpensPanel || !panel.Choices.Select(c => c.Target).SequenceEqual(new[] { 0, 1, 2, 3, 5, 6, 7, 8 }))
                throw new Exception("Gem compass");
            return panel.Choices.Single(c => c.Target == 3);
        }
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_GEM_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var west = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Turn != 0 || rat.HPCur != 100 || app.Perform(west with { Target = 4 }))
            throw new Exception("Gem cancellation or invalid target");
        app.Restore(start);
        if (app.Perform(west)) throw new Exception("Stale gem choice after reload");
        gem = game.Player.FindItem("BlackGem");
        rat = (NWR.Creatures.NWCreature)game.Player.CurrentField.FindCreature(31, 11);
        west = Aim();
        if (!app.Perform(west) || app.Perform(west) || app.Turn != 1 || rat.HPCur is < 60 or > 75 ||
            game.Player.HPCur != 30 || game.Player.FindItem("BlackGem") != gem)
            throw new Exception($"Gem impact on turn {app.Turn}, target {rat.HPCur}, {app.Health}");
        app.Restore(start);
        hero = game.Player;
        gem = hero.FindItem("BlackGem");
        if (!app.Perform(new("", Command.Remove, hero.PrimaryWeapon.UID)) ||
            !app.Perform(new("", Command.Equip, gem.UID)) || hero.PrimaryWeapon != gem)
            throw new Exception("Equipping the black gem");
        west = Aim();
        int turn = app.Turn;
        if (!app.Perform(west) || app.Turn != turn + 1 || hero.PrimaryWeapon != gem)
            throw new Exception("Equipped gem was thrown or failed to fire");
        Console.WriteLine("OK  Directed black gem aim, cancel, stale choices and healing cap");
    }
}
