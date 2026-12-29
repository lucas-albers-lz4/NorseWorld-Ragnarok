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

        // Advance only the wounded player. Another fume attack would change
        // the comparison. The fixture has no other regeneration sources.
        private static int HealingPerTurn(Player player)
        {
            player.HPCur = 3;
            player.DoTurn();
            return player.HPCur - 3;
        }

        [Test]
        public void WishForRegeneration_ExtraFingerStacksHealingUntilRingsAreRemoved()
        {
            int baseline, single, both;
            using (new SeededEngine(48))
            using (var game = LoadGame(fromFixture: true)) {
                var player = game.Player;
                player.Strength = 20;
                Assert.IsTrue(player.FindItem("Ring_SoulTrapping").InUse);
                for (int i = 0; i < 8; i++) player.WearItem(SupplyRing(player, "Ring_Ashes"));
                baseline = HealingPerTurn(player);
                var first = SupplyRing(player, "Ring_Regeneration");
                player.WearItem(first);
                Assert.IsTrue(first.InUse);
                single = HealingPerTurn(player);
                Assert.Greater(single, baseline);

                var wand = TestWorld.SpawnItem(player, "Wand_Wishing", 1, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 1;
                var host = (TestHost)GlobalVars.nwrHost;
                player.UseItem(wand, null);
                Assert.IsNotNull(host.PendingInput);
                host.Answer(first.Entry.Name);
                Assert.AreEqual(0, wand.Bonus);
                Assert.IsNull(host.PendingInput);
                Item second = null;
                for (int i = 0; i < player.Items.Count; i++) {
                    var item = player.Items[i];
                    if (item.CLSID != first.CLSID || item == first) continue;
                    Assert.IsNull(second, "One wish should supply one extra ring");
                    second = item;
                }
                Assert.IsNotNull(second);
                Assert.IsFalse(player.CanBeUsed(second));
                Envelop(PlaceFume(game), player, 5, RS.rs_FingerGrow);
                player.WearItem(second);
                Assert.IsTrue(second.InUse);
                CheckAnatomy(player, BodypartType.bp_Finger, 11, RS.rs_Fingers);
                both = HealingPerTurn(player);
                Console.WriteLine("Regeneration at strength 20: {0}, {1}, {2} HP per turn", baseline, single, both);
                Assert.Greater(both, single);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }

            using (var game = LoadGame(fromFixture: false)) {
                var player = game.Player;
                var rings = player.Body.Parts.Select(part => part.Item as Item)
                    .Where(item => item != null && item.Entry.Sign == "Ring_Regeneration").ToArray();
                Assert.AreEqual(2, rings.Length);
                var spent = player.FindItem("Wand_Wishing");
                Assert.IsNotNull(spent);
                Assert.AreEqual(0, spent.Bonus);
                player.UseItem(spent, null);
                Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingInput);
                Assert.AreEqual(both, HealingPerTurn(player));
                player.RemoveItem(rings[0]);
                Assert.AreEqual(single, HealingPerTurn(player));
                player.RemoveItem(rings[1]);
                Assert.AreEqual(baseline, HealingPerTurn(player));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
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
