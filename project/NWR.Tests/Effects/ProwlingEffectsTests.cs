using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class ProwlingEffectsTests
    {
        [Test]
        public void ProwlingExpiresInAnotherField_PreservesOccupantAndSingleRegistration()
        {
            string root = FindRepoRoot();
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            BSLib.ExtPoint start, landing;
            int count;
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                Assert.IsNotNull(thokk);
                var destination = thokk.CurrentField;
                landing = thokk.Location;
                Assert.AreSame(thokk, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk));
                var origin = thokk.CurrentField;
                start = thokk.Location;
                Assert.AreNotSame(origin, destination);

                thokk.ProwlingBegin(EffectID.eid_Lycanthropy);
                Assert.AreEqual(GlobalVars.cid_Werewolf, thokk.CLSID);
                thokk.TransferTo(destination.Layer.EntryID, destination.Coords.X, destination.Coords.Y,
                    landing.X, landing.Y, destination.AreaRect, true, false);
                Assert.IsNull(origin.FindCreature(start.X, start.Y));
                var rat = origin.AddCreature(start.X, start.Y, game.FindDataEntry("Rat").GUID);
                Assert.IsNotNull(rat);
                Assert.AreSame(rat, origin.FindCreature(start.X, start.Y));
                Assert.AreSame(thokk, destination.FindCreature(landing.X, landing.Y));
                count = destination.Creatures.Count;

                thokk.Stamina = 0; // Prevent an AI move after expiry.
                thokk.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                thokk.DoTurn();

                Assert.AreEqual(GlobalVars.cid_Thokk, thokk.CLSID);
                Assert.AreSame(rat, origin.FindCreature(start.X, start.Y));
                Assert.AreSame(destination, thokk.CurrentField);
                Assert.AreEqual(landing, thokk.Location);
                Assert.AreSame(thokk, destination.FindCreature(landing.X, landing.Y));
                Assert.AreEqual(count, destination.Creatures.Count);
                Assert.GreaterOrEqual(destination.Creatures.IndexOf(thokk), 0);
                Assert.AreEqual(-1, origin.Creatures.IndexOf(thokk));
                Assert.IsFalse(thokk.Prowling);
                Assert.IsNull(thokk.ProwlImage);
                // Save only after expiry. Mid-transformation NPC saves still
                // lack the original form (#89).
                game.SaveGame(slot);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                var rat = (NWCreature)game.Player.CurrentField.FindCreature(start.X, start.Y);
                Assert.IsNotNull(rat);
                Assert.AreEqual("Rat", rat.Entry.Sign);
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                Assert.IsNotNull(thokk);
                Assert.AreSame(thokk, thokk.CurrentField.FindCreature(landing.X, landing.Y));
                Assert.AreEqual(count, thokk.CurrentField.Creatures.Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void PlayerProwlingExpiresAtCrossroads_KeepsSingleRegistrationAndPressedDisk()
        {
            string root = FindRepoRoot();
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                var player = game.Player;
                var origin = player.CurrentField;
                player.ProwlingBegin(EffectID.eid_Insanity);
                Assert.IsTrue(player.Prowling);
                player.TransferTo(GlobalVars.Layer_Crossroads, 0, 0, 38, 9, StaticData.MapArea, true, false);
                var field = player.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Crossroads, field.LandID);
                Assert.AreEqual(PlaceID.pid_cr_Disk_Pressed, field.GetTile(38, 9).ForeBase);
                Assert.AreSame(player, field.FindCreature(38, 9));
                int count = field.Creatures.Count;

                player.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                player.DoTurn();

                Assert.IsFalse(player.Prowling);
                Assert.IsNotNull(player.Memory.Find("Land_Crossroads"));
                Assert.IsTrue(field.Visited);
                Assert.AreSame(field, player.CurrentField);
                Assert.AreSame(player, field.FindCreature(38, 9));
                Assert.AreEqual(PlaceID.pid_cr_Disk_Pressed, field.GetTile(38, 9).ForeBase);
                Assert.AreEqual(count, field.Creatures.Count);
                Assert.GreaterOrEqual(field.Creatures.IndexOf(player), 0);
                Assert.AreEqual(-1, origin.Creatures.IndexOf(player));
            }
        }

        [Test]
        public void ReloadOverlappingEffectsContinuesForcedTurnsUntilWakeup()
        {
            string root = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            game.Player.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal,
                EffectAction.ea_Persistent, 2, "");
            game.Player.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal,
                EffectAction.ea_Persistent, 1, "");
            game.TurnState = TurnState.Skip;
            game.SaveGame(slot);
            game.Dispose();
            game = HarnessBootstrap.Init(root);
            game.LoadGame(slot);
            Assert.IsFalse(game.Player.HasTurn());
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            int turn = game.Player.Turn;
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, game.Player.Turn);
            Assert.IsNull(game.Player.Effects.FindEffectByID(EffectID.eid_Paralysis));
            Assert.IsFalse(game.Player.HasTurn());
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 2, game.Player.Turn);
            Assert.IsTrue(game.Player.HasTurn());
            Assert.AreNotEqual(TurnState.Skip, game.TurnState);
        }

        [Test]
        public void ReloadDuringProwlingRestoresPlayerControl()
        {
            string root = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            var player = game.Player;
            var saved = PlayerSnapshot.Capture(player);
            int turn = player.Turn;
            player.ProwlingBegin(EffectID.eid_Lycanthropy);
            Assert.IsTrue(player.Prowling);
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            player.RequestProwlingEnd();
            game.LoadGame(slot);
            Assert.IsFalse(player.Prowling);
            Assert.IsNull(player.ProwlImage);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            saved.AssertMatches(PlayerSnapshot.Capture(player), "reload during prowling");
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(turn + 1, player.Turn);
            Assert.IsFalse(File.ReadAllText(HarnessBootstrap.LogPath).Contains("ProwlImage is null"));
        }

        [Test]
        public void ProwlingSaveDoesNotTruncateExistingSlot()
        {
            string root = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            game.Player.ProwlingBegin(EffectID.eid_Insanity);
            Assert.Throws<System.InvalidOperationException>(() => game.SaveGame(slot));
            foreach (string ext in new[] { "rgp", "rgt", "rgj" }) {
                string name = "rgame_8." + ext;
                CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(SaveLoadScenarios.FixtureDir(root, "slot8"), name)),
                    File.ReadAllBytes(Path.Combine(root, "save", name)));
            }
        }

        private static string FindRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 8; i++) {
                if (File.Exists(Path.Combine(dir, "play-cs.sh"))) {
                    return dir;
                }
                dir = Path.GetFullPath(Path.Combine(dir, ".."));
            }
            return Directory.GetCurrentDirectory();
        }

        [Test]
        public void ProwlingEnd_NullImage_DoesNotThrow()
        {
            NWGameSpace game = TestBootstrap.EnsureGame(null);
            var cr = new NWCreature(game, null);
            cr.InitEx(GlobalVars.cid_Viking, true, false);
            cr.Prowling = true;
            cr.ProwlImage = null;
            cr.ProwlingEnd();
            Assert.IsFalse(cr.Prowling);
        }

        [Test]
        public void ProwlingLastTick_DoesNotThrowDuringEffectsExecute()
        {
            string repoRoot = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);

            Player player = game.Player;
            player.ProwlingBegin(EffectID.eid_Insanity);
            Assert.IsTrue(player.Prowling);
            Assert.IsNotNull(player.ProwlImage);

            Effect prowling = player.Effects.FindEffectByID(EffectID.eid_Prowling);
            Assert.IsNotNull(prowling);
            prowling.Duration = 1;

            Assert.DoesNotThrow(() => player.DoTurn());
            Assert.IsFalse(player.Prowling);
        }
    }
}
