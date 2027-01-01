using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Mobile;
using NWR.Universe;
using ZRLib.Core;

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

    public static void CheckLanguages(string root)
    {
        using var seed = new SeededEngine(58);
        byte[] save;
        int price, coins, till;
        static NWCreature Seller(Player p) => (NWCreature)p.CurrentField.FindBuilding(p.PosX, p.PosY).Holder;
        using (var ru = new Midgard(root, language: GameLanguage.Russian)) {
            ru.CreateHero((int)SysCreature.sc_Blacksmith, "Ярослав");
            var hero = GlobalVars.nwrGame.Player;
            var stock = Stock(hero);
            hero.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, stock.PosX, stock.PosY, StaticData.MapArea, true, false);
            var seller = Seller(hero);
            var buy = ru.Open(new("", Command.Ground), false).Choices.Single(c => c.Command == Command.Buy && c.Id == stock.UID);
            price = stock.GetTradePrice(hero, seller);
            coins = hero.Money;
            till = seller.Money;
            string item = stock.Entry.Name;
            if (!ru.TrySetLanguage(GameLanguage.English) || ru.Perform(buy) ||
                hero.GetDebt(seller.Name) != 0 || stock.Entry.Name == item)
                throw new Exception("Old shop quote accepted or item name not updated");
            var english = ru.Open(new("", Command.Ground), false).Choices.Single(c => c.Command == Command.Buy && c.Id == stock.UID);
            if (!english.Label.Contains($"{price} gold") || !english.Label.Contains(stock.Entry.Name) ||
                !ru.TrySetLanguage(GameLanguage.Russian) || ru.Perform(english) || stock.Entry.Name != item)
                throw new Exception("Shop price or name changed on live switch: " + english.Label);
            buy = ru.Open(new("", Command.Ground), false).Choices.Single(c => c.Command == Command.Buy && c.Id == stock.UID);
            if (!buy.Label.Contains($"Купить в долг · {price} зол.") || !ru.Perform(buy) ||
                hero.GetDebt(seller.Name) != price || !ru.MovementFeedback.Contains($"Долг {price}"))
                throw new Exception("Missing Russian purchase on credit");
            save = ru.Checkpoint();
            LegacyBalances();
        }
        using (var en = new Midgard(root, save)) {
            var hero = GlobalVars.nwrGame.Player;
            var seller = Seller(hero);
            var shop = en.Open(new("", Command.Ground), false);
            if (hero.GetDebt(seller.Name) != price || !shop.Text.Contains($"Debt {price}"))
                throw new Exception($"English reload lost {price} owed to {seller.Name}");
            if (!en.Perform(shop.Choices.Single(c => c.Command == Command.Pay)) || hero.GetDebt(seller.Name) != 0)
                throw new Exception("Payment unavailable after changing language");
            save = en.Checkpoint();
        }
        using (var ru = new Midgard(root, save, GameLanguage.Russian)) {
            var hero = GlobalVars.nwrGame.Player;
            var seller = Seller(hero);
            if (hero.GetDebt(seller.Name) != 0 || hero.Money != coins - price || seller.Money != till + price ||
                ru.Open(new("", Command.Ground), false).Choices.Any(c => c.Command == Command.Pay))
                throw new Exception("Changing language revived a paid debt or altered balances");
        }
        Console.WriteLine("OK  Russian shop credit, English payment and Russian recheck");
    }

    static void LegacyBalances()
    {
        // Write old records directly. The same personal name under a different
        // shop title and a different person with the same title stay separate.
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        void DebtRecord(string lender, int value)
        {
            writer.Write((byte)StaticData.SID_DEBT);
            StreamUtils.WriteString(writer, lender, StaticData.DefEncoding);
            StreamUtils.WriteInt(writer, value);
        }
        StreamUtils.WriteInt(writer, 9);
        DebtRecord("кузнец Erik", 7);
        DebtRecord("blacksmith Erik", 11);
        DebtRecord("merchant Erik", 13);
        DebtRecord("blacksmith Eriksson", 17);
        DebtRecord("unknown Erik", 19);
        DebtRecord("conjurer Erik", 23);
        DebtRecord("woodsman Erik", 29);
        DebtRecord("alchemist Erik", 31);
        DebtRecord("sage Erik", 37);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        var memory = new Memory(GlobalVars.nwrGame.Player);
        memory.LoadFromStream(reader, NWGameSpace.RGF_Version);
        int Due(string lender) => ((Debt)memory.Find("Debt_" + lender)).Value;
        if (memory.Data.Count != 8 || Due("кузнец Erik") != 18 || Due("купец Erik") != 13 ||
            Due("кузнец Eriksson") != 17 || Due("unknown Erik") != 19 ||
            Due("фокусник Erik") != 23 || Due("охотник Erik") != 29 || Due("алхимик Erik") != 31 ||
            Due("мудрец Erik") != 37)
            throw new Exception("Legacy lender aliases or distinct balances lost");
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
