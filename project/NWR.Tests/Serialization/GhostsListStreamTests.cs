using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Tests.Guide;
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
                    CheckOriginalSlot(root, slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            } finally {
                File.Delete(path);
            }
        }

        private static void CheckOriginalSlot(string root, int slot)
        {
            foreach (var ext in new[] { "rgp", "rgj", "rgt" }) {
                var file = "rgame_" + slot + "." + ext;
                CollectionAssert.AreEqual(
                    File.ReadAllBytes(Path.Combine(SaveLoadScenarios.FixtureDir(root, "slot8"), file)),
                    File.ReadAllBytes(Path.Combine(root, "save", file)), file);
            }
        }

        private static GhostsList StagePair(NWGameSpace game)
        {
            game.LoadGame(SaveLoadScenarios.TestSlot);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            var list = GlobalVars.nwrHost.GhostsList;
            for (int i = 0; i < 2; i++) {
                var pt = forest.SearchFreeLocation();
                game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, pt.X, pt.Y, StaticData.MapArea, true, false);
                list.Add(game.Player.CreateGhost());
            }
            Assert.AreNotEqual(list.GetGhost(0).Location, list.GetGhost(1).Location);
            return list;
        }

        private static int Revision(string path)
        {
            using (var reader = new BinaryReader(File.OpenRead(path))) {
                var header = new FileHeader();
                header.Read(reader);
                return header.Version.Revision;
            }
        }

        [Test]
        public void ForestGhostsSurviveReloadAndLeaveNoCorpsesInEitherOrder()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            string root = System.AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.GetTempFileName();
            try {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                using (new SeededEngine(58))
                using (var game = HarnessBootstrap.Init(root)) {
                    var list = StagePair(game);
                    // Reproduce the populated 1.0 writer before migration.
                    using (var writer = new BinaryWriter(File.Create(path))) {
                        GhostsList.RGL_Header.Write(writer);
                        StreamUtils.WriteInt(writer, list.GhostCount);
                        for (int i = 0; i < list.GhostCount; i++) {
                            list.GetGhost(i).SaveToStream(writer, GhostsList.RGL_Header.Version);
                        }
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                byte[] legacy = File.ReadAllBytes(path);
                BSLib.ExtPoint ordinaryTile;
                using (new SeededEngine(58))
                using (var game = HarnessBootstrap.Init(root)) {
                    var list = GlobalVars.nwrHost.GhostsList;
                    list.Load(path);
                    Assert.AreEqual(2, list.GhostCount);
                    game.InitBegin();
                    game.SelectHero("Viking", "Survivor");
                    game.InitEnd();
                    var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var first = list.GetGhost(0);
                    var actor = (NWCreature)forest.FindCreature(first.PosX, first.PosY);
                    Assert.IsTrue(actor.Ghost);
                    // Same name, species and empty inventory as the ghosts.
                    var ordinary = actor.Clone(false);
                    ordinary.Items.Clear();
                    ordinaryTile = ordinary.Location;
                    Assert.IsFalse(ordinary.Ghost);
                    game.SaveGame(9);
                    list.Save(path);
                    Assert.AreEqual(1, Revision(path));
                    // InitBegin generates dungeon rooms alongside the two forest ghosts.
                    Assert.AreEqual(27, Revision(NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, 9)));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (new SeededEngine(58))
                using (var game = HarnessBootstrap.Init(root)) {
                    var list = GlobalVars.nwrHost.GhostsList;
                    list.Load(path);
                    var a = list.GetGhost(0).Location;
                    var b = list.GetGhost(1).Location;
                    foreach (int first in new[] { 0, 1 }) {
                        list.Load(path);
                        game.LoadGame(9);
                        var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                        var actors = new[] { (NWCreature)forest.FindCreature(a.X, a.Y), (NWCreature)forest.FindCreature(b.X, b.Y) };
                        foreach (var actor in actors) {
                            Assert.IsNotNull(actor);
                            Assert.IsTrue(actor.Ghost, actor.Name);
                            Assert.AreEqual(30, actor.HPCur);
                            Assert.AreEqual(0, actor.Items.Count);
                        }
                        Assert.AreEqual(actors[0].Name, actors[1].Name);
                        RemoveActor(game, actors[first], false);
                        Assert.AreEqual(1, list.GhostCount);
                        Assert.AreEqual(first == 0 ? b : a, list.GetGhost(0).Location);
                        RemoveActor(game, actors[1 - first], false);
                        Assert.AreEqual(0, list.GhostCount);
                    }

                    // The first entry was removed elsewhere. A new death now
                    // occupies the other stale index, at the same original tile.
                    list.Load(path);
                    list.Delete(0);
                    game.LoadGame(slot);
                    Assert.IsFalse(game.Player.Ghost);
                    game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, a.X, a.Y, StaticData.MapArea, true, false);
                    var unrelated = game.Player.CreateGhost();
                    list.Add(unrelated);
                    game.LoadGame(9);
                    var changed = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var survivor = (NWCreature)changed.FindCreature(b.X, b.Y);
                    RemoveActor(game, (NWCreature)changed.FindCreature(a.X, a.Y), false);
                    Assert.AreEqual(2, list.GhostCount);
                    RemoveActor(game, survivor, false);
                    Assert.AreEqual(1, list.GhostCount);
                    Assert.AreSame(unrelated, list.GetGhost(0));

                    // A second load of an unmigrated list has no durable IDs.
                    File.WriteAllBytes(path, legacy);
                    list.Load(path);
                    game.LoadGame(9);
                    var original = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    RemoveActor(game, (NWCreature)original.FindCreature(a.X, a.Y), false);
                    Assert.AreEqual(2, list.GhostCount);

                    File.Delete(path);
                    list.Load(path);
                    game.LoadGame(9);
                    var missing = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var orphan = (NWCreature)missing.FindCreature(a.X, a.Y);
                    RemoveActor(game, (NWCreature)missing.FindCreature(ordinaryTile.X, ordinaryTile.Y), true);
                    RemoveActor(game, orphan, false);
                    Assert.AreEqual(0, list.GhostCount);
                    game.LoadGame(slot);
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                    CheckOriginalSlot(root, slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            } finally {
                File.Delete(path);
            }
        }

        [Test]
        public void IllusionAndFloodKeepGhostIdentitiesAndOrdinaryActorsSeparate()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            string root = System.AppDomain.CurrentDomain.BaseDirectory;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            using var seed = new SeededEngine(58);
            using var game = HarnessBootstrap.Init(root);
            var ghosts = StagePair(game);
            game.InitBegin();
            game.SelectHero("Conjurer", "Survivor");
            game.InitEnd();
            var a = ghosts.GetGhost(0).Location;
            var b = ghosts.GetGhost(1).Location;
            var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            var ordinary = ((NWCreature)forest.FindCreature(a.X, a.Y)).Clone(false);
            var livingTile = ordinary.Location.Clone();

            var chamber = DisruptionHornTests.Chamber(game);
            EffectsFactory.e_WaterTrap(EffectID.eid_WaterTrap, game.Player, null, ItemState.is_Normal, InvokeMode.im_Use, null);
            string terrain = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, slot);
            game.SaveGame(slot);
            Assert.AreEqual(28, Revision(terrain));

            // Use the real spell without advancing the scheduled flood.
            game.Player.SetSkill(SkillID.Sk_Spellcasting, 3);
            game.Player.MPCur = game.Player.MPMax = 6;
            int next = chamber.Creatures.Count;
            game.Player.UseSpell(EffectID.eid_IllusorySelf, null);
            var tile = chamber.Creatures[next].Location.Clone();
            game.SaveGame(slot);
            Assert.AreEqual(29, Revision(terrain));
            game.LoadGame(slot);
            chamber = game.Player.CurrentField;
            DisruptionHornTests.CheckFlood(chamber.Effects[0], game.Player.FindDungeonRoom(), 20);
            var copy = (NWCreature)chamber.FindCreature(tile.X, tile.Y);
            Assert.AreEqual(game.Player.CLSID, copy.CLSID);
            forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            ordinary = (NWCreature)forest.FindCreature(livingTile.X, livingTile.Y);
            Assert.IsFalse(ordinary.Illusion || ordinary.Ghost);
            var first = (NWCreature)forest.FindCreature(a.X, a.Y);
            var second = (NWCreature)forest.FindCreature(b.X, b.Y);
            Assert.AreEqual(first.CLSID, ordinary.CLSID);

            RemoveActor(game, copy, false, illusion: true);
            Assert.AreEqual(2, ghosts.GhostCount);
            game.SaveGame(slot);
            Assert.AreEqual(28, Revision(terrain));
            // Removing one of the same-name ghosts must find the right list entry.
            RemoveActor(game, second, false);
            Assert.AreEqual(1, ghosts.GhostCount);
            Assert.AreEqual(a, ghosts.GetGhost(0).Location);
            RemoveActor(game, first, false);
            Assert.AreEqual(0, ghosts.GhostCount);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void RemoveActor(NWGameSpace game, NWCreature actor, bool leavesCorpse, bool illusion = false)
        {
            Assert.IsNotNull(actor);
            var field = actor.CurrentField;
            Assert.AreEqual(illusion, actor.Illusion);
            Assert.AreEqual(!leavesCorpse && !illusion, actor.Ghost);
            actor.Death("Staged forest death", null);
            game.PrepareFieldTurn(field, true);
            Assert.AreEqual(-1, field.Creatures.IndexOf(actor));
            bool found = false;
            for (int i = 0; i < field.Items.Count; i++) {
                var item = field.Items[i];
                if (item.CLSID == GlobalVars.iid_DeadBody && item.Contents[0] == actor) found = true;
            }
            Assert.AreEqual(leavesCorpse, found);
        }

        [Test]
        public void InvalidGhostIdentitiesCannotPartiallyLoadOrOverwriteAList()
        {
            string root = System.AppDomain.CurrentDomain.BaseDirectory;
            string path = Path.GetTempFileName();
            try {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
                using (new SeededEngine(58))
                using (var game = HarnessBootstrap.Init(root)) {
                    var list = StagePair(game);
                    list.Save(path);
                    byte[] valid = File.ReadAllBytes(path);
                    list.Add(list.GetGhost(0));
                    list.Save(path);
                    CollectionAssert.AreEqual(valid, File.ReadAllBytes(path));

                    var duplicate = (byte[])valid.Clone();
                    System.Array.Copy(valid, valid.Length - 32, duplicate, valid.Length - 16, 16);
                    var empty = (byte[])valid.Clone();
                    System.Array.Clear(empty, empty.Length - 16, 16);
                    var truncated = new byte[valid.Length - 1];
                    System.Array.Copy(valid, truncated, truncated.Length);
                    foreach (var corrupt in new[] { duplicate, empty, truncated }) {
                        File.WriteAllBytes(path, corrupt);
                        list.Load(path);
                        Assert.AreEqual(0, list.GhostCount);
                        list.Save(path); // GUI shutdown after an unreadable list
                        CollectionAssert.AreEqual(corrupt, File.ReadAllBytes(path));
                    }
                    File.WriteAllBytes(path, valid);
                    list.Load(path);
                    Assert.AreEqual(2, list.GhostCount);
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
