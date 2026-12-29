using System;
using System.IO;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Serialization
{
    [TestFixture]
    public class WorldStateTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static int Revision(int kind)
        {
            using (var reader = new BinaryReader(File.OpenRead(NWGameSpace.GetSaveFile(kind, Slot)))) {
                var header = new FileHeader();
                header.Read(reader);
                return header.Version.Revision;
            }
        }

        [Test]
        public void LoadingAnotherWorld_ReplacesSparseCreatureStates()
        {
            var game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            int rat = game.FindDataEntry("Rat").GUID;
            int thor = GlobalVars.cid_Thor;
            game.SetVolatileState(rat, VolatileState.None);
            game.SetVolatileState(thor, VolatileState.Created);
            game.SaveGame(Slot);

            game.SetVolatileState(rat, VolatileState.Extincted);
            game.SetVolatileState(thor, VolatileState.Destroyed);
            Assert.AreEqual(VolatileState.Extincted, game.GetVolatileState(rat));
            game.LoadGame(Slot);
            Assert.AreEqual(VolatileState.None, game.GetVolatileState(rat));
            Assert.AreEqual(VolatileState.Created, game.GetVolatileState(thor));
        }

        [Test]
        public void MissingWorldEventByteDoesNotSilentlyResetTheBattle()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            game.IsRagnarok = true;
            game.SaveGame(Slot);
            game.Dispose();
            string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, Slot);
            using (var stream = File.OpenWrite(path)) {
                stream.SetLength(stream.Length - 1);
            }
            game = HarnessBootstrap.Init(Root);
            Assert.Throws<EndOfStreamException>(() => game.LoadGame(Slot));
        }

        [Test]
        public void TerrainVersion_OnlyChangesWhenWorldEventsNeedSaving()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            game.SaveGame(Slot);
            Assert.AreEqual(21, Revision(NWGameSpace.SAVEFILE_TERRAINS));

            game.BifrostCollapsed = true;
            game.SaveGame(Slot);
            Assert.AreEqual(21, Revision(NWGameSpace.SAVEFILE_PLAYER));
            Assert.AreEqual(22, Revision(NWGameSpace.SAVEFILE_TERRAINS));
            game.Dispose();

            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.IsFalse(game.IsRagnarok);
            game.IsRagnarok = true;
            game.SaveGame(Slot);
            game.Dispose();

            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.IsTrue(game.IsRagnarok);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            // Loading a legacy world in the same engine must clear both flags.
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            Assert.IsFalse(game.BifrostCollapsed);
            Assert.IsFalse(game.IsRagnarok);
        }
    }
}
