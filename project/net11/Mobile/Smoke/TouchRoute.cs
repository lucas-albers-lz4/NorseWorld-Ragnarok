using BSLib;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using NWR.Game;
using NWR.Mobile;

// Exercise one touch action at a time against the live player, even after reloads.
internal sealed class TouchRoute(Midgard app)
{
    private static NWGameSpace Game => GlobalVars.nwrGame;
    private static Player Hero => Game.Player;

    public void At(int land, int turn, string position)
    {
        if (!app.Ready || app.Turn != turn || app.Position != position || Hero.CurrentField.LandID != land)
            throw new Exception($"Unexpected location {app.Position} in land {Hero.CurrentField.LandID} on turn {app.Turn}");
    }

    public void Move(int direction, int count = 1)
    {
        for (int i = 0; i < count; i++) {
            int turn = app.Turn;
            app.Act(direction);
            if (!app.Ready || app.Turn != turn + 1) throw new Exception("Lost control on turn " + turn);
        }
    }

    public void Step(int dir)
    {
        if (dir == Directions.DtNone) throw new Exception("No path from " + app.Position);
        Move(4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);
    }

    public void Walk(ExtPoint target, int limit = 90)
    {
        int turn = app.Turn;
        while (!Hero.Location.Equals(target)) {
            var step = Hero.GetStep(target);
            if (step.IsEmpty || app.Turn - turn >= limit) throw new Exception("Cannot reach " + target);
            Step(Directions.GetDirByCoords(Hero.PosX, Hero.PosY, step.X, step.Y));
        }
    }

    // Shop stock can refresh on the walk. As in VillageShop.FindSupply,
    // plan one step towards current stock or wait outside for a refresh.
    public void BuySupply(string sign, int price, int limit)
    {
        var field = Hero.CurrentField;
        for (int i = 0; i <= limit; i++) {
            var shop = Enumerable.Range(0, field.Items.Count).Select(j => field.Items[j])
                .Where(it => it.Entry.Sign == sign && it.State == ItemState.is_Normal)
                .Select(it => field.FindBuilding(it.PosX, it.PosY))
                .FirstOrDefault(b => b?.Holder is NWR.Creatures.NWCreature { IsTrader: true });
            if (shop != null && shop.Area.Contains(Hero.PosX, Hero.PosY)) {
                Buy(sign, price);
                return;
            }
            if (i == limit) break;
            int dir = FieldPlay.ShopDirection(Hero, shop, askPassage: i > 40);
            if (dir == Directions.DtNone || dir == Directions.DtPlace) Move(4);
            else Step(dir);
        }
        throw new Exception($"Could not buy {sign} by turn {app.Turn}");
    }

    public void ReachFortress()
    {
        if (Hero.CurrentField.LandID != GlobalVars.Land_Village || Hero.Money != 1000 ||
            Hero.FindItem("Potion_Mead") != null || Hero.FindItem("Scroll_Traveling") != null)
            throw new Exception("Expected the village before shopping");
        using (new SeededEngine(2)) BuySupply("Potion_Mead", 60, 850);
        using (new SeededEngine(35)) BuySupply("Scroll_Traveling", 258, 850);
        using var travel = new SeededEngine(58);
        Commit(Option("Potion_Mead", Command.Use));
        if (!Hero.Confused || Hero.FindItem("Scroll_Traveling").State != ItemState.is_Normal)
            throw new Exception("Expected confusion and an ordinary Traveling scroll");
        using (new SeededEngine(393)) Commit(Option("Scroll_Traveling", Command.Read));
        if (Hero.LayerID != GlobalVars.Layer_Asgard || Hero.FindItem("Potion_Mead") != null ||
            Hero.FindItem("Scroll_Traveling") != null) throw new Exception("Missed Asgard");
        Commit(Option("Potion_Curing", Command.Use));
        if (Hero.Confused) throw new Exception("Still confused");
        Walk(new ExtPoint(40, 11));
        Commit(app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Stairs));
        Console.WriteLine($"Reached the fortress on turn {app.Turn}");
    }

    public Panel Ground()
    {
        var action = app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Ground);
        return app.Open(action, false);
    }

    public void Buy(string sign, int price, int? id = null)
    {
        int turn = app.Turn, before = Hero.Money;
        var shop = Ground();
        var offer = shop.Choices.Single(c => c.Command == Command.Buy &&
            (!id.HasValue || c.Id == id.Value) && Game.FindEntity(c.Id) is Item item && item.Entry.Sign == sign);
        if (!offer.Label.Contains($"· {price} gold ·") || !app.Perform(offer) || Hero.Money != before ||
            Hero.FindItem(sign)?.Owner != Hero || app.Turn != turn)
            throw new Exception("Incorrect credit purchase for " + sign);
        var pay = Ground().Choices.Single(c => c.Command == Command.Pay);
        if (pay.Label != $"Pay {price} gold" || !app.Perform(pay) || Hero.Money != before - price ||
            app.Turn != turn || Ground().Choices.Any(c => c.Command == Command.Pay))
            throw new Exception("Wrong settlement for " + sign);
        Console.WriteLine($"Paid {price} gold for {sign} on turn {turn}, {Hero.Money} left");
    }

    public Choice Option(string sign, Command command)
    {
        var item = Hero.FindItem(sign);
        var pack = app.Open(new("", Command.Inventory), false);
        var details = app.Open(pack.Choices.Single(c => c.Command == Command.Item && c.Id == item.UID), false);
        return details.Choices.Single(c => c.Command == command);
    }

    public void Commit(Choice choice)
    {
        int turn = app.Turn;
        if (!app.Perform(choice) || app.Turn != turn + 1 || !app.Ready)
            throw new Exception("Failed to commit " + choice.Label);
    }
}
