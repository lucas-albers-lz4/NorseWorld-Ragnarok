using NWR.Mobile;

var folder = Directory.CreateTempSubdirectory("midgard-");
try {
    byte[] checkpoint;
    using (var game = new Midgard(folder.FullName)) {
        Require(game, 0, "33, 11");
        game.Act(4);
        Require(game, 1, "33, 11");
        game.Act(3);
        Require(game, 2, "32, 11");
        checkpoint = game.Checkpoint();
    }
    using var resumed = new Midgard(Path.Combine(folder.FullName, "second"), checkpoint);
    Require(resumed, 2, "32, 11");
    for (int turn = 3; turn <= 30; turn++) {
        resumed.Act(4);
        Require(resumed, turn, "32, 11");
    }
    Console.WriteLine("OK  Midgard, 30 actions with checkpoint and reload");
} finally {
    folder.Delete(true);
}

static void Require(Midgard game, int turn, string position)
{
    if (!game.Ready || game.Turn != turn || game.Position != position ||
        game.Health != "HP 30/30   MP 0/0" || game.Map()[4][5] != '@')
        throw new InvalidOperationException($"Turn {game.Turn} at {game.Position}, {game.Health}");
}
