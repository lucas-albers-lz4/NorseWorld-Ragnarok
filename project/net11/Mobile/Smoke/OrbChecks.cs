using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class OrbChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var hero = GlobalVars.nwrGame.Player;
        var orb = TestWorld.SpawnItem(hero, "ImprisoningOrb", 1, true);
        orb.State = ItemState.is_Normal;
        var guard = (NWR.Creatures.NWCreature)hero.CurrentField.FindCreature(34, 11);
        if (Environment.GetEnvironmentVariable("MIDGARD_ORB_FIXTURE") is string path)
            File.WriteAllBytes(path, app.Checkpoint());
        var inventory = app.Open(new("", Command.Inventory), false);
        var item = app.Open(inventory.Choices.Single(c => c.Id == orb.UID), false);
        var aim = item.Choices.Single(c => c.Command == Command.AimOrb);
        var targets = app.Open(aim, false);
        var other = targets.Choices.Single(c => c.Target == guard.UID);
        var confirm = targets.Choices.Single(c => c.Command == Command.ConfirmOrb);
        var self = app.Open(confirm, false).Choices.Single(c => c.Target == hero.UID);
        if (!aim.OpensPanel || app.Perform(other with { Target = -123 }) ||
            app.Perform(self with { Id = hero.FindItem("Ring_SoulTrapping").UID }) || app.Turn != 0)
            throw new Exception("Orb preview or invalid target spent a turn");
        if (!app.Perform(other) || app.Turn != 1 || guard.LayerID != GlobalVars.Layer_Vanaheim ||
            hero.LayerID != GlobalVars.Layer_Midgard || app.Perform(other) || app.Turn != 1)
            throw new Exception("Orb banishment or stale target");
        if (!app.Perform(self) || app.Turn != 2 || hero.LayerID != GlobalVars.Layer_Vanaheim)
            throw new Exception("Orb self-target");
        app.Restore(app.Checkpoint());
        if (GlobalVars.nwrGame.Player.LayerID != GlobalVars.Layer_Vanaheim || app.Turn != 2)
            throw new Exception("Orb destination after restore");
        Console.WriteLine("OK  Orb preview, stale target, banishment and self-target across restore");
    }
}
