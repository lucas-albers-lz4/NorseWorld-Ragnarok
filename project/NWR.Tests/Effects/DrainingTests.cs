using System;
using System.IO;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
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
        public void InsanityAndSavedSleep_AdvanceStaggeredRingsOnForcedTurns()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.WearItem(Supply(hero, Ring));
                TestWorld.RunTurns(game, 3);
                hero.WearItem(Supply(hero, Ring, ItemState.is_Blessed));
                TestWorld.RunTurns(game, 2);
                Check(hero, 28, 28, 2);

                // The last Insanity tick reloads an inventory image from before
                // the first ring's sixth tick. The live clocks must win.
                hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
                Assert.IsTrue(hero.Prowling);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                game.ProcessGameStep();
                Assert.IsFalse(hero.Prowling);
                Assert.AreEqual(TurnState.Done, game.TurnState);
                Check(hero, 27, 27, 2);
                game.ProcessGameStep();
                FieldPlay.RequireControl(game);
                Check(hero, 27, 27, 2);

                // Ring clocks are now 7 and 4. Reload with two forced turns
                // remaining so the blessed ring drains on waking, not earlier.
                hero.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                game.TurnState = TurnState.Skip;
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Check(hero, 27, 27, 2);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                game.ProcessGameStep();
                Assert.IsFalse(hero.HasTurn());
                Check(hero, 27, 27, 2);
                game.ProcessGameStep();
                Assert.IsTrue(hero.HasTurn());
                Check(hero, 26, 26, 2);
                hero.RemoveItem(Worn(hero, ItemState.is_Blessed));
                Check(hero, 28, 26, 2);
                hero.RemoveItem(Worn(hero, ItemState.is_Normal));
                Check(hero, 30, 26, 2);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Lycanthropy_DropsCursedDrainingRingWithoutHealingAndResetsWear()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Strength = 8; // Isolate capacity restoration from natural healing.
                var ring = Supply(hero, Ring, ItemState.is_Cursed);
                hero.WearItem(ring);
                TestWorld.RunTurns(game, 6);
                hero.RemoveItem(ring);
                Assert.IsTrue(ring.InUse);
                Check(hero, 28, 28, 1);

                hero.UseEffect(EffectID.eid_Lycanthropy, null, InvokeMode.im_ItSelf, null);
                Assert.AreEqual(GlobalVars.cid_Werewolf, hero.CLSID);
                Assert.IsFalse(ring.InUse);
                Assert.AreEqual(hero.Location, ring.Location);
                Assert.GreaterOrEqual(hero.CurrentField.Items.IndexOf(ring), 0);
                hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                game.ProcessGameStep();
                game.ProcessGameStep();
                FieldPlay.RequireControl(game);
                Assert.AreEqual(GlobalVars.cid_Viking, hero.CLSID);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Draining));
                Check(hero, 30, 28, 1);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Check(hero, 30, 28, 1);
                Assert.IsNull(hero.FindItem(Ring));
                ring = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(Ring).GUID);
                Assert.AreEqual(hero.Location, ring.Location);
                Assert.AreEqual(ItemState.is_Cursed, ring.State);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, ring.UID);
                Check(hero, 30, 28, 1);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, ring.UID);
                Assert.IsTrue(ring.InUse);
                Check(hero, 29, 28, 2);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // #144. Effects run in reverse order. Test venom both before and
        // after the request to restore the original body and inventory.
        [Test]
        public void LethalPoisonOnInsanityExpiry_DoesNotReviveOrDuplicateDroppedRing()
        {
            foreach (bool poisonFirst in new[] { false, true })
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Strength = 8;
                var ring = Supply(hero, Ring);
                hero.WearItem(ring);
                TestWorld.RunTurns(game, 5);
                Check(hero, 29, 29, 1);
                hero.HPCur = 1;
                void Poison() => hero.AddEffect(EffectID.eid_Poisoned, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
                if (!poisonFirst) Poison();
                hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
                if (poisonFirst) Poison();
                hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                game.ProcessGameStep();
                CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                Assert.AreEqual(CreatureState.Dead, hero.State);
                Assert.IsFalse(hero.Prowling);
                Assert.IsNull(hero.ProwlImage);
                Assert.IsNull(hero.FindItem(Ring));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Draining));
                Assert.IsFalse(ring.InUse);
                Assert.GreaterOrEqual(hero.CurrentField.Items.IndexOf(ring), 0);
                int dropped = 0;
                for (int i = 0; i < hero.CurrentField.Items.Count; i++)
                    if (hero.CurrentField.Items[i].Entry.Sign == Ring) dropped++;
                Assert.AreEqual(1, dropped);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void InsanityExpiry_DoesNotRefundUsedSecondLife()
        {
            foreach (var (lives, hits) in new[] { (1, 0), (1, 1), (2, 1), (2, 2) })
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Strength = 8;
                for (int i = 0; i < lives; i++) hero.UseItem(Supply(hero, "Potion_SecondLife"), null);
                hero.WearItem(Supply(hero, Ring));
                TestWorld.RunTurns(game, 5);
                hero.HPCur = 1;
                hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
                hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                for (int i = 0; i < hits; i++) hero.ApplyDamage(1, DamageKind.Physical, null, "");
                game.ProcessGameStep();
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.IsFalse(hero.Prowling);
                Check(hero, 28, 1, 1);
                for (int i = hits; i < lives; i++) {
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                    hero.ApplyDamage(1, DamageKind.Physical, null, "");
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                }
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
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
