using NWR.Game;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class TradeChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        app.Act(4);
        var smith = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Eitri);
        var payment = TestWorld.SpawnItem(hero, "PlatinumAnvil", 1, true);
        var arm = smith.FindItem("DwarvenArm");
        if (payment == null || arm == null) throw new Exception("Missing Eitri trade goods");
        int turn = app.Turn;
        Panel Open(Choice choice) => app.Open(choice, false);
        Choice Start() => Open(Open(new("", Command.Talk)).Choices.Single(c => c.Id == smith.UID)).Choices.Single();
        var topic = Start();
        var offer = Open(topic);
        if (!offer.Choices.Any(c => c.Command == Command.Topic))
            throw new Exception("Missing Eitri offer");
        // Retrying the opening topic must never select its first child.
        Open(topic);
        if (payment.Owner != hero || arm.Owner != smith || app.Turn != turn)
            throw new Exception("Replayed opening topic accepted Eitri's trade");
        var expired = Open(Start()).Choices.First(c => c.Command == Command.Topic);
        Open(new("", Command.Inventory));
        Open(expired);
        if (payment.Owner != hero || arm.Owner != smith)
            throw new Exception("Leaving dialogue kept the old offer active");
        var accept = Open(Start()).Choices.First(c => c.Command == Command.Topic);
        Open(accept);
        if (payment.Owner != smith || arm.Owner != hero || app.Turn != turn)
            throw new Exception("Current Eitri confirmation failed");
        app.Restore(app.Checkpoint());
        if (hero.FindItem("DwarvenArm") == null || hero.FindItem("PlatinumAnvil") != null ||
            game.FindCreature(GlobalVars.cid_Eitri).FindItem("PlatinumAnvil") == null)
            throw new Exception("Eitri trade lost on reload");
        Console.WriteLine("OK  Stale dialogue rejected and confirmed Eitri trade restored");
    }
}
