using System;
using System.IO;
using BSLib;
using NUnit.Framework;
using NWR.Game;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Fuzz
{
    [TestFixture]
    public class SequenceFuzzTests
    {
        [Test]
        public void EngineSeedControlsDrawsAndRestoresOuterStream()
        {
            var expected = new Random(15);
            using (new SeededEngine(15)) {
                Assert.AreEqual(expected.Next(100000), RandomHelper.GetRandom(100000));
                using (new SeededEngine(69)) {
                    Assert.AreEqual(new Random(69).Next(100000), RandomHelper.GetRandom(100000));
                }
                Assert.AreEqual(expected.Next(100000), RandomHelper.GetRandom(100000));
            }
        }

        [Test]
        public void RandomLandingUsesTheCurrentEngineStream()
        {
            string root = FindRepoRoot();
            var game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            var field = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
            ExtPoint expected;
            int next;
            using (new SeededEngine(59)) {
                expected = game.Player.SearchRndLocation(field, field.AreaRect);
                next = RandomHelper.GetRandom(1000000);
            }
            using (new SeededEngine(59)) {
                game.Player.TransferTo(GlobalVars.Layer_Asgard, 1, 0, -1, -1, field.AreaRect, true, false);
                Assert.AreEqual(expected, game.Player.Location);
                Assert.AreEqual(next, RandomHelper.GetRandom(1000000));
            }
        }

        [Test]
        public void SequenceFuzz_DefaultSeed_Completes()
        {
            // Full N=1000 is in --all via sequence-fuzz; unit smoke uses smaller N.
            string[] keys = { "NWR_FUZZ_N", "NWR_FUZZ_SEED", "NWR_FUZZ_REPLAY_SEED",
                "NWR_FUZZ_MIN_STEPS", "NWR_FUZZ_MAX_STEPS" };
            string[] saved = Array.ConvertAll(keys, Environment.GetEnvironmentVariable);
            try {
                foreach (string key in keys) {
                    Environment.SetEnvironmentVariable(key, null);
                }
                Environment.SetEnvironmentVariable("NWR_FUZZ_N", "50");
                FuzzScenarios.SequenceFuzz(FindRepoRoot());
                Assert.IsTrue(File.Exists(FuzzScenarios.ReportPath(FindRepoRoot())));
            } finally {
                for (int i = 0; i < keys.Length; i++) {
                    Environment.SetEnvironmentVariable(keys[i], saved[i]);
                }
            }
        }

        private static string FindRepoRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 8; i++) {
                if (File.Exists(Path.Combine(dir, "play-cs.sh"))) {
                    return dir;
                }
                dir = Path.GetFullPath(Path.Combine(dir, ".."));
            }
            return Directory.GetCurrentDirectory();
        }
    }
}
