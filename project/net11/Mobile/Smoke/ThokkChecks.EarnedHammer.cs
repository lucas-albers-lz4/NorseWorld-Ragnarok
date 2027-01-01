using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

// Reuse the pit, checkpoint and delivery controls on the no-wish Viking route.
internal sealed partial class ThokkChecks
{
    const string Travel = "Scroll_Traveling", Stop = "Scroll_TimeStop", Blessing = "Scroll_Blessing";

    void Read(string sign) => touch.Commit(touch.Option(sign, Command.Read));

    void BlessScroll(string sign)
    {
        var scroll = hero.FindItem(sign);
        if (scroll.State != ItemState.is_Normal) throw new Exception("Expected ordinary " + sign);
        ApplyScroll(Blessing, scroll);
        if (scroll.State != ItemState.is_Blessed) throw new Exception("Failed to bless " + sign);
    }

    void VisitAsgard()
    {
        Drink("Mead");
        if (!hero.Confused || hero.FindItem(Travel).State != ItemState.is_Normal)
            throw new Exception("Expected confusion and ordinary Traveling");
        using (new SeededEngine(393)) Read(Travel);
        if (hero.LayerID != GlobalVars.Layer_Asgard || hero.FindItem("Potion_Mead") != null || hero.FindItem(Travel) != null)
            throw new Exception("Missed Asgard");
        int start = app.Turn;
        while (hero.Confused) {
            if (app.Turn - start >= 40) throw new Exception("Still confused");
            touch.Move(4);
        }
    }

    int FrozenPitStep()
    {
        if (!game.TimeStop) throw new Exception("Time resumed before the last pit");
        var field = hero.CurrentField;
        int step = FieldPlay.Search(hero.Location, field.Width, field.Height, FieldPlay.Order,
            (x, y) => field.FindCreature(x, y) == null && !field.IsTrap(x, y) && hero.CanMove(field, x, y),
            (x, y) => field.GetTile(x, y).ForeBase == PlaceID.pid_SmallPit ? 0 : -1, out _);
        if (step == Directions.DtNone) throw new Exception("No clear path to a pit at " + app.Position);
        return step;
    }

    internal void DeliverPurchasedHammer(Action<string> take)
    {
        using var route = new SeededEngine(69);
        using (new SeededEngine(2)) touch.BuySupply("Potion_Mead", 60, 600);
        using (new SeededEngine(35)) touch.BuySupply(Travel, 258, 650);
        if (hero.Money != 1804 || Eyes() != 5) throw new Exception("Wrong balance after resupply");
        VisitAsgard();
        Walk(40, 11);
        Stairs();
        if (hero.LayerID != GlobalVars.Layer_GodsFortress) throw new Exception("Missed fortress");

        using var halls = new SeededEngine(69);
        take(Travel);
        take(Blessing);
        BlessScroll(Travel);
        take(Stop);
        take(Blessing);
        BlessScroll(Stop);
        take(Stop);
        take(Blessing);
        take(Travel);
        take("Scroll_Recall");
        using (new SeededEngine(43)) Read(Travel);
        CrossToHalls();
        Console.WriteLine($"Reached Grynr Halls on turn {app.Turn}");
        Read(Stop);
        var hammer = SolvePits(FrozenPitStep);
        if (!game.TimeStop) throw new Exception("Time resumed before hammer pickup");

        using var home = new SeededEngine(69);
        using (new SeededEngine(1)) Read("Scroll_Recall");
        if (hero.CurrentField.LandID != GlobalVars.Land_Village) throw new Exception("Recall missed the village");
        using (new SeededEngine(2)) touch.BuySupply("Potion_Mead", 60, 425);
        VisitAsgard();
        var thor = game.FindCreature(GlobalVars.cid_Thor);
        if (hammer.Owner == hero) Approach(thor, hammer, limit: 72);
        if (hammer.Owner == hero) touch.Move(4);
        if (hammer.Owner != thor) throw new Exception("Thor did not accept Mjollnir");
        int turn = app.Turn;
        string position = app.Position;
        app.Restore(app.Checkpoint());
        touch.At(GlobalVars.Land_Valhalla, turn, position);
        thor = game.FindCreature(GlobalVars.cid_Thor);
        int delivered = Enumerable.Range(0, thor.Items.Count).Select(i => thor.Items[i])
            .Where(i => i.Entry.Sign == "Mjollnir").Sum(i => i.Count);
        if (delivered != 1 || hero.Money != 1744 || !hero.FindItem("Ring_SoulTrapping").InUse ||
            game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor) != QuestItemState.Completed)
            throw new Exception("Wrong delivery or balance after reload");
        foreach (var sign in new[] { Eye, "Mjollnir", "Wand_Wishing", "Potion_Mead", "Scroll_Recall", Travel })
            if (hero.FindItem(sign) != null) throw new Exception("Unexpected cargo " + sign);
        foreach (var sign in new[] { Stop, Blessing }) {
            var items = Enumerable.Range(0, hero.Items.Count).Select(i => hero.Items[i]);
            var reserve = items.Single(item => item.Entry.Sign == sign);
            if (reserve.Count != 1 || reserve.State != ItemState.is_Normal)
                throw new Exception("Incorrect reserve " + sign);
        }
        string result = $"{delivered} {turn} {hero.Money} {hero.HPCur} {hero.Satiety}";
        if (Environment.GetEnvironmentVariable("MIDGARD_HAMMER_RESULT") is string path && File.ReadAllText(path) != result)
            throw new Exception($"Engine returned {File.ReadAllText(path)}, touch returned {result}");
        Console.WriteLine($"OK  Thor holds Mjollnir after reload on turn {turn}, {hero.Money} gold left");
    }
}
