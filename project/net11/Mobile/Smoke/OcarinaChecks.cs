using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class OcarinaChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(58);
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        const string sign = "GlassOcarina";
        TestWorld.SpawnItem(hero, sign, 1, true).State = ItemState.is_Normal;
        // Keep the generated landing safe without clearing Muspelheim.
        var stop = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
        stop.State = ItemState.is_Blessed;
        Choice Action(Item item, Command command)
        {
            var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == item.UID);
            return app.Open(entry, false).Choices.Single(c => c.Command == command);
        }
        Choice[] Play()
        {
            var play = Action(hero.FindItem(sign), Command.AimOcarina);
            if (!play.OpensPanel) throw new Exception("Missing Ocarina confirmation");
            return app.Open(play, false).Choices;
        }
        if (!app.Perform(Action(stop, Command.Read)) || !game.TimeStop || app.Turn != 1 ||
            hero.GetAbility(AbilityID.Ab_MusicalAcuity) != 0) throw new Exception("Ocarina setup");
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_OCARINA_FIXTURE") is string path)
            File.WriteAllBytes(path, start);

        var first = Play().Single();
        app.Open(new("", Command.Inventory), false);
        if (first.Target != -1 || app.Perform(first) || app.Turn != 1 ||
            hero.CurrentField.LandID != GlobalVars.Land_Village || hero.GetAbility(AbilityID.Ab_MusicalAcuity) != 0)
            throw new Exception("Cancelled Ocarina trip");
        first = Play().Single();
        hero.SetAbility(AbilityID.Ab_MusicalAcuity, 1);
        if (app.Perform(first) || app.Turn != 1) throw new Exception("Untrained Ocarina choice after learning music");
        hero.SetAbility(AbilityID.Ab_MusicalAcuity, 0);
        first = Play().Single();
        app.Act(4);
        if (app.Perform(first) || app.Turn != 2) throw new Exception("Ocarina choice from previous turn");
        app.Restore(start);
        first = Play().Single();
        hero.DropItem(hero.FindItem(sign));
        if (app.Perform(first) || app.Turn != 1) throw new Exception("Played a dropped Ocarina");
        app.Restore(start);
        first = Play().Single();
        if (app.Perform(first with { Target = GlobalVars.Land_Village }) || !app.Perform(first) || app.Perform(first) ||
            app.Turn != 2 || hero.CurrentField.LandID != GlobalVars.Land_Muspelheim ||
            hero.GetAbility(AbilityID.Ab_MusicalAcuity) != 1 || hero.FindItem(sign)?.Count != 1)
            throw new Exception("Untrained Ocarina trip");

        var away = app.Checkpoint();
        var duration = hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration;
        Choice Home()
        {
            var options = Play();
            var known = game.VisitedLands;
            if (options.Length != known.Count || options.Where((c, i) =>
                c.Target != (int)known.GetObject(i) || c.Label != known[i] || c.OpensPanel).Any())
                throw new Exception("Ocarina menu differs from visited lands");
            return options.Single(c => c.Target == GlobalVars.Land_Village);
        }
        var stale = Home();
        app.Restore(away);
        if (app.Perform(stale) || hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration != duration)
            throw new Exception("Old Ocarina choice survived reload");
        stale = Home();
        var home = Home();
        if (app.Perform(stale) || app.Perform(home with { Target = GlobalVars.Land_Valhalla }) ||
            app.Perform(home with { Id = 0 })) throw new Exception("Stale or forged Ocarina destination");
        var village = game.GetField(GlobalVars.Layer_Midgard, 2, 2);
        village.Visited = false;
        if (app.Perform(home) || app.Turn != 2) throw new Exception("Ocarina accepted an unknown land");
        app.Restore(away);
        using var back = new SeededEngine(4);
        if (!app.Perform(Home()) || app.Turn != 3 || hero.CurrentField.LandID != GlobalVars.Land_Village ||
            hero.CurrentField.FindCreature(hero.PosX, hero.PosY) != hero || hero.FindItem(sign)?.Count != 1 ||
            hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration != duration - 1)
            throw new Exception("Trained Ocarina return");
        Console.WriteLine("OK  Glass Ocarina confirmation, Muspelheim, reload and visited-land return");
    }
}
