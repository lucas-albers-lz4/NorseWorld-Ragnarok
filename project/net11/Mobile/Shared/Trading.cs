using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    Building? CurrentShop()
    {
        var p = game.Player;
        var building = p.CurrentField.FindBuilding(p.PosX, p.PosY);
        return building?.Holder is NWCreature { IsTrader: true, State: CreatureState.Alive } ? building : null;
    }

    // Refresh can replace a ware in place. Trading itself takes no turn, so
    // the turn and item UID alone cannot establish that a quote is current.
    sealed record Offer(string Label, Command Command, Building Shop, NWCreature Trader,
        int Turn, int Purse, int Till, int Debt, Item? Item, int Type, int Count, int Price)
        : Choice(Label, Command, Item?.UID ?? 0);

    Offer Quote(Building shop, Command action, Item? item = null)
    {
        var p = game.Player;
        var trader = (NWCreature)shop.Holder;
        int debt = p.GetDebt(trader.Name);
        int price = item == null ? Math.Min(p.Money, debt) : action == Command.Buy
            ? item.GetTradePrice(p, trader) : item.GetTradePrice(trader, p);
        string label = item == null ? $"Pay {price} gold" : action == Command.Buy
            ? $"Buy on credit · {price} gold · {ItemName(item)}" : $"Sell for {price} gold";
        return new(label, action, shop, trader, Turn, p.Money, trader.Money, debt,
            item, item?.CLSID ?? 0, item?.Count ?? 0, price);
    }

    bool CanOffer(Item item) => item.Ware && !(item.Equipment && item.InUse) &&
        !(game.Player.Sail && game.Player.FindItem("Skidbladnir") == item);

    Panel ShopPanel(Building shop)
    {
        var p = game.Player;
        var trader = (NWCreature)shop.Holder;
        int debt = p.GetDebt(trader.Name);
        var options = new List<Choice>();
        if (debt > 0 && p.Money > 0) options.Add(Quote(shop, Command.Pay));
        var floor = p.CurrentField.Items;
        for (int i = 0; i < floor.Count; i++) {
            var item = floor[i];
            if (!shop.Area.Contains(item.PosX, item.PosY)) continue;
            // Like desktop Inventory, identify stock before pricing it.
            item.Identified = true;
            if (!p.RestrictedForm) options.Add(Quote(shop, Command.Buy, item));
        }
        return new($"Shop · {trader.Name}", $"{p.Money} gold · Debt {debt}\n" +
            "Pay here to reopen the doors. Sell items from Inventory.", options.ToArray());
    }

    bool Trade(Choice choice)
    {
        if (choice is not Offer offer || CurrentShop() is not Building shop ||
            offer.Shop != shop || shop.Holder != offer.Trader) return false;
        var p = game.Player;
        var trader = offer.Trader;
        var item = offer.Item;
        switch (offer.Command) {
            case Command.Buy:
                if (item == null || p.CurrentField.Items.IndexOf(item) < 0 ||
                    !shop.Area.Contains(item.PosX, item.PosY) || offer != Quote(shop, Command.Buy, item) ||
                    p.InWater || !p.CanTake(item, true) || !p.CanBuy(item, trader)) return false;
                p.Buy(item, trader, true);
                break;
            case Command.Sell:
                if (item == null || p.Items.IndexOf(item) < 0 || !CanOffer(item) ||
                    offer != Quote(shop, Command.Sell, item) || !trader.CanBuy(item, p)) return false;
                trader.Buy(item, p, true);
                break;
            case Command.Pay:
                if (item != null || offer != Quote(shop, Command.Pay) || offer.Price <= 0) return false;
                p.PayDebt(trader);
                break;
            default: return false;
        }
        int debt = p.GetDebt(trader.Name);
        shop.SwitchDoors(debt > 0 ? DoorState.Closed : DoorState.Opened);
        MovementFeedback = $"{p.Money} gold · Debt {debt}";
        return true;
    }
}
