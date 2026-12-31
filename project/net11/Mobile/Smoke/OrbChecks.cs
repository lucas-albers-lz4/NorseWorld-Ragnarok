using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class OrbChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var hero = GlobalVars.nwrGame.Player;
        var orb = TestWorld.SpawnItem(hero, "ImprisoningOrb", 1, true);
        orb.State = ItemState.is_Normal;
        var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_ORB_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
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

        app.Restore(start);
        hero.Morality = -10;
        var risky = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_BACKFIRE_FIXTURE") is string riskPath)
            File.WriteAllBytes(riskPath, risky);

        Panel Aim(int? id = null)
        {
            var entry = app.Open(new("", Command.Item, id ?? hero.FindItem("ImprisoningOrb").UID), false);
            return app.Open(entry.Choices.Single(c => c.Command == Command.AimOrb), false);
        }

        // Voluntary entry still gets its own prompt and never sacrifices the orb.
        var voluntary = Aim().Choices.Single(c => c.Command == Command.ConfirmOrb);
        var enter = app.Open(voluntary, false).Choices.Single();
        if (enter.Target != hero.UID || !app.Perform(enter) || hero.LayerID != GlobalVars.Layer_Vanaheim ||
            hero.FindItem("ImprisoningOrb") == null || app.Turn != 1)
            throw new Exception("Self-target incorrectly treated as backfire");

        // Eitri is immune. The ordinary attempt costs a turn and no orb.
        app.Restore(risky);
        app.Act(4);
        var smith = TestWorld.PlaceCreatureNearPlayer(GlobalVars.nwrGame, GlobalVars.cid_Eitri);
        var resisted = Aim().Choices.Single(c => c.Target == smith.UID);
        if (resisted.OpensPanel || !app.Perform(resisted) || app.Turn != 2 ||
            hero.LayerID != GlobalVars.Layer_Midgard || smith.CurrentField != hero.CurrentField ||
            hero.FindItem("ImprisoningOrb") == null)
            throw new Exception("Resisted orb warned or caused a backfire");

        app.Restore(risky);
        guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
        // Trigger the second orb so a search by sign would consume the wrong one.
        var spare = hero.FindItem("ImprisoningOrb");
        spare.State = ItemState.is_Blessed;
        orb = TestWorld.SpawnItem(hero, "ImprisoningOrb", 1, true);
        orb.State = ItemState.is_Normal;
        hero.Morality = -9;
        var safe = Aim(orb.UID).Choices.Single(c => c.Target == guard.UID);
        hero.Morality = -10;
        if (safe.OpensPanel || app.Perform(safe)) throw new Exception("Stale target skipped the backfire warning");
        var risk = Aim(orb.UID).Choices.Single(c => c.Target == guard.UID);
        var prompt = app.Open(risk, false);
        if (!risk.OpensPanel || prompt.Text != BaseLocale.GetStr(RS.rs_OrbBackfireWarning))
            throw new Exception("Missing backfire warning");
        var canceled = prompt.Choices.Single();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(canceled) || app.Turn != 0 || hero.Morality != -10 || guard.CurrentField != hero.CurrentField ||
            hero.Items.IndexOf(orb) < 0 || hero.Items.IndexOf(spare) < 0)
            throw new Exception("Canceled backfire changed the game");
        var accept = app.Open(risk, false).Choices.Single();
        if (app.Perform(accept with { Id = spare.UID }) || app.Perform(accept with { Target = hero.UID }) || app.Turn != 0)
            throw new Exception("Backfire confirmation accepted a different orb or target");
        if (!app.Perform(accept) || app.Turn != 1 || hero.LayerID != GlobalVars.Layer_Vanaheim ||
            guard.CurrentField != hero.CurrentField)
            throw new Exception("Confirmed backfire did not imprison both characters");
        if (hero.Items.IndexOf(orb) >= 0 || hero.FindItem("ImprisoningOrb") != spare || app.Perform(accept))
            throw new Exception("Backfire did not consume exactly the selected orb");
        app.Restore(app.Checkpoint());
        if (hero.LayerID != GlobalVars.Layer_Vanaheim || hero.FindItem("ImprisoningOrb")?.State != ItemState.is_Blessed ||
            app.Turn != 1) throw new Exception("Backfire lost on reload");
        Console.WriteLine("OK  Orb resistance, cancellation and confirmed backfire across reload");
    }
}
