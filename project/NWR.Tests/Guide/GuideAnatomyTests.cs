using System;
using System.Linq;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using ZRLib.Core.Body;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class GuideAnatomyTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace LoadGame(bool fromFixture)
        {
            var game = HarnessBootstrap.Init(Root);
            if (fromFixture) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            }
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok");
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
        }

        private static NWCreature PlaceFume(NWGameSpace game)
        {
            var fume = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("WeirdFume").GUID);
            Assert.IsTrue(fume.IsNear(game.Player.Location));
            return fume;
        }

        private static void Envelop(NWCreature fume, Player player, int seed, int growthMessage)
        {
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(seed)) {
                fume.Brain.Attack(player, false);
            }
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_WeirdFumeEnvelops));
            CollectionAssert.Contains(messages, BaseLocale.GetStr(growthMessage));
        }

        private static void CheckAnatomy(Player player, BodypartType type, int count, int diagnosisLabel)
        {
            Assert.AreEqual(count, player.Body.Parts.Count(part =>
                part.Type == (int)type && part.State == Bodypart.STATE_NORMAL));
            using (var diagnosis = new StringList()) {
                player.DiagnosisBody(diagnosis);
                Assert.GreaterOrEqual(diagnosis.IndexOf(BaseLocale.GetStr(diagnosisLabel) + " " + count), 0);
            }
        }

        private static Item SupplyRing(Player player, string sign)
        {
            var ring = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(ring, sign);
            ring.State = ItemState.is_Normal;
            return ring;
        }

        private static void CheckEleventhRing(Player player, Item ring)
        {
            Assert.IsNotNull(ring);
            Assert.IsTrue(ring.InUse);
            Assert.IsNotNull(player.Body.GetOccupiedPart(ring));
            Assert.AreEqual(11, player.Body.Parts.Count(part =>
                part.Type == (int)BodypartType.bp_Finger && part.Item is Item));
            Assert.IsFalse(player.HasAffect(EffectID.eid_Ice));
        }

        // Strategy Guide p. 48. An extra finger accommodates an extra ring.
        [Test]
        public void WeirdFumeFingerGrowth_AllowsEleventhRingAfterReload()
        {
            using (var game = LoadGame(fromFixture: true)) {
                Player player = game.Player;
                NWCreature fume = PlaceFume(game);
                var startingRing = player.FindItem("Ring_SoulTrapping");
                Assert.IsTrue(startingRing.InUse);
                for (int i = 0; i < 9; i++) {
                    var ring = SupplyRing(player, "Ring_Ashes");
                    player.WearItem(ring);
                    Assert.IsTrue(ring.InUse);
                }

                var extra = SupplyRing(player, "Ring_Insulation");
                Assert.IsFalse(player.CanBeUsed(extra));
                player.WearItem(extra);
                Assert.IsFalse(extra.InUse);
                Assert.IsTrue(player.HasAffect(EffectID.eid_Ice));

                Envelop(fume, player, 5, RS.rs_FingerGrow);
                CheckAnatomy(player, BodypartType.bp_Finger, 11, RS.rs_Fingers);
                Assert.IsTrue(player.CanBeUsed(extra));
                player.WearItem(extra);
                CheckEleventhRing(player, extra);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }

            using (var loaded = LoadGame(fromFixture: false)) {
                Player player = loaded.Player;
                CheckAnatomy(player, BodypartType.bp_Finger, 11, RS.rs_Fingers);
                var extra = player.FindItem("Ring_Insulation");
                CheckEleventhRing(player, extra);
                player.RemoveItem(extra);
                Assert.IsTrue(player.HasAffect(EffectID.eid_Ice));
                Assert.IsTrue(player.CanBeUsed(extra));
                player.WearItem(extra);
                CheckEleventhRing(player, extra);
            }
        }

        // Strategy Guide p. 48. Growth changes the number of eyes shown in Diagnosis.
        [Test]
        public void WeirdFumeEyeGrowth_RemainsInDiagnosisAfterReload()
        {
            using (var game = LoadGame(fromFixture: true)) {
                Player player = game.Player;
                Assert.AreEqual(2, player.Body.Parts.Count(part => part.Type == (int)BodypartType.bp_Eye));
                Envelop(PlaceFume(game), player, 2, RS.rs_EyeGrow);
                CheckAnatomy(player, BodypartType.bp_Eye, 3, RS.rs_Eyes);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }

            using (var loaded = LoadGame(fromFixture: false)) {
                CheckAnatomy(loaded.Player, BodypartType.bp_Eye, 3, RS.rs_Eyes);
            }
        }
    }
}
