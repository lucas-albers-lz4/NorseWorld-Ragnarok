using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class RestorationChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        // Isolate the restricted form by excluding both random giant outcomes.
        var giants = new[] { "FireGiant", "HillGiant" }.Select(sign => game.FindDataEntry(sign).GUID)
            .ToDictionary(id => id, game.GetVolatileState);
        foreach (var id in giants.Keys) game.SetVolatileState(id, VolatileState.Extincted);
        var wand = TestWorld.SpawnItem(hero, "Wand_Restoration", 1, true);
        var other = TestWorld.SpawnItem(hero, "Wand_Sleep", 1, true);
        var potion = TestWorld.SpawnItem(hero, "Potion_Transformation", 1, true);
        // Leave a second dose on the floor for the optional platform fixture.
        var spare = TestWorld.SpawnItem(hero, "Potion_Transformation", 1, true);
        spare.State = ItemState.is_Normal;
        wand.Bonus = other.Bonus = 2;
        wand.State = other.State = potion.State = ItemState.is_Normal;

        Choice[] Options(int id)
        {
            var inventory = app.Open(new("", Command.Inventory), false);
            var item = inventory.Choices.Single(c => c.Command == Command.Item && c.Id == id);
            return app.Open(item, false).Choices;
        }

        if (app.Perform(new("", Command.Use, wand.UID)) || app.Perform(new("", Command.Use, other.UID)) || other.Bonus != 2 || app.Turn != 0)
            throw new Exception("Use accepted an unwielded wand");
        if (!app.Perform(Options(wand.UID).Single(c => c.Command == Command.Equip)) ||
            !app.Perform(Options(potion.UID).Single(c => c.Command == Command.Use)) ||
            hero.Entry.Sign != "IceDragon" || app.Turn != 2 || hero.Items.Count != 1)
            throw new Exception("Transformation failed to retain the held wand alone");
        foreach (var (id, state) in giants) game.SetVolatileState(id, state);
        var checkpoint = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_RESTORATION_FIXTURE") is string path)
            File.WriteAllBytes(path, checkpoint);
        app.Restore(checkpoint);
        var floor = app.Open(new("", Command.Ground), false);
        var drink = floor.Choices.Single(c => c.Command == Command.DrinkGround);
        if (floor.Choices.Length != 1 || app.Perform(drink with { Command = Command.PickUp }) ||
            app.Perform(drink with { Id = -1 }) || app.Turn != 2)
            throw new Exception("Restricted form accepted an invalid floor action");
        if (!app.Perform(drink) || game.Player.Entry.Sign is not ("FireGiant" or "HillGiant") ||
            app.Turn != 3 || app.Perform(drink) || app.Turn != 3)
            throw new Exception("Ground potion failed to transform the Ice Dragon exactly once");
        app.Restore(app.Checkpoint());
        if (game.Player.Entry.Sign is not ("FireGiant" or "HillGiant") || app.Turn != 3)
            throw new Exception("Ground transformation did not persist");
        app.Restore(checkpoint);
        wand = game.Player.FindItem("Wand_Restoration");
        var choices = Options(wand.UID);
        if (choices.Length != 1 || choices[0].Command != Command.Use ||
            app.Perform(new("", Command.Remove, wand.UID)) || app.Perform(new("", Command.Drop, wand.UID)) ||
            app.Turn != 2 || !wand.InUse || wand.Bonus != 2)
            throw new Exception("Dragon must be able to use the protected wand without losing it");
        if (!app.Perform(choices[0]) || app.Turn != 3 || game.Player.Entry.Sign != "Viking" ||
            wand.Bonus != 1 || !app.Ready || !Options(wand.UID).Any(c => c.Command == Command.Remove))
            throw new Exception("Restoration failed to return control with one charge spent");
        app.Restore(app.Checkpoint());
        if (game.Player.Entry.Sign != "Viking" || game.Player.FindItem("Wand_Restoration").Bonus != 1 || app.Turn != 3)
            throw new Exception("Restoration did not persist");
        Console.WriteLine("OK  Ice Dragon can restore the Viking through touch inventory after reload");
    }
}
