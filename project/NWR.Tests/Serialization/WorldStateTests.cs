using System;
using System.IO;
using NUnit.Framework;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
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

        private static readonly string[] UnknownItems = {
            "Wand_Light", "Ring_Invisibility", "Potion_Mead", "Scroll_Traveling"
        };

        // Install two valid, guaranteed different shuffles without relying on the clock.
        private static void SetPrefixes(NWGameSpace game, int shift, bool verify = false)
        {
            var groups = new[] { GlobalVars.dbWands, GlobalVars.dbRings, GlobalVars.dbPotions, GlobalVars.dbScrolls };
            int[] first = { RS.rs_WandPrefixes_First, RS.rs_RingPrefixes_First,
                            RS.rs_PotionPrefixes_First, RS.rs_ScrollPrefixes_First };
            for (int group = 0; group < groups.Length; group++) {
                var ids = groups[group];
                for (int i = 0; i < ids.Count; i++) {
                    var entry = (ItemEntry)game.GetDataEntry(ids[i]);
                    int prefix = first[group] + (i + shift) % ids.Count;
                    if (verify) Assert.AreEqual(prefix, entry.Prefix, entry.Sign);
                    else entry.Prefix = prefix;
                }
            }
        }

        [Test]
        public void UnidentifiedNames_SurviveRestartAndPreviewDoesNotChangeCurrentWorld()
        {
            using (new SeededEngine(69)) {
                var names = new string[UnknownItems.Length];
                using (var game = HarnessBootstrap.Init(Root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    game.LoadGame(Slot);
                    SetPrefixes(game, 0);
                    for (int i = 0; i < names.Length; i++) {
                        var item = TestWorld.SpawnItem(game.Player, UnknownItems[i], 1, false);
                        item.State = ItemState.is_Normal;
                        if (i == 0) item.Bonus = 9;
                        Assert.IsFalse(item.Identified);
                        names[i] = item.GetName(false);
                    }
                    game.SaveGame(Slot);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    SetPrefixes(game, 1);
                    var light = (ItemEntry)game.FindDataEntry("Wand_Light");
                    int before = light.Prefix;
                    NWGameSpace.LoadPlayer(Slot, new Player(game, null));
                    Assert.AreEqual(before, light.Prefix);
                    game.LoadGame(Slot);
                    for (int i = 0; i < names.Length; i++) {
                        var item = game.Player.FindItem(UnknownItems[i]);
                        Assert.IsFalse(item.Identified);
                        Assert.AreEqual(names[i], item.GetName(false), UnknownItems[i]);
                    }
                    SetPrefixes(game, 0, verify: true);
                    var wand = game.Player.FindItem("Wand_Light");
                    Assert.AreEqual(9, wand.Bonus);
                    game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                    game.ProcessGameStep();
                    Assert.IsTrue(wand.Identified);
                    Assert.AreEqual(8, wand.Bonus);
                    Assert.AreEqual(wand.Entry.Name + " (8)", wand.GetName(false));
                    game.LoadGame(Slot);
                    wand = game.Player.FindItem("Wand_Light");
                    Assert.IsFalse(wand.Identified);
                    Assert.AreEqual(9, wand.Bonus);
                    Assert.AreEqual(names[0], wand.GetName(false));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void LegacyQuickening_UsesStartupNamesUntilSavedThenRestoresBoth()
        {
            using (new SeededEngine(95))
            using (var game = HarnessBootstrap.Init(Root)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                var light = (ItemEntry)game.FindDataEntry("Wand_Light");
                int startup = light.Prefix;
                game.LoadGame(Slot);
                Assert.AreEqual(21, Revision(NWGameSpace.SAVEFILE_PLAYER));
                Assert.AreEqual(startup, light.Prefix);
                var player = game.Player;
                int speed = player.Speed;
                player.WearItem(TestWorld.SpawnItem(player, "Amulet_Quickening", 1, true));
                // Reproduce the 1.22 writer independently of the current save path.
                var header = new FileHeader(NWGameSpace.RGP_Sign, new ZRLib.Core.FileVersion(1, 22));
                int roll = EffectsData.dbEffects[(int)EffectID.eid_Speedup].Magnitude.Max;
                string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
                using (var writer = new BinaryWriter(File.Create(path))) {
                    header.Write(writer);
                    player.SaveToStream(writer, header.Version);
                    writer.Write((byte)roll);
                }
                game.LoadGame(Slot);
                Assert.AreEqual(speed + roll, player.Speed);
                Assert.AreEqual(startup, light.Prefix);
                SetPrefixes(game, 0);
                if (light.Prefix == startup) SetPrefixes(game, 1);
                int saved = light.Prefix;
                Assert.AreNotEqual(startup, saved);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Assert.AreEqual(speed + roll, player.Speed);
                Assert.AreEqual(saved, light.Prefix);
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
                Assert.AreEqual(startup, light.Prefix);
            }
        }

        [Test]
        public void InvalidPrefixes_RejectBeforeOverwriteAndNeverApplyAPartialTable()
        {
            using (var game = HarnessBootstrap.Init(Root)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
                SetPrefixes(game, 0);
                game.SaveGame(Slot);
                string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
                byte[] original = File.ReadAllBytes(path);
                var ids = GlobalVars.dbScrolls;
                var last = (ItemEntry)game.GetDataEntry(ids[ids.Count - 1]);
                int duplicate = ((ItemEntry)game.GetDataEntry(ids[ids.Count - 2])).Prefix;
                last.Prefix = duplicate;
                Assert.Throws<InvalidDataException>(() => game.SaveGame(Slot));
                CollectionAssert.AreEqual(original, File.ReadAllBytes(path));

                SetPrefixes(game, 1);
                var light = (ItemEntry)game.FindDataEntry("Wand_Light");
                int before = light.Prefix;
                // Keep the final prefix valid while replacing just its item ID.
                using (var writer = new BinaryWriter(File.OpenWrite(path))) {
                    writer.BaseStream.Seek(-6, SeekOrigin.End);
                    writer.Write(light.GUID);
                }
                Assert.Throws<InvalidDataException>(() => game.LoadGame(Slot));
                Assert.AreEqual(before, light.Prefix);
                File.WriteAllBytes(path, original);
                foreach (int invalid in new[] { duplicate, RS.rs_WandPrefixes_First }) {
                    using (var writer = new BinaryWriter(File.OpenWrite(path))) {
                        writer.BaseStream.Seek(-2, SeekOrigin.End);
                        writer.Write((ushort)invalid);
                    }
                    Assert.Throws<InvalidDataException>(() => game.LoadGame(Slot));
                    Assert.AreEqual(before, light.Prefix);
                }
                using (var stream = File.OpenWrite(path)) {
                    stream.SetLength(stream.Length - 1);
                }
                Assert.Throws<EndOfStreamException>(() => game.LoadGame(Slot));
                Assert.AreEqual(before, light.Prefix);
            }
        }

        [Test]
        public void RedBag_UseInsideAndUnpackAfterReloadConsumeEachPotionOnce()
        {
            using (new SeededEngine(58)) {
                using (var game = HarnessBootstrap.Init(Root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    game.LoadGame(Slot);
                    var hero = game.Player;
                    var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    var mead = TestWorld.SpawnItem(hero, "Potion_Mead", 1, true);
                    mead.State = ItemState.is_Normal;
                    Assert.IsFalse(hero.PutInBag(bag, bag));
                    var stock = hero.CurrentField.Items[0];
                    Assert.IsFalse(hero.PutInBag(bag, stock));
                    Assert.AreSame(stock, hero.CurrentField.Items[0]);
                    Assert.AreEqual(0, bag.Contents.Count);
                    Assert.IsTrue(hero.PutInBag(bag, mead));
                    Assert.IsFalse(hero.PutInBag(bag, mead));
                    Assert.AreSame(bag, mead.Owner);
                    Assert.IsTrue(hero.PutInBag(bag, hero.FindItem("Potion_Curing")));
                    Assert.AreEqual(2, bag.Contents.Count);
                    Assert.IsNull(hero.FindItem("Potion_Mead"));
                    Assert.IsNull(hero.FindItem("Potion_Curing"));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    var hero = game.Player;
                    var bag = hero.FindItem("RedBag");
                    Assert.AreEqual(2, bag.Contents.Count);
                    var mead = (Item)bag.Contents[0];
                    var cure = (Item)bag.Contents[1];
                    Assert.AreSame(bag, mead.Owner);
                    Assert.AreSame(bag, cure.Owner);
                    Assert.IsFalse(hero.Confused);
                    game.DoPlayerAction(CreatureAction.caItemUse, mead.UID);
                    game.ProcessGameStep();
                    Assert.IsTrue(hero.Confused);
                    Assert.AreEqual(1, bag.Contents.Count);
                    Assert.AreSame(cure, bag.Contents[0]);

                    Assert.IsTrue(hero.TakeFromBag(bag, cure));
                    Assert.IsFalse(hero.TakeFromBag(bag, cure));
                    Assert.AreEqual(0, bag.Contents.Count);
                    Assert.AreSame(hero, cure.Owner);
                    Assert.AreSame(cure, hero.FindItem("Potion_Curing"));
                    game.DoPlayerAction(CreatureAction.caItemUse, cure.UID);
                    game.ProcessGameStep();
                    Assert.IsFalse(hero.Confused);
                    Assert.IsNull(hero.FindItem("Potion_Curing"));
                    Assert.AreEqual(2, hero.Turn);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void WornQuickening_PreservesItsRollSeparatelyFromTimedSpeed()
        {
            using (new SeededEngine(95)) {
                var game = HarnessBootstrap.Init(Root);
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
                var player = game.Player;
                int baseline = player.Speed;
                var potion = TestWorld.SpawnItem(player, "Potion_Speed", 1, true);
                potion.State = ItemState.is_Normal;
                player.UseItem(potion, null);
                var timed = player.Effects.FindEffectByID(EffectID.eid_Speedup);
                int duration = timed.Duration, boost = timed.Magnitude;
                Assert.Greater(duration, 0);
                Assert.AreEqual(baseline + boost, player.Speed);

                var amulet = TestWorld.SpawnItem(player, "Amulet_Quickening", 1, true);
                amulet.State = ItemState.is_Normal;
                amulet.Bonus = -2;  // Independent of the amulet's speed roll.
                player.WearItem(amulet);
                int wornSpeed = player.Speed;
                Assert.Greater(wornSpeed, baseline + boost);
                for (int n = 0; n < 2; n++) {
                    game.SaveGame(Slot);
                    game.Dispose();
                    game = HarnessBootstrap.Init(Root);
                    game.LoadGame(Slot);
                    player = game.Player;
                    Assert.AreEqual(wornSpeed, player.Speed);
                    Assert.AreEqual(23, Revision(NWGameSpace.SAVEFILE_PLAYER));
                    Assert.AreEqual(21, Revision(NWGameSpace.SAVEFILE_TERRAINS));
                }
                amulet = player.FindItem("Amulet_Quickening");
                Assert.IsTrue(amulet.InUse);
                Assert.AreEqual(-2, amulet.Bonus);
                player.RemoveItem(amulet);
                Assert.AreEqual(baseline + boost, player.Speed);
                timed = player.Effects.FindEffectByID(EffectID.eid_Speedup);
                Assert.IsNull(timed.Source);
                Assert.AreEqual(duration, timed.Duration);
                Assert.AreEqual(boost, timed.Magnitude);
                game.SaveGame(Slot);
                Assert.AreEqual(23, Revision(NWGameSpace.SAVEFILE_PLAYER));
                player.WearItem(amulet);
                int reequipped = player.Speed;
                Assert.Greater(reequipped, baseline + boost);
                Assert.AreEqual(-2, amulet.Bonus);
                game.SaveGame(Slot);
                var preview = new Player(game, null);
                NWGameSpace.LoadPlayer(Slot, preview);
                Assert.AreEqual(reequipped, preview.Speed);
                Assert.AreEqual(-2, preview.FindItem("Amulet_Quickening").Bonus);
                game.Dispose();
            }
        }

        [Test]
        public void WornQuickening_RejectsInvalidOrMissingMagnitude()
        {
            var game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            var player = game.Player;
            player.WearItem(TestWorld.SpawnItem(player, "Amulet_Quickening", 1, true));
            game.SaveGame(Slot);
            Assert.AreEqual(23, Revision(NWGameSpace.SAVEFILE_PLAYER));
            game.Dispose();
            string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
            using (var stream = File.OpenWrite(path)) {
                stream.Seek(-1, SeekOrigin.End);
                stream.WriteByte(255);
            }
            game = HarnessBootstrap.Init(Root);
            Assert.Throws<IOException>(() => game.LoadGame(Slot));
            game.Dispose();
            using (var stream = File.OpenWrite(path)) {
                stream.SetLength(stream.Length - 1);
            }
            game = HarnessBootstrap.Init(Root);
            Assert.Throws<EndOfStreamException>(() => game.LoadGame(Slot));
            game.Dispose();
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
            Assert.AreEqual(23, Revision(NWGameSpace.SAVEFILE_PLAYER));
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
