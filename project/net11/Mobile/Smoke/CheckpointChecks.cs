using System.IO.Compression;
using NWR.Mobile;

internal static class CheckpointChecks
{
    public static void Run(string root, byte[] original)
    {
        // Keep the ZIP, terrain and player valid. The engine used to swallow
        // journal errors, so even a successful render could lose the journal.
        foreach (int change in new[] { -1, 1, 0 }) {
            using var bytes = new MemoryStream();
            bytes.Write(original);
            bytes.Position = 0;
            using (var zip = new ZipArchive(bytes, ZipArchiveMode.Update)) {
                using var journal = zip.GetEntry("rgame_9.rgj")!.Open();
                if (change == 0) journal.WriteByte(0);
                else journal.SetLength(journal.Length + change);
            }
            try {
                using var corrupt = new Midgard(root, bytes.ToArray());
                corrupt.Render();
                throw new Exception("Corrupt journal accepted " + change);
            } catch (IOException) { }
              catch (InvalidDataException) { }
        }
        using var recovered = new Midgard(root, original);
        if (recovered.Turn != 2 || recovered.Position != "32, 11") throw new Exception("Retry failed");
        Console.WriteLine("OK  Invalid journals rejected and intact checkpoint restored");
    }
}
