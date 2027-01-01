using System;
using System.IO;
using NWR.Game;
using ZRLib.Core;

namespace NWR.Harness
{
    public enum GameLanguage { English, Russian }

    public static class HarnessBootstrap
    {
        public static string RepoRoot { get; private set; }
        public static string LogPath { get; private set; }

        public static NWGameSpace Init(string repoRoot, GameLanguage language = GameLanguage.English)
        {
            RepoRoot = Path.GetFullPath(repoRoot);

            LogPath = Path.Combine(RepoRoot, "harness.log");
            if (File.Exists(LogPath)) {
                File.Delete(LogPath);
            }
            Logger.LogInit(LogPath);

            var locale = new Locale();
            NWResourceManager.Load();

            string name = language == GameLanguage.Russian ? "Русский" : "English";
            var record = locale.GetLang(locale.FindLang(name));
            if (record == null) throw new InvalidOperationException("Missing language: " + name);
            GlobalVars.nwrHost = new HeadlessHost(NWResourceManager.GetAppPath(), record.Prefix);
            GlobalVars.DisableGameplayOverrides();

            NWGameSpace game = new NWGameSpace(null);
            if (GlobalVars.nwrGame == null || GlobalVars.nwrGame.LayersCount == 0) {
                throw new InvalidOperationException("NWGameSpace failed to initialize (see harness.log)");
            }
            // The locale applies translations to the database owned by this game.
            if (!locale.SetLang(name)) {
                throw new InvalidOperationException("Failed to initialize language: " + name);
            }
            return game;
        }
    }
}
