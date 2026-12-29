using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Game.Ghosts;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Serialization
{
    [TestFixture]
    public class GhostsListStreamTests
    {
        [Test]
        public void DetachedForestGhostAppearsInNewWorldFromSavedList()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            string root = System.AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.GetTempFileName();
            try {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                string ghostName;
                BSLib.ExtPoint location;
                using (new SeededEngine(58))
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.IsNull(hero.CreateGhost(), "No ghosts in the starting village");
                    var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    Assert.AreEqual(GlobalVars.Land_Forest, forest.LandID);
                    location = forest.SearchFreeLocation();
                    hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, location.X, location.Y, StaticData.MapArea, true, false);
                    hero.Death("Staged forest death", null);
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    var ghost = hero.CreateGhost();
                    Assert.IsNotNull(ghost);
                    Assert.IsNull(ghost.Space);
                    Assert.IsTrue(ghost.Ghost);
                    ghostName = ghost.Name;
                    StringAssert.Contains(hero.Name, ghostName);
                    var ghosts = GlobalVars.nwrHost.GhostsList;
                    ghosts.Add(ghost);
                    ghosts.Save(path);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (new SeededEngine(58))
                using (var game = HarnessBootstrap.Init(root)) {
                    var ghosts = GlobalVars.nwrHost.GhostsList;
                    Assert.AreEqual(0, ghosts.GhostCount);
                    ghosts.Load(path);
                    Assert.AreEqual(1, ghosts.GhostCount);
                    game.InitBegin();
                    game.SelectHero("Viking", "Survivor");
                    game.InitEnd();
                    var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var actor = (NWCreature)forest.FindCreature(location.X, location.Y);
                    Assert.IsNotNull(actor);
                    Assert.IsTrue(actor.Ghost);
                    Assert.AreEqual(ghostName, actor.Name);
                    Assert.AreEqual(0, actor.Items.Count);
                    Assert.AreEqual(actor.HPMax_Renamed, actor.HPCur);
                    game.LoadGame(slot);
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                    Assert.AreEqual(0, game.Player.Turn);
                    Assert.AreEqual(GlobalVars.Land_Village, game.Player.CurrentField.LandID);
                    foreach (var ext in new[] { "rgp", "rgj", "rgt" }) {
                        var file = "rgame_" + slot + "." + ext;
                        CollectionAssert.AreEqual(
                            File.ReadAllBytes(Path.Combine(SaveLoadScenarios.FixtureDir(root, "slot8"), file)),
                            File.ReadAllBytes(Path.Combine(root, "save", file)), file);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            } finally {
                File.Delete(path);
            }
        }

        [Test]
        public void SaveUsesNonNullFileVersionHeader()
        {
            Assert.IsNotNull(GhostsList.RGL_Header.Version);
            Assert.AreEqual(1, GhostsList.RGL_Header.Version.Release);
            Assert.AreEqual(0, GhostsList.RGL_Header.Version.Revision);
        }

        [Test]
        public void EmptyListSaveLoadRoundTrip()
        {
            string path = Path.Combine(Path.GetTempPath(), "nwr-ghosts-test.rgl");
            try {
                var list = new GhostsList();
                list.Save(path);
                Assert.IsTrue(File.Exists(path));

                var loaded = new GhostsList();
                loaded.Load(path);
                Assert.AreEqual(0, loaded.GhostCount);

                using (var fs = new FileStream(path, FileMode.Open))
                using (var reader = new BinaryReader(fs)) {
                    var header = new FileHeader();
                    header.Read(reader);
                    Assert.AreEqual('R', header.Sign[0]);
                    Assert.AreEqual('G', header.Sign[1]);
                    Assert.AreEqual('L', header.Sign[2]);
                    Assert.AreEqual(1, header.Version.Release);
                    Assert.AreEqual(0, header.Version.Revision);
                    Assert.AreEqual(0, StreamUtils.ReadInt(reader));
                }
            } finally {
                if (File.Exists(path)) {
                    File.Delete(path);
                }
            }
        }
    }
}
