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
