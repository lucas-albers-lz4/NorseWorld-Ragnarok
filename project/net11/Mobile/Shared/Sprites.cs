namespace NWR.Mobile;

// Read only the 32x30 TGA formats shipped with the classic game.
// The desktop loader uses white as the transparency key.
internal static class Sprites
{
    public const int Width = 32, Height = 30;
    static readonly Dictionary<string, Lazy<int[]>> Images = typeof(Sprites).Assembly
        .GetManifestResourceNames().Where(k => k.StartsWith("art/"))
        .ToDictionary(k => k[4..], k => new Lazy<int[]>(() => Decode(k)), StringComparer.OrdinalIgnoreCase);

    public static int[]? Get(string key) => Images.GetValueOrDefault(key)?.Value;

    // Keep the original for portraits. Fit only the opaque artwork into the
    // lower part of a map cell to leave landmarks such as peaks visible.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<int[], int[]> MapSprites = new();

    public static int[]? Occupant(string name)
    {
        var original = Get("creatures/" + name);
        return original == null ? null : MapSprites.GetValue(original, FitOccupant);
    }

    static int[] FitOccupant(int[] original)
    {
        int left = Width, right = -1, top = Height, bottom = -1;
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++) {
            if (original[y * Width + x] == 0) continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
        }
        if (right < left) return original;

        int w = right - left + 1, h = bottom - top + 1;
        double scale = Math.Min(1, Math.Min(24.0 / w, 21.0 / h));
        int dw = Math.Max(1, (int)Math.Round(w * scale));
        int dh = Math.Max(1, (int)Math.Round(h * scale));
        int dx = (Width - dw) / 2, dy = 8 + (21 - dh) / 2;
        var result = new int[Width * Height];
        // Sample pixel centers. No interpolation or blending with hidden layers.
        for (int y = 0; y < dh; y++)
        for (int x = 0; x < dw; x++) {
            int sx = left + (2 * x + 1) * w / (2 * dw);
            int sy = top + (2 * y + 1) * h / (2 * dh);
            result[(dy + y) * Width + dx + x] = original[sy * Width + sx];
        }
        // Downsampling can drop the original one-pixel ink around a wing
        // or limb. Restore that edge to separate similar creature and terrain colors.
        if (scale < 1) {
            var inked = (int[])result.Clone();
            for (int i = Width; i < result.Length - Width; i++)
                if (result[i] == 0 && (result[i - 1] != 0 || result[i + 1] != 0 ||
                    result[i - Width] != 0 || result[i + Width] != 0))
                    inked[i] = unchecked((int)0xff000000);
            return inked;
        }
        return result;
    }

    static int[] Decode(string key)
    {
        using var input = new BinaryReader(typeof(Sprites).Assembly.GetManifestResourceStream(key)!);
        var header = input.ReadBytes(18);
        int type = header[2], depth = header[16];
        bool indexed = type is 1 or 9;
        if (type is not (1 or 2 or 9 or 10) || BitConverter.ToUInt16(header, 12) != Width ||
            BitConverter.ToUInt16(header, 14) != Height || header[0] != 0 ||
            (indexed ? depth != 8 || header[7] != 24 : depth is not (24 or 32)))
            throw new InvalidDataException(key);

        int ReadColor()
        {
            int b = input.ReadByte(), g = input.ReadByte(), r = input.ReadByte();
            if (depth == 32 && input.ReadByte() == 0) return 0;
            return (r & g & b) == 255 ? 0 : unchecked((int)0xff000000) | r << 16 | g << 8 | b;
        }

        var palette = new int[BitConverter.ToUInt16(header, 5)];
        for (int i = 0; i < palette.Length; i++) palette[i] = ReadColor();
        var pixels = new int[Width * Height];
        int offset = 0;
        while (offset < pixels.Length) {
            int packet = type >= 9 ? input.ReadByte() : 0;
            int count = (packet & 127) + 1, color = 0;
            if (offset + count > pixels.Length) throw new InvalidDataException(key);
            for (int i = 0; i < count; i++, offset++) {
                if (i == 0 || packet < 128)
                    color = indexed ? palette[input.ReadByte()] : ReadColor();
                int y = offset / Width;
                if ((header[17] & 32) == 0) y = Height - 1 - y;
                pixels[y * Width + offset % Width] = color;
            }
        }
        return pixels;
    }
}
