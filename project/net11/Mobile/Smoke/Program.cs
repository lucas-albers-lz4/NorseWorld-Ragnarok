using NWR.Tests.Integration.Scenarios;
using NWR.Mobile;

var art = typeof(Midgard).Assembly.GetManifestResourceNames().Where(k => k.StartsWith("art/")).ToArray();
foreach (var name in art) {
    var sprite = Sprites.Get(name[4..]);
    if (sprite?.Length != 32 * 30) throw new InvalidDataException(name);
}
Console.WriteLine($"OK  Decoded {art.Length} classic sprites");

var folder = Directory.CreateTempSubdirectory("midgard-");
try {
    if (args.Length == 0 || args is ["--touch"]) {
        TouchMapChecks.Run(Path.Combine(folder.FullName,"touch"));
        if (args.Length != 0) {
            using (new SeededEngine(95))
                ShootingChecks.Run(Path.Combine(folder.FullName, "shooting"));
            return;
        }
    }
    if (args is ["--languages"]) {
        LanguageChecks.Run(Path.Combine(folder.FullName, "languages"));
        RussianPanelChecks.Run(Path.Combine(folder.FullName, "ru-panels"));
        OutcomeChecks.Run(Path.Combine(folder.FullName, "outcomes"));
        return;
    }
    if (args is ["--lessons", var lessons]) {
        ConjurerChecks.Run(Path.Combine(folder.FullName, "lessons"), File.ReadAllBytes(lessons));
        return;
    }
    if (args is ["--eyes" or "--eyes-mixed" or "--eyes-transport" or "--hammer", var eyeStart]) {
        EyeChecks.Run(Path.Combine(folder.FullName, "eyes"), File.ReadAllBytes(eyeStart), args[0]);
        return;
    }
    if (args is ["--thokk-route"]) {
        ThokkChecks.Run(Path.Combine(folder.FullName, "thokk"));
        return;
    }
    if (args is ["--enchant", var anvilStart]) {
        EnchantmentChecks.Run(Path.Combine(folder.FullName, "enchant"), File.ReadAllBytes(anvilStart));
        return;
    }
    if (args is ["--crypt", var deepStart]) {
        CryptChecks.Run(Path.Combine(folder.FullName, "crypt"), File.ReadAllBytes(deepStart));
        return;
    }
    if (args is ["--muspelheim" or "--muspelheim-village", var muspelheimStart]) {
        MuspelheimChecks.Run(Path.Combine(folder.FullName, "muspelheim"), File.ReadAllBytes(muspelheimStart),
            fromVillage: args[0] == "--muspelheim-village");
        return;
    }
    if (args is ["--sea" or "--sea-retreat", var seaStart]) {
        SeaChecks.Run(Path.Combine(folder.FullName, "sea"), File.ReadAllBytes(seaStart), retreat: args[0] == "--sea-retreat");
        return;
    }
    if (args is ["--river", var riverStart]) {
        RiverChecks.Run(Path.Combine(folder.FullName, "river"), File.ReadAllBytes(riverStart));
        return;
    }
    if (args is ["--wasteland", var start]) {
        WastelandChecks.Run(Path.Combine(folder.FullName, "wasteland"), File.ReadAllBytes(start));
        return;
    }
    if (args is not ([] or ["--all-heroes"])) {
        Console.Error.WriteLine("Unknown or incomplete Smoke arguments. See Mobile/README.md.");
        Environment.ExitCode = 2;
        return;
    }
    using (new SeededEngine(71))
        CharacterChecks.Run(Path.Combine(folder.FullName, "character"));
    using (new SeededEngine(71))
        WishChecks.Run(Path.Combine(folder.FullName, "wish"));
    byte[] checkpoint;
    OcarinaChecks.Run(Path.Combine(folder.FullName, "ocarina"));
    OutcomeChecks.Run(Path.Combine(folder.FullName, "outcomes"));
    RechargeChecks.Run(Path.Combine(folder.FullName, "recharge"));
    IdentifyChecks.Run(Path.Combine(folder.FullName, "identify"));
    using (new SeededEngine(110))
        BlessingChecks.Run(Path.Combine(folder.FullName, "blessing"));
    using (new SeededEngine(108))
        ShopChecks.Run(Path.Combine(folder.FullName, "shop"));
    using (new SeededEngine(109))
        SailingChecks.Run(Path.Combine(folder.FullName, "sailing"));
    using (new SeededEngine(101))
        DiggingChecks.Run(Path.Combine(folder.FullName, "digging"));
    using (new SeededEngine(95))
        ShootingChecks.Run(Path.Combine(folder.FullName, "shooting"));
    using (new SeededEngine(59))
        GemChecks.Run(Path.Combine(folder.FullName, "gem"));
        RayWandChecks.Run(Path.Combine(folder.FullName, "death-wand"));
    using (new SeededEngine(88))
        MovementChecks.Run(Path.Combine(folder.FullName, "movement"));
    TravelChecks.Run(Path.Combine(folder.FullName, "travel"));
    // A long time jump must not change the NPC rolls in later route tests.
    using (new SeededEngine(85))
        await ScrollChecks.Run(Path.Combine(folder.FullName, "scrolls"));
    StairChecks.Run(Path.Combine(folder.FullName, "stairs"));
    InspectionChecks.Run(Path.Combine(folder.FullName, "inspection"));
    await RelocationChecks.Run(Path.Combine(folder.FullName, "relocation"));
    MeleeChecks.Run(Path.Combine(folder.FullName, "melee"));
    UndeadChecks.Run(Path.Combine(folder.FullName, "undead"));
    HornChecks.Run(Path.Combine(folder.FullName, "horn"));
    SoulChecks.Run(Path.Combine(folder.FullName, "soul"));
    OrbChecks.Run(Path.Combine(folder.FullName, "orb"));
    QuickStartChecks.Run(Path.Combine(folder.FullName, "loot"));
    await ForcedChecks.Run(Path.Combine(folder.FullName, "forced"));
    UndeadHeroChecks.Run(Path.Combine(folder.FullName, "undead-hero"));
    RestorationChecks.Run(Path.Combine(folder.FullName, "restoration"));
    using (new SeededEngine(58))
        FalerynChecks.Run(Path.Combine(folder.FullName, "faleryn"));
    DrainingChecks.Run(Path.Combine(folder.FullName, "draining"));
    TradeChecks.Run(Path.Combine(folder.FullName, "trade"));
    TerrainChecks.Run(Path.Combine(folder.FullName, "terrain"));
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
        CheckSprite(first, "Viking", 5, 4);
        CheckSprite(first, "Guardsman", 6, 4);
        game.Act(4);
        Require(game, 1, "33, 11");
        game.Act(3);
        Require(game, 2, "32, 11");
        checkpoint = game.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_RECOVERY_FIXTURE") is string path) File.WriteAllBytes(path, checkpoint);
    }
    // Keep wandering villagers off the route while checking wall and fence feedback.
    using (new SeededEngine(57))
    using (var route = new Midgard(Path.Combine(folder.FullName, "barriers"))) {
        for (int i = 0; i < 9; i++) route.Act(3);
        Require(route, 9, "25, 11");
        var diagnostics = route.Open(new("", Command.Menu), true).Choices.Single(c => c.Command == Command.Diagnostics);
        var export = route.Open(diagnostics, true).Choices.Single();
        var report = route.DiagnosticReport("Smoke");
        if (!diagnostics.OpensPanel || export.OpensPanel || export.Command != Command.ExportReport ||
            !report.Contains("Turn: 9\n") || !report.Contains("Position: 25, 11\n") ||
            !report.Contains("West · blocked by wall") || !report.Contains(route.Health) ||
            report.Contains(folder.FullName) || !report.Contains("Recent messages:"))
            throw new InvalidOperationException("Diagnostic context missing or unsafe");
        var failure = Midgard.FailureReport("Smoke", new InvalidDataException(folder.FullName));
        if (failure.Contains(folder.FullName) || !failure.Contains("Error: InvalidDataException"))
            throw new InvalidOperationException("Failure report leaked private data or omitted error type");
        Require(route, 9, "25, 11");
        Console.WriteLine("OK  Local diagnostics and sanitized load failure");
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
    CheckpointChecks.Run(Path.Combine(folder.FullName, "retry"), checkpoint);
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
    var sprite = Sprites.Occupant(name) ?? throw new InvalidDataException(name);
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
