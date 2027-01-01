using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using ZRLib.Map;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    const int W = Sprites.Width, H = Sprites.Height;
    public const int Width = 11 * W, Height = 9 * H;
    public int Columns { get; private set; } = 11;
    public int Rows { get; private set; } = 9;
    public int PixelWidth => Columns * W;
    public int PixelHeight => Rows * H;
    int[] frame = new int[Width * Height];

    public void Resize(int columns, int rows)
    {
        columns = Math.Clamp(columns | 1, 7, 61);
        rows = Math.Clamp(rows | 1, 5, 39);
        if (columns == Columns && rows == Rows) return;
        Columns = columns;
        Rows = rows;
        frame = new int[PixelWidth * PixelHeight];
    }

    public static byte[] Portrait(int id)
    {
        var sprite = Sprites.Get("creatures/" + StaticData.dbSysCreatures[id].Sign);
        return System.Runtime.InteropServices.MemoryMarshal.AsBytes(sprite.AsSpan()).ToArray();
    }

    // A single opaque ARGB frame shared by Canvas and Android Bitmap.
    public int[] Render()
    {
        Array.Fill(frame, unchecked((int)0xff0c171a));
        var player = game.Player;
        var field = player.CurrentField;
        int left = player.PosX - Columns / 2, top = player.PosY - Rows / 2;
        bool detect = player.Effects.FindEffectByID(EffectID.eid_DetectItems) != null;
        for (int row = 0; row < Rows; row++) {
            for (int col = 0; col < Columns; col++) {
                int x = left + col, y = top + row;
                if (!field.IsValid(x, y)) continue;
                var tile = (NWTile)field.GetTile(x, y);
                int origin = row * H * PixelWidth + col * W;
                bool seen = tile.HasState(BaseTile.TS_SEEN);
                if (tile.HasState(BaseTile.TS_VISITED) || seen) {
                    bool painted = Tile(origin, tile.Background);
                    Tile(origin, tile.BackgroundExt);
                    if (tile.FogID != 0) {
                        if (!Tile(origin, tile.FogExtID)) Tile(origin, tile.FogID);
                    } else {
                        if (tile.Foreground != 0 && (!field.IsTrap(x, y) || tile.Trap_Discovered)) {
                            int fg = tile.Foreground;
                            if (!seen && tile.ForeBase is >= PlaceID.pid_DoorN_Closed and <= PlaceID.pid_DoorE_Closed)
                                fg -= PlaceID.pid_DoorN_Closed - PlaceID.pid_DoorN;
                            painted = Tile(origin, fg);
                            Tile(origin, tile.ForegroundExt);
                        }
                        Tile(origin, tile.FogExtID);
                        if (!painted && !player.CanMove(field, x, y)) Mark(origin, 0xffd78d72);
                    }
                    // A faint grid makes a single step legible on solid grass.
                    for (int i = 0; i < W; i++) GridPixel(origin + i);
                    for (int i = 1; i < H; i++) GridPixel(origin + i * PixelWidth);
                    if (!seen) Shade(origin, Math.Clamp((int)game.GetTileBrightness(field, tile, false), 95, 160));
                }
                if (seen || detect) {
                    for (int i = 0; i < field.Items.Count; i++) {
                        var item = field.Items[i];
                        if (item.PosX == x && item.PosY == y)
                            Blit(origin, Sprites.Get("items/" + item.Entry.ImageName) ?? Sprites.Get("items/Unknown"));
                    }
                }
                if (!Dead && x == player.PosX && y == player.PosY) {
                    Blit(origin, Sprites.Occupant(player.Entry.Gfx) ?? Sprites.Occupant("Viking"));
                    Mark(origin, 0xffffd16a);
                } else if (field.FindCreature(x, y) is NWCreature c && c != player && game.IsCreatureVisible(c, tile)) {
                    if (!Blit(origin, Sprites.Occupant(c.Entry.Gfx))) Mark(origin, 0xff92efff);
                }
            }
        }
        PaintAim();
        return frame;
    }

    bool Tile(int origin, int id)
    {
        int kind = id & 255, variant = id >> 8;
        if (kind is < PlaceID.pid_First or > PlaceID.pid_Last) return false;
        string key = "tileset/" + StaticData.dbPlaces[kind].ImageName;
        return Blit(origin, (variant == 0 ? null : Sprites.Get(key + "_" + variant)) ?? Sprites.Get(key));
    }

    bool Blit(int origin, int[]? sprite)
    {
        if (sprite == null) return false;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) {
                int pixel = sprite[y * W + x];
                if (pixel != 0) frame[origin + y * PixelWidth + x] = pixel;
            }
        return true;
    }

    void GridPixel(int index)
    {
        int pixel = frame[index];
        frame[index] = pixel - ((pixel >> 2) & 0x3f3f3f);
    }

    void Shade(int origin, int light)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) {
                ref int pixel = ref frame[origin + y * PixelWidth + x];
                int rb = ((pixel & 0xff00ff) * light >> 8) & 0xff00ff;
                int g = ((pixel & 0xff00) * light >> 8) & 0xff00;
                pixel = unchecked((int)0xff000000) | rb | g;
            }
    }

    void Mark(int origin, uint color)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) {
                int dx = Math.Min(x, W - 1 - x), dy = Math.Min(y, H - 1 - y);
                if (Math.Min(dx, dy) < 2 && Math.Max(dx, dy) < 8)
                    frame[origin + y * PixelWidth + x] = (int)color;
            }
    }
}
