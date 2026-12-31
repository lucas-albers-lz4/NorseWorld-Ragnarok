using System.IO;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Effects;
using ZRLib.Core;

namespace NWR.Tests.Serialization
{
    [TestFixture]
    public class ItemStreamTests
    {
        [Test]
        public void EnsureGame_ReplacesADisposedFixtureAndReusesTheLiveGame()
        {
            var previous = TestHost.CreateGameSpace(null);
            previous.Dispose();
            var game = TestBootstrap.EnsureGame(null);
            Assert.AreNotSame(previous, game);
            Assert.Greater(game.LayersCount, 0);
            Assert.AreSame(game, TestBootstrap.EnsureGame(null));
        }

        [Test]
        public void BootstrapLayers()
        {
            GlobalVars.nwrGame = null;
            NWGameSpace game = TestHost.CreateGameSpace(null);
            Assert.Greater(game.LayersCount, 0);
        }

        [Test]
        public void EquippedItemsRestoreOnceAndCanBeRemoved()
        {
            var game = TestHost.CreateGameSpace(null);
            var player = game.Player;
            string fixture = Path.Combine(NWResourceManager.GetAppPath(), "dev_info/fixtures/save/slot8/rgame_8.rgp");
            using (var reader = new BinaryReader(File.OpenRead(fixture))) {
                var header = new FileHeader();
                header.Read(reader);
                player.LoadFromStream(reader, header.Version);
                Assert.AreEqual(reader.BaseStream.Length, reader.BaseStream.Position);
            }

            // Stored totals in the original village fixture include the mace.
            Assert.AreEqual(4, player.ArmorClass);
            Assert.AreEqual(17, player.DBMin);
            Assert.AreEqual(33, player.DBMax);
            var mace = player.Items.FindByCLSID(game.FindDataEntry("Mace").GUID);
            Assert.IsTrue(mace.InUse);
            mace.InUse = false;
            Assert.AreEqual(3, player.ArmorClass);
            Assert.AreEqual(15, player.DBMin);
            Assert.AreEqual(25, player.DBMax);
            mace.InUse = true;

            int id = game.FindDataEntry("Ring_Invisibility").GUID;
            var ring = new Item(game, player) { CLSID = id, Count = 1 };
            player.AddItem(ring);
            ring.InUse = true;
            // Timed effects deserialize before item effects, and have no source.
            player.AddEffect(EffectID.eid_Prowling, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
            var amulet = new Item(game, player) { CLSID = game.FindDataEntry("Amulet_Might").GUID, Count = 1 };
            player.AddItem(amulet);
            int strength = player.Strength;
            amulet.InUse = true;
            Assert.Greater(player.Strength, strength);
            int equippedStrength = player.Strength;
            int armor = player.ArmorClass;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            using (var reader = new BinaryReader(stream)) {
                player.SaveToStream(writer, NWGameSpace.RGF_Version);
                writer.Flush();
                for (int i = 0; i < 2; ++i) {
                    player.SpeedMod = 99;
                    stream.Position = 0;
                    player.LoadFromStream(reader, NWGameSpace.RGF_Version);
                    Assert.AreEqual(stream.Length, stream.Position);
                    Assert.AreEqual(0, player.SpeedMod);
                    Assert.AreEqual(equippedStrength, player.Strength);
                    Assert.AreEqual(armor, player.ArmorClass);
                }
            }
            player.Items.FindByCLSID(amulet.CLSID).InUse = false;
            Assert.AreEqual(strength, player.Strength);
            ring = player.Items.FindByCLSID(id);
            Assert.AreSame(ring, player.Effects.FindEffectByID(EffectID.eid_Invisibility).Source);
            ring.InUse = false;
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Invisibility));
            Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Prowling));
            Assert.AreEqual(4, player.ArmorClass);
        }

        [Test]
        public void InvalidWearStateCannotActivateAnItemOnLoad()
        {
            var game = TestBootstrap.EnsureGame(null);
            var ring = new Item(game, null) { CLSID = game.FindDataEntry("Ring_Invisibility").GUID, Count = 1 };
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            ring.SaveToStream(writer, NWGameSpace.RGF_Version);
            writer.Flush();
            var bytes = buffer.ToArray();
            // Only the four-byte weight follows the wear byte in an ordinary item.
            int index = bytes.Length - sizeof(float) - 1;
            Assert.AreEqual(0, bytes[index]);
            foreach (byte invalid in new byte[] { 3, 255 }) {
                bytes[index] = invalid;
                using var reader = new BinaryReader(new MemoryStream(bytes));
                var loaded = new Item(game, game.Player);
                Assert.Throws<InvalidDataException>(() => loaded.LoadFromStream(reader, NWGameSpace.RGF_Version));
                Assert.IsFalse(loaded.InUse);
            }
        }

        [Test]
        public void ContainerRoundTrip()
        {
            NWGameSpace game = TestBootstrap.EnsureGame(null);
            int flaskId = game.FindDataEntry("Flask").GUID;
            int torchId = game.FindDataEntry("Torch").GUID;

            var flask = new Item(game, null);
            flask.CLSID = flaskId;
            flask.Count = 1;
            flask.Identified = true;

            var torch = new Item(game, null);
            torch.CLSID = torchId;
            torch.Count = 1;
            torch.Identified = true;
            flask.Contents.Add(torch);

            Assert.IsTrue(flask.Container);
            Assert.AreEqual(1, flask.Contents.Count);

            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms)) {
                flask.SaveToStream(writer, NWGameSpace.RGF_Version);
                writer.Flush();

                ms.Position = 0;
                using (var reader = new BinaryReader(ms)) {
                    var loaded = new Item(game, null);
                    loaded.LoadFromStream(reader, NWGameSpace.RGF_Version);

                    Assert.AreEqual(flaskId, loaded.CLSID);
                    Assert.IsTrue(loaded.Container);
                    Assert.AreEqual(1, loaded.Contents.Count);
                    Assert.AreEqual(torchId, loaded.Contents[0].CLSID);
                    Assert.AreEqual(ms.Length, ms.Position);
                }
            }
        }
    }
}
