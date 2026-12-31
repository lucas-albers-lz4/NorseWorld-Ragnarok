using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Universe;

internal static class ShopChecks
{
    static Item Stock(Player hero)
    {
        var village = hero.CurrentField;
        for (int i = 0; i < village.Items.Count; i++) {
            var item = village.Items[i];
            var shop = village.FindBuilding(item.PosX, item.PosY);
            if (shop?.Holder is not NWCreature seller || !seller.IsTrader ||
                shop.Doors.Count == 0 || village.FindCreature(item.PosX, item.PosY) != null ||
                hero.FindItem(item.Entry.Sign) != null || item.Count != 1 || !item.Ware) continue;
            if (item.GetTradePrice(hero, seller) > 0 && hero.CanBuy(item, seller) && hero.CanTake(item, true))
                return item;
        }
        throw new Exception("No affordable stock");
    }

    public static void Run(string root)
    {
        using var app = new Midgard(root);
        app.CreateHero((int)SysCreature.sc_Blacksmith, "Smith");
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var stock = Stock(hero);
        var field = hero.CurrentField;
        var shop = field.FindBuilding(stock.PosX, stock.PosY);
        var seller = (NWCreature)shop.Holder;
        hero.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, stock.PosX, stock.PosY, StaticData.MapArea, true, false);
        string sign = stock.Entry.Sign;
        stock.Identified = true;
        int price = stock.GetTradePrice(hero, seller), coins = hero.Money, till = seller.Money;
        var checkpoint = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_SHOP_FIXTURE") is string path)
            File.WriteAllBytes(path, checkpoint);

        // Reproduce the desktop inventory's in-shop branch on the same stock.
        if (!hero.CanTake(stock, true) || !hero.CanBuy(stock, seller)) throw new Exception("Invalid shop fixture");
        hero.Buy(stock, seller, true);
        if (stock.Owner != hero || hero.GetDebt(seller.Name) != price || hero.Money != coins ||
            seller.Money != till || app.Turn != 0) throw new Exception("Desktop credit control");
        Console.WriteLine($"Desktop {stock.Entry.Sign}, price {price}, debt {hero.GetDebt(seller.Name)}");

        app.Restore(checkpoint);
        hero = game.Player;
        field = hero.CurrentField;
        stock = (Item)field.FindItem(hero.PosX, hero.PosY);
        shop = field.FindBuilding(hero.PosX, hero.PosY);
        seller = (NWCreature)shop.Holder;
        var entry = app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Ground);
        if (entry.Label != "Shop" || !entry.OpensPanel) throw new Exception("Shop action missing");
        var floor = app.Open(entry, false);
        var pickup = floor.Choices.FirstOrDefault(c => c.Command == Command.PickUp && c.Id == stock.UID);
        if (app.Perform(pickup ?? new("", Command.PickUp, stock.UID)) || pickup != null ||
            field.Items.IndexOf(stock) < 0 || hero.GetDebt(seller.Name) != 0 || hero.Money != coins || app.Turn != 0)
            throw new Exception($"Free shop pickup of {stock.Entry.Sign}, debt {hero.GetDebt(seller.Name)}, coins {hero.Money}");
        var buy = floor.Choices.Single(c => c.Command == Command.Buy && c.Id == stock.UID);
        if (!buy.Label.Contains($"{price} gold") || !floor.Choices.Any(c => c.Command == Command.Buy && c.Id != stock.UID))
            throw new Exception("Shop missed its price or the rest of the floor");

        // A quote can go stale even when no game turn has elapsed.
        void Reject(Choice choice)
        {
            if (app.Perform(choice) || app.Turn != 0) throw new Exception("Stale trade accepted: " + choice.Label);
        }
        stock.Count++;
        Reject(buy);
        stock.Count--;
        // Reject both the old quote and a fresh one with one gold too little.
        int removed = coins - price + 1;
        hero.SubMoney(removed);
        Reject(buy);
        Reject(app.Open(entry, false).Choices.Single(c => c.Command == Command.Buy && c.Id == stock.UID));
        if (hero.Money != price - 1 || hero.GetDebt(seller.Name) != 0 || field.Items.IndexOf(stock) < 0)
            throw new Exception("Unaffordable stock changed the shop or the purse");
        hero.AddMoney(removed);
        seller.SubMoney(1);
        Reject(buy);
        seller.AddMoney(1);
        hero.AddDebt(seller.Name, 1);
        Reject(buy);
        hero.SubDebt(seller.Name, 1);
        var other = Enumerable.Range(0, field.Creatures.Count).Select(i => field.Creatures[i])
            .First(c => c != seller && c.IsTrader);
        shop.Holder = other;
        Reject(buy);
        shop.Holder = seller;
        hero.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, 0, 0, StaticData.MapArea, true, false);
        Reject(buy);
        hero.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, stock.PosX, stock.PosY, StaticData.MapArea, true, false);

        void Balance(int purse, int debt)
        {
            if (hero.Money != purse || seller.Money != till + coins - purse ||
                hero.GetDebt(seller.Name) != debt || app.Turn != 0)
                throw new Exception($"Shop balance: purse {hero.Money}, debt {hero.GetDebt(seller.Name)}, till {seller.Money}");
            foreach (var door in shop.Doors)
                if (door.State != (debt == 0 ? DoorState.Opened : DoorState.Closed))
                    throw new Exception("Shop doors disagree with debt");
        }
        if (!app.Perform(buy) || stock.Owner != hero || field.Items.IndexOf(stock) != -1)
            throw new Exception("Shop purchase failed");
        Reject(buy);
        Balance(coins, price);
        Choice Pay() => app.Open(new("", Command.Ground), false).Choices.Single(c => c.Command == Command.Pay);
        var oldPay = Pay();
        var unpaid = app.Checkpoint();
        app.Restore(unpaid);
        hero = game.Player;
        field = hero.CurrentField;
        shop = field.FindBuilding(hero.PosX, hero.PosY);
        seller = (NWCreature)shop.Holder;
        stock = hero.FindItem(sign);
        Reject(oldPay);
        Balance(coins, price);

        var sell = app.Open(new("", Command.Item, stock.UID), false).Choices.Single(c => c.Command == Command.Sell);
        int credit = stock.GetTradePrice(seller, hero);
        Reject(new("", Command.Drop, stock.UID));
        var fullPrice = Pay();
        if (!sell.Label.Contains($"{credit} gold") || !app.Perform(sell) || hero.Items.IndexOf(stock) >= 0 ||
            field.Items.IndexOf(stock) < 0) throw new Exception("Sell against existing shop debt");
        Reject(fullPrice);
        Reject(sell);
        Reject(new("", Command.PickUp, stock.UID));
        int remainder = price - credit;
        Balance(coins, remainder);

        // Stage a reduced purse to check partial payment and the closed exit.
        int partial = remainder / 2;
        hero.SubMoney(coins - partial);
        if (!app.Perform(Pay()) || hero.Money != 0 || hero.GetDebt(seller.Name) != remainder - partial ||
            seller.Money != till + partial || app.Turn != 0) throw new Exception("Partial shop payment");
        foreach (var door in shop.Doors)
            if (door.State != DoorState.Closed) throw new Exception("Partial payment opened the shop");
        hero.AddMoney(coins - partial);
        var settle = Pay();
        if (!app.Perform(settle)) throw new Exception("Pay remaining debt");
        Reject(settle);
        Balance(coins - remainder, 0);
        Console.WriteLine("OK  Touch shop stock, stale offers, credit, reload, sale, payment and doors");
    }
}
