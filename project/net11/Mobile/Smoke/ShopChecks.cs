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
        int price = stock.GetTradePrice(hero, seller), coins = hero.Money, till = seller.Money;
        var checkpoint = app.Checkpoint();

        // Reproduce the desktop inventory's in-shop branch on the same stock.
        if (!hero.CanTake(stock, true) || !hero.CanBuy(stock, seller)) throw new Exception("Invalid shop fixture");
        stock.Identified = true;
        hero.Buy(stock, seller, true);
        if (stock.Owner != hero || hero.GetDebt(seller.Name) != price || hero.Money != coins ||
            seller.Money != till || app.Turn != 0) throw new Exception("Desktop credit control");
        Console.WriteLine($"Desktop {stock.Entry.Sign}, price {price}, debt {hero.GetDebt(seller.Name)}");

        app.Restore(checkpoint);
        hero = game.Player;
        field = hero.CurrentField;
        stock = (Item)field.FindItem(hero.PosX, hero.PosY);
        seller = (NWCreature)field.FindBuilding(hero.PosX, hero.PosY).Holder;
        var floor = app.Open(new("", Command.Ground), false);
        var pickup = floor.Choices.FirstOrDefault(c => c.Command == Command.PickUp && c.Id == stock.UID);
        if (app.Perform(pickup ?? new("", Command.PickUp, stock.UID)) || pickup != null ||
            field.Items.IndexOf(stock) < 0 || hero.GetDebt(seller.Name) != 0 || hero.Money != coins || app.Turn != 0)
            throw new Exception($"Free shop pickup of {stock.Entry.Sign}, debt {hero.GetDebt(seller.Name)}, coins {hero.Money}");
        Console.WriteLine("OK  Shop stock cannot be picked up for free");
    }
}
