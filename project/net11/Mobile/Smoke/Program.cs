using NWR.Mobile;

var art = typeof(Midgard).Assembly.GetManifestResourceNames().Where(k => k.StartsWith("art/")).ToArray();
foreach (var name in art) {
    var sprite = Sprites.Get(name[4..]);
    if (sprite?.Length != 32 * 30) throw new InvalidDataException(name);
}
Console.WriteLine($"OK  Decoded {art.Length} classic sprites");

var folder = Directory.CreateTempSubdirectory("midgard-");
try {
    byte[] checkpoint;
    AdventureChecks.Run(Path.Combine(folder.FullName, "adventure"), args.Contains("--all-heroes"));
    using (var test = new Midgard(Path.Combine(folder.FullName, "controls"))) {
        Choice Find(Command panel, string text) => test.Open(new("", panel), false).Choices.Single(c => c.Label.Contains(text));
        void ItemAction(Command action) {
            var item = Find(Command.Inventory, "mace");
            var command = test.Open(item, false).Choices.Single(c => c.Command == action);
            if (!test.Perform(command)) throw new InvalidOperationException(action.ToString());
        }
        ItemAction(Command.Remove);
        ItemAction(Command.Drop);
        if (!test.Perform(Find(Command.Ground, "mace"))) throw new InvalidOperationException("Pickup");
        ItemAction(Command.Equip);
        Require(test, 4, "33, 11");
        var saved = test.Checkpoint();
        test.Restore(null);
        Require(test, 0, "33, 11");
        test.Restore(saved);
        Require(test, 4, "33, 11");
        Find(Command.Inventory, "Equipped · mace");
        Console.WriteLine("OK  Equipment, drop, pickup, restart and manual restore");
    }
    using (var game = new Midgard(folder.FullName)) {
        Require(game, 0, "33, 11");
        var first = game.Render().ToArray();
        if (!first.SequenceEqual(game.Render())) throw new InvalidOperationException("Unstable redraw");
        CheckSprite(first, "creatures/Viking", 5, 4);
        CheckSprite(first, "creatures/Guardsman", 6, 4);
        game.Act(4);
        Require(game, 1, "33, 11");
        game.Act(3);
        Require(game, 2, "32, 11");
        checkpoint = game.Checkpoint();
    }
    using (var route = new Midgard(Path.Combine(folder.FullName, "barriers"))) {
        for (int i = 0; i < 9; i++) route.Act(3);
        Require(route, 9, "25, 11");
        if (route.MovementFeedback != "West · blocked by wall")
            throw new InvalidOperationException("Missing wall feedback");
        for (int i = 0; i < 3; i++) route.Act(7);
        route.Act(3);
        route.Act(3);
        Require(route, 14, "23, 14");
        if (route.Map()[4][0] != '=' || route.MovementFeedback != "")
            throw new InvalidOperationException("Fence missing or stale movement feedback");
        route.Act(5);
        Require(route, 15, "24, 14");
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
    if (game.Render().Any(pixel => (pixel >>> 24) != 255))
        throw new InvalidOperationException("Unexpected transparent output");
    if (!game.Ready || game.Turn != turn || game.Position != position ||
        game.Health != "HP 30/30   MP 0/0" || game.Map()[4][5] != '@')
        throw new InvalidOperationException($"Turn {game.Turn} at {game.Position}, {game.Health}");
}

static void CheckSprite(int[] frame, string name, int col, int row)
{
    var sprite = Sprites.Get(name) ?? throw new InvalidDataException(name);
    int count = 0;
    for (int y = 2; y < 28; y++)
        for (int x = 2; x < 30; x++) {
            int pixel = sprite[y * 32 + x];
            if (pixel == 0) continue;
            if (frame[(row * 30 + y) * Midgard.Width + col * 32 + x] != pixel)
                throw new InvalidOperationException($"Unexpected artwork for {name}");
            count++;
        }
    if (count == 0) throw new InvalidDataException(name);
}
