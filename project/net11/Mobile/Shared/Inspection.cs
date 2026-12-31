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
        for (int row = 0; row < 9; row++)
            for (int col = 0; col < 11; col++) {
                var label = (col, row) == (5, 4) ? "Your tile" : Occupant(col, row);
                if (label != null)
                    choices.Add(new(label, Command.Inspect, col, row));
            }
        return new("Inspect terrain", "Tap any map tile or choose a visible creature.", choices.ToArray());
    }

    string? Occupant(int col, int row)
    {
        var p = game.Player;
        var field = p.CurrentField;
        int x = p.PosX + col - 5, y = p.PosY + row - 4;
        if (!field.IsValid(x, y)) return null;
        if (x == p.PosX && y == p.PosY) return p.Name;
        return field.FindCreature(x, y) is NWCreature c && game.IsCreatureVisible(c, field.GetTile(x, y))
            ? LocationLabel(c) : null;
    }

    Panel Inspect(int col, int row)
    {
        var p = game.Player;
        var field = p.CurrentField;
        int x = p.PosX + col - 5, y = p.PosY + row - 4;
        if ((uint)col >= 11 || (uint)row >= 9 || !field.IsValid(x, y))
            return new("Terrain", "Outside the map.");
        var tile = (NWTile)field.GetTile(x, y);
        var lines = new List<string>();
        if (Occupant(col, row) is string name) lines.Add(name);
        // GetPlaceName also describes concealed traps and gate destinations.
        // Only name the layers that the renderer shows in direct sight.
        if (!tile.HasState(BaseTile.TS_SEEN)) lines.Add("Terrain out of sight.");
        else if (tile.FogID != 0) lines.Add("Terrain obscured by fog.");
        else {
            void Layer(int id)
            {
                if (id >= PlaceID.pid_First && id <= PlaceID.pid_Last)
                    lines.Add(BaseLocale.GetStr(StaticData.dbPlaces[id].NameRS));
            }
            if (!field.IsTrap(x, y) || tile.Trap_Discovered) Layer(tile.ForeBase);
            Layer(tile.BackBase);
        }
        return new($"Terrain · {x}, {y}", string.Join("\n", lines));
    }
}
