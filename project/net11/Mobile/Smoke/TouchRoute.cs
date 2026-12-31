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

    public Panel Ground()
    {
        var action = app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Ground);
        return app.Open(action, false);
    }

    public void Buy(string sign, int price)
    {
        int turn = app.Turn, before = Hero.Money;
        var shop = Ground();
        var offer = shop.Choices.Single(c => c.Command == Command.Buy &&
            Game.FindEntity(c.Id) is NWR.Items.Item item && item.Entry.Sign == sign);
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
