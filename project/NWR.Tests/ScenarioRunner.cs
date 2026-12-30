using System;
using System.Collections.Generic;
using System.IO;
using NWR.Game;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests
{
    public static class ScenarioRunner
    {
        private delegate void Scenario(string repoRoot);

        private static readonly Dictionary<string, Scenario> Scenarios = new Dictionary<string, Scenario>(StringComparer.OrdinalIgnoreCase) {
            { "bootstrap-check", BootstrapCheck },
            { "save-load-roundtrip", SaveLoadScenarios.SaveLoadRoundtrip },
            { "save-overwrite", SaveLoadScenarios.SaveOverwrite },
            { "save-erase", SaveLoadScenarios.SaveErase },
            { "player-metadata", SaveLoadScenarios.PlayerMetadata },
            { "player-load-trailing-fail", SaveLoadScenarios.PlayerLoadTrailingFail },
            { "container-roundtrip", GameplayScenarios.ContainerRoundtrip },
            { "effect-persist", GameplayScenarios.EffectPersist },
            { "wait-turns", GameplayScenarios.WaitTurns },
            { "item-use-potion", GameplayScenarios.ItemUsePotion },
            { "effect-apply-prowling", DslScenarios.EffectApplyProwling },
            { "dsl-json-fixtures", DslScenarios.RunJsonFixtures },
            { "teleport-trap", GameplayScenarios.TeleportTrap },
            { "item-catalog", CatalogScenarios.ItemCatalog },
            { "creature-catalog", CatalogScenarios.CreatureCatalog },
            { "effect-catalog", CatalogScenarios.EffectCatalog },
            { "single-op-smoke", SingleOpScenarios.SingleOpSmoke },
            { "ab-diff", DifferentialScenarios.AbDiff },
            { "edge-cases", EdgeCaseScenarios.EdgeCaseSmoke },
            { "sequence-fuzz", FuzzScenarios.SequenceFuzz },
            { "oldman-demonbane", DialogScenarios.OldmanDemonBane },
            { "village-combat", GameplayScenarios.VillageCombat },
            { "build-fixture", FixtureBuilder.BuildSlot8Fixture },
            { "build-container-fixture", FixtureBuilder.BuildContainerFixture },
            { "build-effects-fixture", FixtureBuilder.BuildEffectsFixture },
        };

        public static int Run(string[] args)
        {
            string repoRoot = ResolveRepoRoot(args);
            if (args.Length == 3 && args[0] == "runtime-save") {
                RuntimeSave.Run(repoRoot, args[1], args[2]);
                return 0;
            }
            if (args.Length == 1 && args[0] == "prepare-shops") {
                ShopScenarios.Prepare(repoRoot);
                return 0;
            }
            if (args.Length == 1 && args[0] == "verify-shops") {
                ShopScenarios.Verify(repoRoot);
                return 0;
            }
            if (args.Length == 2 && (args[0] == "forest-route" || args[0] == "shop-forest-route")) {
                TravelTests.ForestRoute(args[1], 0, requireXP: false, shop: args[0] == "shop-forest-route");
                return 0;
            }
            if (args.Length == 2 && args[0] == "prepare-mana") {
                StarterActions.PrepareMana(repoRoot, int.Parse(args[1]));
                return 0;
            }
            if (args.Length == 2 && (args[0] == "scout-caves" || args[0] == "scout-temple" ||
                                     args[0] == "scout-odin" || args[0] == "discover-odin" ||
                                     args[0] == "scout-odin-no-wish" || args[0] == "river-odin-no-wish" ||
                                     args[0] == "discover-odin-no-wish")) {
                try {
                    TravelTests.ScoutCaves(args[1], args[0]);
                    return 0;
                } catch (Exception ex) {
                    Console.WriteLine("FAIL " + args[0] + " " + args[1] + ": " + ex);
                    return 1;
                }
            }
            if (args.Length == 2 && args[0] == "starter-action") {
                StarterActions.Run(repoRoot, args[1]);
                return 0;
            }
            if (args.Length == 1 && args[0] == "prepare-oldman") {
                DialogScenarios.PrepareOldmanVisit(repoRoot);
                return 0;
            }
            if (args.Length == 1 && args[0] == "prepare-temple") {
                DialogScenarios.PrepareTempleVisit(repoRoot);
                return 0;
            }
            if (args.Length == 1 && args[0] == "verify-temple") {
                DialogScenarios.VerifyTempleChoices(repoRoot);
                return 0;
            }
            // Read-only inspection for the SDL driver. Never run against --all's scratch saves.
            if (args.Length > 0 && (args[0] == "inspect-player" || args[0] == "inspect-start")) {
                int slot;
                if (args.Length != 2 || !int.TryParse(args[1], out slot) || slot < 0 || slot > 9) {
                    Console.Error.WriteLine("Usage: dotnet NWR.Tests.dll inspect-player|inspect-start SLOT");
                    return 1;
                }
                var game = HarnessBootstrap.Init(repoRoot);
                bool includeMap = args[0] == "inspect-start";
                if (includeMap) game.LoadGame(slot);
                else NWGameSpace.LoadPlayer(slot, game.Player);
                Console.WriteLine(PlayerSnapshot.Describe(game.Player, includeMap));
                return 0;
            }
            bool runAll = false;
            var names = new List<string>();

            for (int i = 0; i < args.Length; i++) {
                if (args[i] == "--all") {
                    runAll = true;
                } else if (args[i] == "--repo" && i + 1 < args.Length) {
                    repoRoot = args[++i];
                } else if (!args[i].StartsWith("-")) {
                    names.Add(args[i]);
                }
            }

            if (runAll) {
                names.Clear();
                names.AddRange(Scenarios.Keys);
                names.Remove("build-fixture");
                names.Remove("build-container-fixture");
                names.Remove("build-effects-fixture");
                names.Remove("item-catalog");
                names.Remove("creature-catalog");
                names.Remove("effect-catalog");
                string javaJar = Path.Combine(repoRoot, "nwr-dist-v0.11.0-win", "Ragnarok.jar");
                if (!File.Exists(javaJar)) {
                    names.Remove("ab-diff");
                    Console.WriteLine("skip ab-diff (no Java dist; ./dev_info/fetch-java-dist.sh)");
                }
                // single-op-smoke included in --all (catalog-driven regression)
            }

            if (names.Count == 0) {
                return -1;
            }

            int failures = 0;
            foreach (string name in names) {
                Scenario scenario;
                if (!Scenarios.TryGetValue(name, out scenario)) {
                    Console.WriteLine("Unknown scenario: " + name);
                    failures++;
                    continue;
                }
                try {
                    scenario(repoRoot);
                    Console.WriteLine("OK  " + name);
                } catch (Exception ex) {
                    Console.WriteLine("FAIL " + name + ": " + ex.Message);
                    failures++;
                }
            }
            return failures;
        }

        private static void BootstrapCheck(string repoRoot)
        {
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            Console.WriteLine("layers=" + game.LayersCount);
        }

        private static string ResolveRepoRoot(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++) {
                if (args[i] == "--repo") {
                    return Path.GetFullPath(args[i + 1]);
                }
            }
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6; i++) {
                if (File.Exists(Path.Combine(dir, "play-cs.sh"))) {
                    return dir;
                }
                dir = Path.GetFullPath(Path.Combine(dir, ".."));
            }
            return Directory.GetCurrentDirectory();
        }
    }
}
