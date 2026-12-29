using System;
using System.IO;
using NWR.Game;

namespace NWR.Tests.Integration
{
    public static class HarnessBootstrap
    {
        public static string RepoRoot { get; private set; }
        public static string LogPath { get; private set; }

        public static NWGameSpace Init(string repoRoot)
        {
            RepoRoot = Path.GetFullPath(repoRoot);
            LogPath = Path.Combine(RepoRoot, "harness.log");
            if (File.Exists(LogPath)) {
                File.Delete(LogPath);
            }
            try {
                NWGameSpace game = TestHost.CreateGameSpace(LogPath);
                if (game.LayersCount == 0) {
                    throw new InvalidOperationException("NWGameSpace failed to initialize");
                }
                return game;
            } catch {
                // The next fixture clears harness.log. Keep the original startup
                // diagnostics next to the failing stack in the runner output.
                if (File.Exists(LogPath)) {
                    Console.Error.WriteLine(File.ReadAllText(LogPath));
                }
                throw;
            }
        }
    }
}
