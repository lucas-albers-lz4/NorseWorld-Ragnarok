using NWR.Game;
using NWR.Game.Story;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

internal static class OutcomeChecks
{
    public static void Run(string root)
    {
        Check(Path.Combine(root, "victory"), true);
        Check(Path.Combine(root, "defeat"), false);
        Console.WriteLine("OK  Ragnarok victory and defeat across pre-result and post-result reloads");
    }

    static void Check(string root, bool win)
    {
        using var seed = new SeededEngine(59);
        byte[] before, after;
        string expected;
        using (var app = new Midgard(root)) {
            var game = GlobalVars.nwrGame;
            expected = win ? "Victory · " + BaseLocale.GetStr(RS.rs_RagnarokVictory)
                : "Defeat · " + BaseLocale.GetStr(RS.rs_RagnarokDefeat);
            // Same controlled casualties as RagnarokOutcomeTests. The actual
            // turn loop, not the fixture, selects and dispatches the result.
            game.DoRagnarok();
            int[] ids = win
                ? [GlobalVars.cid_Jormungand, GlobalVars.cid_Garm, GlobalVars.cid_Loki, GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir]
                : [GlobalVars.cid_Heimdall, GlobalVars.cid_Thor, GlobalVars.cid_Tyr, GlobalVars.cid_Freyr, GlobalVars.cid_Odin];
            foreach (var id in ids) game.FindCreature(id).Death("Staged Ragnarok casualty", null);
            before = app.Checkpoint();
            if (Environment.GetEnvironmentVariable(win ? "MIDGARD_VICTORY_FIXTURE" : "MIDGARD_DEFEAT_FIXTURE") is string path)
                File.WriteAllBytes(path, before);
            game.Journal.StoreMessage(win ? JournalItem.SIT_QUEST_Y : JournalItem.SIT_QUEST_N, expected);
            app.Restore(app.Checkpoint());
            if (game.RagnarokOutcomeReported || app.Message == expected)
                throw new Exception("Reported an outcome before the engine resolved the battle");
            app.Restore(before);
            new TouchRoute(app).Move(4);
            if (!game.RagnarokOutcomeReported || app.Message != expected)
                throw new Exception($"Missing live result. Expected {expected}, got {app.Message}");
            after = app.Checkpoint();
        }

        using (var translated = new Midgard(root, after, GameLanguage.Russian)) {
            string result = win ? "Победа · " + BaseLocale.GetStr(RS.rs_RagnarokVictory)
                : "Поражение · " + BaseLocale.GetStr(RS.rs_RagnarokDefeat);
            if (translated.Message != result || !translated.Open(new("", Command.Character), false).Text.Contains(result))
                throw new Exception("English ending lost after switching to Russian");
            translated.Restore(before);
            new TouchRoute(translated).Move(4);
            if (translated.Message != result) throw new Exception("Missing Russian ending");
            after = translated.Checkpoint();
        }

        using var resumed = new Midgard(root, after);
        var host = (HeadlessHost)GlobalVars.nwrHost;
        var journal = GlobalVars.nwrGame.Journal;
        string Sheet() => resumed.Open(new("", Command.Character), false).Text;
        if (resumed.Message != expected || !Sheet().Contains(expected))
            throw new Exception("Lost result on cold start: " + resumed.Message);
        int count = journal.Count;
        int recent = host.Messages.Count;
        if (!resumed.TrySetLanguage(GameLanguage.Russian) || !resumed.Message.StartsWith(win ? "Победа · " : "Поражение · ") ||
            !Sheet().Contains(resumed.Message) || host.Messages.Count != recent)
            throw new Exception("Language change lost or repeated the result");
        host.Messages.Add("Later message");
        if (!resumed.TrySetLanguage(GameLanguage.English) || resumed.Message != "Later message" ||
            host.Messages.Count != recent + 1 || !Sheet().Contains(expected))
            throw new Exception("Switching language replayed a result over a newer message");
        new TouchRoute(resumed).Move(4);
        if (host.Messages.Count(m => m == expected) != 1 || journal.Count != count || !Sheet().Contains(expected))
            throw new Exception("Repeated or lost the result on the next turn");

        // A save without the exact result entry cannot tell us who won.
        journal.Clear();
        journal.StoreMessage(JournalItem.SIT_DIALOG, expected);
        journal.StoreMessage(win ? JournalItem.SIT_QUEST_Y : JournalItem.SIT_QUEST_N, expected + "!");
        resumed.Restore(resumed.Checkpoint());
        if (Sheet().Contains(expected) || resumed.Message.Contains(expected))
            throw new Exception("Treated unrelated journal text as a result");
        resumed.Restore(after);
        resumed.Restore(before);
        if (Sheet().Contains(expected) || host.Messages.Contains(expected))
            throw new Exception("Stale result after loading an earlier turn");
        if (!win) {
            resumed.Restore(after);
            resumed.CreateHero((int)SysCreature.sc_Viking, "Astrid");
            if (Sheet().Contains(expected) || resumed.Message == expected)
                throw new Exception("New hero inherited a battle result");
        }
    }
}
