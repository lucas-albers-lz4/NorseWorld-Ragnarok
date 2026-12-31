using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class UndeadHeroChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(58);
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        // Isolate the scroll's strongest candidate as in SwitchBodiesTests.
        var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
        field.FillBackground(PlaceID.pid_Floor);
        field.FillForeground(PlaceID.pid_Undefined);
        field.Creatures.Clear();
        field.Items.Clear();
        hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 10, StaticData.MapArea, true, false);
        field.AddCreature(12, 10, game.FindDataEntry("Shade").GUID);
        var scroll = TestWorld.SpawnItem(hero, "Scroll_BodiesSwitch", 1, true);
        scroll.State = ItemState.is_Normal;
        // Switch Bodies has no touch prompt yet. Read via the engine, then use touch only.
        game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
        game.ProcessGameStep(delayForcedTurn: false);
        void Check(int turn, string position)
        {
            if (hero.Entry.Sign != "Shade" || hero.State != CreatureState.Undead || hero.HPCur <= 0 ||
                app.Dead || app.ForcedTurnPending || !app.Ready || app.Turn != turn || app.Position != position)
                throw new Exception($"Lost control of {hero.Entry.Sign} on turn {app.Turn} at {app.Position}");
        }
        var touch = new TouchRoute(app);
        Check(1, "12, 10");
        touch.Move(4);
        app.Restore(app.Checkpoint());
        Check(2, "12, 10");
        touch.Move(3);
        Check(3, "11, 10");

        TestWorld.SpawnItem(hero, "Potion_Paralysis", 1, true).State = ItemState.is_Normal;
        if (!app.Perform(touch.Option("Potion_Paralysis", Command.Use)))
            throw new Exception("Undead hero could not drink the potion");
        int ticks = hero.Effects.FindEffectByID(EffectID.eid_Paralysis)?.Duration ?? 0;
        app.Restore(app.Checkpoint());
        if (ticks is < 2 or > 8 || app.Ready || !app.ForcedTurnPending)
            throw new Exception("Expected paralysis to block input after reload");
        app.Act(3);
        if (app.Turn != 4) throw new Exception("Moved while paralyzed");
        for (int i = 0; i <= ticks; i++) app.AdvanceForcedTurn();
        Check(5 + ticks, "11, 10");
        Console.WriteLine("OK  Undead hero can wait, reload, move and recover from paralysis after Switch Bodies");
    }
}
