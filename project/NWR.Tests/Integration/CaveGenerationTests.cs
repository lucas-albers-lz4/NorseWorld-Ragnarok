using System;
using System.Collections.Generic;
using BSLib;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class CaveGenerationTests
    {
        [Test]
        public void DeepCaves_SolidFieldDoesNotHangLootOrLeaveAnEmptyDungeon()
        {
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim2);
                // With the pinned generator, field (2,0) is solid on the first roll.
                using (new SeededEngine(555)) UniverseBuilder.Build_Dungeon(layer, layer.AreaRect);
                int room = layer.Features[0].UID;
                Assert.AreSame(layer.Features[0], game.FindEntity(room));
                var solid = layer.GetField(2, 0);
                for (int y = 0; y < solid.Height; y++)
                    for (int x = 0; x < solid.Width; x++) Assert.IsTrue(solid.IsBarrier(x, y));
                UniverseBuilder.Gen_Items(solid, 10);
                Assert.AreEqual(0, solid.Items.Count);

                using (new SeededEngine(555)) layer.InitLayer();
                Assert.IsNull(game.FindEntity(room), "Discarded rooms must leave the entity registry");
                for (int y = 0; y < layer.H; y++) {
                    for (int x = 0; x < layer.W; x++) {
                        var field = layer.GetField(x, y);
                        Assert.That(field.Items.Count, Is.InRange(5, 15), field.Coords.ToString());
                        for (int i = 0; i < field.Items.Count; i++) {
                            var item = field.Items[i];
                            Assert.IsFalse(field.IsBarrier(item.PosX, item.PosY));
                            Assert.Greater(item.Count, 0);
                        }
                    }
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void GeneratedLoot_HasQuantityAndAddsWeightAfterPickupAndReload()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            string root = AppDomain.CurrentDomain.BaseDirectory;
            string sign;
            int charges, price;
            float weight;
            using (new SeededEngine(69)) {
                using (var game = HarnessBootstrap.Init(root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var cave = game.GetField(GlobalVars.Layer_Svartalfheim1, 2, 1);
                    // The fixture predates the fix. Check only newly generated drops.
                    var old = new HashSet<Item>();
                    for (int i = 0; i < cave.Items.Count; i++) old.Add(cave.Items[i]);
                    UniverseBuilder.Gen_Items(cave, 32);
                    Assert.AreEqual(old.Count + 32, cave.Items.Count);
                    Item wand = null;
                    for (int i = 0; i < cave.Items.Count; i++) {
                        var item = cave.Items[i];
                        if (old.Contains(item)) continue;
                        Assert.AreSame(cave, item.Owner);
                        if (item.CLSID == GlobalVars.iid_Arrow || item.CLSID == GlobalVars.iid_Bolt)
                            Assert.That((int)item.Count, Is.InRange(2, 25));
                        else
                            Assert.AreEqual(1, item.Count, item.Entry.Sign);
                        Assert.Greater(item.Price, 0, item.Entry.Sign);
                        if (item.Kind == ItemKind.ik_Wand && cave.FindCreature(item.PosX, item.PosY) == null)
                            wand = item;
                    }
                    Assert.IsNotNull(wand);
                    sign = wand.Entry.Sign;
                    charges = wand.Bonus;
                    price = wand.Price;
                    var hero = game.Player;
                    Assert.IsNull(hero.FindItem(sign));
                    hero.TransferTo(cave.Layer.EntryID, 2, 1, wand.PosX, wand.PosY, StaticData.MapArea, true, false);
                    Assert.AreEqual(wand.Location, hero.Location);
                    Assert.Greater(wand.Weight, 0);
                    weight = hero.TotalWeight + wand.Weight;
                    game.DoPlayerAction(CreatureAction.caItemPickup, wand.UID);
                    game.ProcessGameStep();
                    Assert.AreSame(wand, hero.FindItem(sign));
                    Assert.AreEqual(-1, cave.Items.IndexOf(wand));
                    Assert.AreEqual(weight, hero.TotalWeight, 0.001);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var wand = game.Player.FindItem(sign);
                    Assert.IsNotNull(wand);
                    Assert.AreSame(game.Player, wand.Owner);
                    Assert.AreEqual(1, wand.Count);
                    Assert.AreEqual(charges, wand.Bonus);
                    Assert.AreEqual(price, wand.Price);
                    Assert.AreEqual(weight, game.Player.TotalWeight, 0.001);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void ConnectsIsolatedBottomRightRoomInsideOffsetArea()
        {
            var game = TestHost.CreateGameSpace(null);
            var map = game.GetLayerByID(GlobalVars.Layer_Midgard);
            var area = ExtRect.Create(5, 3, 14, 12);
            for (int y = 0; y < 10; y++) {
                for (int x = 0; x < 10; x++) {
                    map.GetTile(5 + x, 3 + y).Foreground = 1;
                }
            }
            // The far room has no connection candidate in the old scan bounds.
            foreach (int cell in new[] {11, 12, 21, 22, 78, 87, 88}) {
                map.GetTile(5 + cell % 10, 3 + cell / 10).Foreground = 0;
            }
            new ConnectedCaveBuilder(map, area).ConnectRooms();

            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue(11);
            while (queue.Count > 0) {
                int cell = queue.Dequeue();
                if (!seen.Add(cell)) {
                    continue;
                }
                foreach (int d in new[] {1, -1, 10, -10}) {
                    int next = cell + d;
                    int x = next % 10, y = next / 10;
                    if (map.GetTile(5 + x, 3 + y).Foreground == 0) {
                        Assert.IsTrue(x > 0 && x < 9 && y > 0 && y < 9, "path crossed the border");
                        queue.Enqueue(next);
                    }
                }
            }
            Assert.IsTrue(seen.Contains(88), "corner room still disconnected");
        }
    }
}
