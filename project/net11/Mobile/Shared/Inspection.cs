using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    Panel InspectMap()
    {
        var choices = new List<Choice>();
        for (int row = 0; row < Rows; row++)
            for (int col = 0; col < Columns; col++) {
                var label = (col, row) == (Columns / 2, Rows / 2) ? L("Your tile", "Ваша клетка") : Occupant(col, row);
                if (label != null)
                    choices.Add(new(label, Command.Inspect, col, row));
            }
        return new(L("Inspect terrain", "Осмотреть местность"),
            L("Hold any map tile or choose a visible creature.",
                "Удерживайте клетку карты или выберите видимое существо."), choices.ToArray());
    }

    string? Occupant(int col, int row)
    {
        var p = game.Player;
        var field = p.CurrentField;
        int x = p.PosX + col - Columns / 2, y = p.PosY + row - Rows / 2;
        if (!field.IsValid(x, y)) return null;
        if (x == p.PosX && y == p.PosY) return p.Name;
        return field.FindCreature(x, y) is NWCreature c && game.IsCreatureVisible(c, field.GetTile(x, y))
            ? LocationLabel(c) : null;
    }

    Panel Inspect(int col, int row)
    {
        var p = game.Player;
        var field = p.CurrentField;
        int x = p.PosX + col - Columns / 2, y = p.PosY + row - Rows / 2;
        if ((uint)col >= Columns || (uint)row >= Rows || !field.IsValid(x, y))
            return new(L("Terrain", "Местность"), L("Outside the map.", "За пределами карты."));
        var tile = (NWTile)field.GetTile(x, y);
        var lines = new List<string>();
        if (Occupant(col, row) is string name) lines.Add(name);
        // GetPlaceName also describes concealed traps and gate destinations.
        // Only name the layers that the renderer shows in direct sight.
        if (!tile.HasState(BaseTile.TS_SEEN)) lines.Add(L("Terrain out of sight.", "Местность вне поля зрения."));
        else if (tile.FogID != 0) lines.Add(L("Terrain obscured by fog.", "Местность скрыта туманом."));
        else {
            void Layer(int id)
            {
                if (id >= PlaceID.pid_First && id <= PlaceID.pid_Last)
                    lines.Add(BaseLocale.GetStr(StaticData.dbPlaces[id].NameRS));
            }
            if (!field.IsTrap(x, y) || tile.Trap_Discovered) Layer(tile.ForeBase);
            Layer(tile.BackBase);
        }
        return new($"{L("Terrain", "Местность")} · {x}, {y}", string.Join("\n", lines));
    }
}
