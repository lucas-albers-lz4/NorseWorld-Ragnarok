using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record ShipAim(Item Ship, NWField Field, int X, int Y, int Turn)
        : Choice(L("Launch ship", "Спустить корабль на воду"), Command.AimShip, Ship.UID);

    sealed record Launch(ShipAim Aim, int Index, string Label)
        : Choice(Label, Command.LaunchShip, Aim.Id, Index);

    ShipAim? pendingLaunch;

    bool ActiveShip(Item item) => game.Player.Sail && item.CLSID == GlobalVars.iid_Skidbladnir &&
        game.Player.FindItem("Skidbladnir") == item;

    ShipAim? ShipOption(Item item)
    {
        var p = game.Player;
        if (item.CLSID != GlobalVars.iid_Skidbladnir || !Ready || ChoosingLanding || p.Sail ||
            p.RestrictedForm || item.Owner != p || item.Count <= 0 || p.FindItem("Skidbladnir") != item) return null;
        return new(item, p.CurrentField, p.PosX, p.PosY, Turn);
    }

    Panel AimShip(Choice choice)
    {
        if (choice is not ShipAim aim || ShipOption(aim.Ship) is not { } current || aim != current)
            return new(L("Inventory", "Вещи"), L("You cannot launch this ship now.", "Сейчас нельзя спустить этот корабль на воду."));

        pendingLaunch = current;
        var directions = new List<Choice>();
        for (int i = 0; i < Moves.Length; i++)
            if (i != 4) directions.Add(new Launch(current, i, DirectionLabels[i] + "  " + DirectionNames[i]));
        return new(ItemName(aim.Ship), L("Choose a direction to launch onto adjacent water.",
                "Выберите направление к соседней клетке с водой."), directions.ToArray());
    }

    bool LaunchShip(Choice choice)
    {
        if (choice is not Launch launch || !ReferenceEquals(launch.Aim, pendingLaunch) ||
            launch.Aim != ShipOption(launch.Aim.Ship) || launch.Id != launch.Aim.Id ||
            launch.Target != launch.Index) return false;
        pendingLaunch = null;

        // Using the ship costs a turn even on dry land. Supply the engine's
        // direction parameter only once the player has committed to a launch.
        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Direction, Moves[launch.Index]);
        game.DoPlayerAction(CreatureAction.caItemUse, launch.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
