using System;
using System.Linq;
using System.Reflection;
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

        [Test]
        public void WeirdFumeGrowth_StopsBeforeTheSavedPartCountWraps()
        {
            using (var game = LoadGame(true)) {
                var hero = game.Player;
                var fume = PlaceFume(game);
                while (hero.Body.Parts.Count < byte.MaxValue - 1)
                    hero.Body.AddPart((int)BodypartType.bp_Finger);
                Envelop(fume, hero, 2, RS.rs_EyeGrow);
                Assert.AreEqual(255, hero.Body.Parts.Count);

                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                foreach (int seed in new[] { 2, 5 }) {
                    messages.Clear();
                    using (new SeededEngine(seed)) fume.Brain.Attack(hero, false);
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_WeirdFumeEnvelops));
                    CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_EyeGrow));
                    CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_FingerGrow));
                    Assert.AreEqual(255, hero.Body.Parts.Count);
                }
                game.SaveGame(Slot);
                // Bypass normal growth. A failed save must leave the good slot readable.
                hero.Body.AddPart((int)BodypartType.bp_Finger);
                Assert.Throws<System.IO.InvalidDataException>(() => game.SaveGame(Slot));
            }
            using (var game = LoadGame(false)) {
                Assert.AreEqual(255, game.Player.Body.Parts.Count);
                Assert.AreEqual((int)BodypartType.bp_Eye, game.Player.Body.Parts[254].Type);
            }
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

        // BODY-04, Strategy Guide pp. 12 and 48. Consecutive growth attacks cross both reported limits.
        [Test]
        public void WeirdFumeGrowth_CrossesFingerAndEyeThresholdsAndSurvivesReload()
        {
            string beforeSave;
            using (var game = LoadGame(fromFixture: true)) {
                Player player = game.Player;
                var fume = PlaceFume(game);
                AnatomyCombatProbe.ConfigureAttacker(player);
                using (var combat = new AnatomyCombatProbe(game)) {
                    Assert.AreEqual("10/2/false/0/57/55", combat.Snapshot(player));
                    for (int fingers = 11; fingers <= 17; fingers++) {
                        Envelop(fume, player, 5, RS.rs_FingerGrow);
                        CheckAnatomy(player, BodypartType.bp_Finger, fingers, RS.rs_Fingers);
                    }

                    CheckCombat(combat, player, 2, false);
                    for (int eyes = 3; eyes <= 6; eyes++) {
                        Envelop(fume, player, 2, RS.rs_EyeGrow);
                        CheckAnatomy(player, BodypartType.bp_Eye, eyes, RS.rs_Eyes);
                        if (eyes >= 5) CheckCombat(combat, player, eyes, false);
                    }

                    AnatomyCombatProbe.AddMissingEyesEffect(player);
                    beforeSave = CheckCombat(combat, player, 6, true);
                }
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }

            using (var loaded = LoadGame(fromFixture: false))
            using (var combat = new AnatomyCombatProbe(loaded)) {
                Player player = loaded.Player;
                CheckAnatomy(player, BodypartType.bp_Finger, 17, RS.rs_Fingers);
                CheckAnatomy(player, BodypartType.bp_Eye, 6, RS.rs_Eyes);
                Assert.AreEqual(beforeSave, CheckCombat(combat, player, 6, true));
                AnatomyCombatProbe.DestroyEyeParts(player);
                CheckCombat(combat, player, 0, true);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static string CheckCombat(AnatomyCombatProbe combat, Player player, int eyes, bool missingEyes)
        {
            string state = combat.Snapshot(player);
            Console.WriteLine("BODY-04 fingers/normal eyes/EyesMissing/armor/melee/bow: " + state);
            Assert.AreEqual("17/" + eyes + "/" + (missingEyes ? "true" : "false") + "/0/57/55", state);
            return state;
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

    // Read the score used by AttackTo without applying damage or training combat abilities.
    internal sealed class AnatomyCombatProbe : IDisposable
    {
        private static readonly MethodInfo Attack = typeof(NWCreature).GetMethod("CalcAttackInfo",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly NWCreature target;
        private readonly Item mace;
        private readonly Item bow;
        private readonly Item arrow;

        public AnatomyCombatProbe(NWGameSpace game)
        {
            target = new NWCreature(game, null) { CLSID = game.FindDataEntry("Rat").GUID, ArmorClass = 0 };
            target.SetAbility(AbilityID.Ab_Parry, 20);
            mace = Stock(game, "Mace", 0);
            bow = Stock(game, "LongBow", 2);
            arrow = Stock(game, "Arrow", 3);
        }

        private static Item Stock(NWGameSpace game, string sign, int bonus)
        {
            return new Item(game, null) {
                CLSID = game.FindDataEntry(sign).GUID, State = ItemState.is_Normal, Count = 1, Bonus = bonus
            };
        }

        public static void ConfigureAttacker(Player player)
        {
            player.ToHit = 55;
            player.Strength = 16;
            player.Luck = 10;
            player.Level = 1;
            player.SetAbility(AbilityID.Ab_BluntWeapon, 40);
            player.SetAbility(AbilityID.Ab_LongBow, 40);
        }

        public string Snapshot(Player player)
        {
            return CountParts(player, BodypartType.bp_Finger) + "/" + CountParts(player, BodypartType.bp_Eye)
                + "/" + (player.Effects.FindEffectByID(EffectID.eid_EyesMissing) != null ? "true" : "false")
                + "/" + target.ArmorClass + "/" + HitChance(player, AttackKind.Melee, mace, null)
                + "/" + HitChance(player, AttackKind.Shoot, bow, arrow);
        }

        private static int CountParts(Player player, BodypartType type)
        {
            return player.Body.Parts.Count(part => part.Type == (int)type && part.State == Bodypart.STATE_NORMAL);
        }

        public static void AddMissingEyesEffect(Player player)
        {
            player.AddEffect(EffectID.eid_EyesMissing, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
        }

        public static void DestroyEyeParts(Player player)
        {
            foreach (var part in player.Body.Parts.Where(part => part.Type == (int)BodypartType.bp_Eye)) {
                part.State = Bodypart.STATE_DESTROYED;
            }
        }

        private int HitChance(Player player, AttackKind kind, Item weapon, Item projectile)
        {
            object info = Attack.Invoke(player, new object[] { kind, target, weapon, projectile });
            return (int)info.GetType().GetField("ToHit").GetValue(info);
        }

        public void Dispose()
        {
            arrow.Dispose();
            bow.Dispose();
            mace.Dispose();
            target.Dispose();
        }
    }
}
