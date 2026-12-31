using System;
using System.IO;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class DrainingTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Ring = "Ring_Draining";

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            return TravelTests.Load();
        }

        private static Item Supply(Player hero, string sign, ItemState state = ItemState.is_Normal)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            return item;
        }

        private static Item Worn(Player hero, ItemState state)
        {
            for (int i = 0; i < hero.Items.Count; ++i) {
                var item = hero.Items[i];
                if (item.Entry.Sign == Ring && item.InUse && item.State == state) return item;
            }
            throw new AssertionException("Missing worn " + state + " draining ring");
        }

        private static void Check(Player hero, int maximum, int current, int warnings)
        {
            Assert.AreEqual(maximum, hero.HPMax_Renamed, "Maximum at turn " + hero.Turn);
            Assert.AreEqual(current, hero.HPCur, "Current at turn " + hero.Turn);
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            string warning = BaseLocale.GetStr(RS.rs_DrainingWarning);
            Assert.AreEqual(warnings, messages.FindAll(m => m == warning).Count, "Warnings at turn " + hero.Turn);
        }

        [Test]
        public void StaggeredRings_KeepSeparateClocksAcrossReload_RewearRestartsOnlyOne()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.WearItem(Supply(hero, Ring));
                Check(hero, 30, 30, 0);
                // The second ring's blessing distinguishes it after loading.
                // First drains on 1/6/11, second on 3/8/13.
                int[] maximum = { 29, 29, 28, 28, 28, 27, 27, 26, 26, 26, 25, 25 };
                for (int turn = 1; turn <= maximum.Length; turn++) {
                    if (turn == 3) hero.WearItem(Supply(hero, Ring, ItemState.is_Blessed));
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(turn, hero.Turn);
                    Check(hero, maximum[turn - 1], maximum[turn - 1], turn < 3 ? 1 : 2);
                    if (turn == 7) {
                        game.SaveGame(Slot);
                        game.LoadGame(Slot);
                        hero = game.Player;
                        Check(hero, 27, 27, 2);
                    }
                }
                var first = Worn(hero, ItemState.is_Normal);
                var second = Worn(hero, ItemState.is_Blessed);
                hero.RemoveItem(first);
                Check(hero, 28, 25, 2);
                hero.WearItem(first);
                Check(hero, 28, 25, 2);
                hero.Effects.Execute(); // second's third drain coincides with first's new first tick
                Check(hero, 26, 25, 3);
                hero.RemoveItem(second);
                Check(hero, 29, 25, 3);
                hero.RemoveItem(first);
                Check(hero, 30, 25, 3);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void CombinedFloor_RoundsUpAndDoesNotPauseEitherRing()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.HPCur = hero.HPMax_Renamed = 15;
                hero.WearItem(Supply(hero, Ring));
                hero.WearItem(Supply(hero, Ring, ItemState.is_Blessed));
                for (int turn = 1; turn <= 21; turn++) {
                    TestWorld.RunTurns(game, 1);
                    int expected = Math.Max(8, 15 - 2 * (1 + (turn - 1) / 5));
                    Check(hero, expected, expected, 2);
                }
                game.SaveGame(Slot);
                foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed }) {
                    game.LoadGame(Slot);
                    hero = game.Player;
                    Check(hero, 8, 8, 2);
                    hero.RemoveItem(Worn(hero, state));
                    Check(hero, 10, 8, 2); // five points on the remaining ring
                    var other = state == ItemState.is_Normal ? ItemState.is_Blessed : ItemState.is_Normal;
                    hero.RemoveItem(Worn(hero, other));
                    Check(hero, 15, 8, 2);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SavedDrain_RejectsNonpositiveTimersAndNonCreatureOwners()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var ring = Supply(hero, Ring);
                hero.WearItem(ring);
                TestWorld.RunTurns(game, 1);
                using var buffer = new MemoryStream();
                using var writer = new BinaryWriter(buffer);
                ring.SaveToStream(writer, NWGameSpace.RGF_Version);
                // A draining ring stores its worn ticks between the wear tag and weight.
                long offset = buffer.Length - sizeof(float) - sizeof(int);
                using var reader = new BinaryReader(buffer);
                buffer.Position = offset - 1;
                Assert.AreEqual(3, reader.ReadByte());
                Assert.AreEqual(1, reader.ReadInt32());
                buffer.Position = 0;
                var ground = new Item(game, hero.CurrentField);
                Assert.Throws<InvalidDataException>(() => ground.LoadFromStream(reader, NWGameSpace.RGF_Version));
                Assert.IsFalse(ground.InUse);
                foreach (int ticks in new[] { 0, -1 }) {
                    buffer.Position = offset;
                    writer.Write(ticks);
                    buffer.Position = 0;
                    var loaded = new Item(game, hero);
                    Assert.Throws<InvalidDataException>(() => loaded.LoadFromStream(reader, NWGameSpace.RGF_Version));
                    Assert.IsFalse(loaded.InUse);
                }
                Check(hero, 29, 29, 1);
            }
        }

        [Test]
        public void LevelGainAndRestoration_KeepEarnedHealthAndReleaseOnlyTheRingPenalty()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var ring = Supply(hero, Ring);
                hero.WearItem(ring);
                TestWorld.RunTurns(game, 6);
                Check(hero, 28, 28, 1);
                int level = hero.Level;
                hero.Experience = 200;
                Assert.AreEqual(level + 1, hero.Level);
                int gained = hero.HPMax - 30;
                Assert.That(gained, Is.InRange(7, 11));
                Check(hero, 28 + gained, 28 + gained, 1);

                var potion = Supply(hero, "Potion_Transformation");
                using (new SeededEngine(1)) hero.UseItem(potion, null);
                Assert.AreEqual("HillGiant", hero.Entry.Sign);
                Assert.IsTrue(ring.InUse);
                int giant = hero.HPMax;
                Check(hero, giant - 2, giant - 2, 1);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Check(hero, giant - 2, giant - 2, 1);
                TestWorld.RunTurns(game, 5);
                Check(hero, giant - 3, giant - 3, 1);
                var wand = Supply(hero, "Wand_Restoration");
                wand.Bonus = 2;
                hero.UseItem(wand, null);
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Check(hero, 27 + gained, 27 + gained, 1);
                hero.RemoveItem(Worn(hero, ItemState.is_Normal));
                Check(hero, 30 + gained, 27 + gained, 1);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
