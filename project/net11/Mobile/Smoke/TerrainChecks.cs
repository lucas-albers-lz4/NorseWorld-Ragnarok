using NWR.Effects;
using NWR.Items;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Universe;
using ZRLib.Map;

internal static class TerrainChecks
{
    const int W = Sprites.Width, H = Sprites.Height;

    static int[] Tile(int[] frame, int col, int row)
    {
        var result = new int[W * H];
        for (int y = 0; y < H; y++)
            Array.Copy(frame, (row * H + y) * Midgard.Width + col * W, result, y * W, W);
        return result;
    }

    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
        field.Items.Clear();
        field.Creatures.Clear();
        field.FillBackground(PlaceID.pid_Grass);
        field.FillForeground(PlaceID.pid_Undefined);
        field.GetTile(10, 9).Foreground = field.GetTile(9, 9).Foreground = PlaceID.pid_Mountain;
        field.Normalize();
        field.AddCreature(10, 9, game.FindDataEntry("Halcyon").GUID);
        game.Player.TransferTo(field.Layer.EntryID, 4, 4, 10, 10, StaticData.MapArea, true, false);

        // The same disposable checkpoint feeds both end-to-end clients.
        var bytes = app.Checkpoint();
        app.Restore(bytes);
        field = game.Player.CurrentField;
        var north = (NWTile)field.GetTile(10, 9);
        var bird = north.CreaturePtr;
        if (bird?.Entry.Sign != "Halcyon" || !game.IsCreatureVisible(bird, north) ||
            field.FindCreature(9, 9) != null || app.Position != "10, 10")
            throw new Exception("Missing Halcyon or empty control after reload");
        var mountain = Tile(app.Render(), 4, 3);
        north.CreaturePtr = null;
        var ground = Tile(app.Render(), 5, 3);
        north.CreaturePtr = bird;
        if (!ground.SequenceEqual(mountain)) throw new Exception("Mountain control differs after reload");
        if (Environment.GetEnvironmentVariable("MIDGARD_TERRAIN_FIXTURE") is string path) File.WriteAllBytes(path, bytes);

        var pairs = new List<(int[] Bare, int[] Occupied)>();
        void Compare(string name, int[] bare, int[] occupied, bool native)
        {
            var original = Sprites.Get("creatures/" + name) ?? throw new InvalidDataException(name);
            var fitted = Sprites.Occupant(name)!;
            if (native && !original.Where(c => c != 0).SequenceEqual(fitted.Where(c => c != 0)))
                throw new Exception("Unnecessary resizing of " + name);
            int changed = 0;
            for (int i = 0; i < bare.Length; i++) {
                if (occupied[i] == bare[i]) continue;
                if (i % W is < 3 or > 28 || i / W < 7 ||
                    (occupied[i] != unchecked((int)0xff000000) && !original.Contains(occupied[i])))
                    throw new Exception($"Unexpected {name} pixel at {i % W}, {i / W}");
                changed++;
            }
            if (changed < 20) throw new Exception($"Missing {name} from scene");
            pairs.Add((bare, occupied));
        }

        int[] North() => Tile(app.Render(), 5, 3);
        var peak = North();
        Compare("Halcyon", mountain, peak, false);
        int snow = peak.Take(8 * W).Count(p => ((p >> 16) & 255) >= 190 && ((p >> 8) & 255) >= 190 && (p & 255) >= 190);
        if (snow < 8) throw new Exception($"Too few snowcap pixels ({snow})");

        void Scene(int x, int y, string sign, ushort background, ushort foreground, bool native)
        {
            var tile = (NWTile)field.GetTile(x, y);
            tile.Background = background;
            tile.Foreground = foreground;
            tile.BackgroundExt = tile.ForegroundExt = 0;
            tile.IncludeState(BaseTile.TS_SEEN);
            var bare = Tile(app.Render(), x - 5, y - 6);
            field.AddCreature(x, y, game.FindDataEntry(sign).GUID);
            Compare(sign, bare, Tile(app.Render(), x - 5, y - 6), native);
        }
        Scene(9, 10, "Bear", PlaceID.pid_Grass, 0, true);
        Scene(11, 10, "HillGiant", PlaceID.pid_Floor, 0, false);
        Scene(10, 11, "BrownBat", PlaceID.pid_Water, 0, true);
        Scene(11, 11, "Wizard", PlaceID.pid_Floor, PlaceID.pid_DoorN, false);

        var player = Tile(app.Render(), 5, 4);
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++) {
            int dx = Math.Min(x, W - 1 - x), dy = Math.Min(y, H - 1 - y);
            if (Math.Min(dx, dy) < 2 && Math.Max(dx, dy) < 8 && player[y * W + x] != unchecked((int)0xffffd16a))
                throw new Exception("Missing player marker");
        }

        north.ForegroundExt = north.Foreground = 0;
        var plain = North();
        north.Foreground = PlaceID.pid_PitTrap;
        north.Trap_Discovered = false;
        if (!plain.SequenceEqual(North())) throw new Exception("Hidden trap revealed");
        north.Trap_Discovered = true;
        if (plain.SequenceEqual(North())) throw new Exception("Discovered trap invisible");

        north.FogID = PlaceID.pid_Fog;
        var fog = North();
        north.Foreground = PlaceID.pid_Mountain;
        if (!fog.SequenceEqual(North()) || fog.SequenceEqual(peak)) throw new Exception("Fog reveals terrain");
        north.FogID = 0;
        north.ExcludeState(BaseTile.TS_SEEN);
        north.ExcludeState(BaseTile.TS_VISITED);
        var unknown = North();
        if (unknown.Distinct().Count() != 1) throw new Exception("Unexplored tile visible");
        game.Player.AddEffect(EffectID.eid_SoulSeeking, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
        var sensed = North();
        north.Foreground = 0;
        if (!sensed.SequenceEqual(North()) || sensed.SequenceEqual(unknown)) throw new Exception("Soul Seeking reveals terrain or misses bird");

        if (Environment.GetEnvironmentVariable("MIDGARD_TERRAIN_GALLERY") is string gallery) {
            using var output = File.Create(gallery);
            output.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{pairs.Count * W} {2 * H}\n255\n"));
            foreach (bool occupied in new[] { false, true })
            for (int y = 0; y < H; y++)
            foreach (var pair in pairs)
            for (int x = 0; x < W; x++) {
                int pixel = (occupied ? pair.Occupied : pair.Bare)[y * W + x];
                output.WriteByte((byte)(pixel >> 16));
                output.WriteByte((byte)(pixel >> 8));
                output.WriteByte((byte)pixel);
            }
        }
        Console.WriteLine($"OK  Occupied terrain, {snow} snowcap pixels, fog, traps, Soul Seeking and player marker");
    }
}
