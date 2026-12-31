using System;
using System.Linq;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core.Body;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class FumeRecoveryTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static int Eyes(Player hero)
        {
            return hero.Body.Parts.Count(p => p.Type == (int)BodypartType.bp_Eye && p.State == Bodypart.STATE_NORMAL);
        }

        private static void CheckRings(Player hero)
        {
            var fingers = hero.Body.Parts.Where(p => p.Type == (int)BodypartType.bp_Finger).ToArray();
            Assert.AreEqual(11, fingers.Length);
            Assert.AreEqual(11, fingers.Select(p => p.Item).Distinct().Count());
            foreach (var finger in fingers) {
                var ring = (Item)finger.Item;
                Assert.IsNotNull(ring);
                Assert.IsTrue(ring.InUse);
                Assert.AreSame(hero, ring.Owner);
                Assert.AreSame(finger, hero.Body.GetOccupiedPart(ring));
            }
            Assert.IsFalse(hero.HasAffect(EffectID.eid_Ice));
            var spare = hero.FindItem("Ring_Regeneration");
            Assert.IsNotNull(spare);
            Assert.IsFalse(spare.InUse);
            Assert.IsFalse(hero.CanBeUsed(spare));
        }

        [Test]
        public void InjuredEye_CureOrFumePreservesTheExtraRingAcrossReload()
        {
            foreach (bool useFume in new[] { false, true })
            using (new SeededEngine(79)) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using var game = TravelTests.Load();
                var hero = game.Player;
                var fume = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("WeirdFume").GUID);
                using (new SeededEngine(5)) fume.Brain.Attack(hero, false);
                for (int i = 0; i < 10; i++) {
                    var ring = TestWorld.SpawnItem(hero, i == 9 ? "Ring_Insulation" : "Ring_Ashes", 1, true);
                    ring.State = ItemState.is_Normal;
                    hero.WearItem(ring);
                }
                TestWorld.SpawnItem(hero, "Ring_Regeneration", 1, true);
                // Stage the physical injury and the independent effect. The Kalvin
                // currently has no eye-plucking skill. Isolate each remedy from AI turns.
                hero.Body.Parts.First(p => p.Type == (int)BodypartType.bp_Eye).State = Bodypart.STATE_DESTROYED;
                AnatomyCombatProbe.AddMissingEyesEffect(hero);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(1, Eyes(hero));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_EyesMissing));
                CheckRings(hero);

                if (useFume) {
                    var attacker = game.FindCreature(game.FindDataEntry("WeirdFume").GUID);
                    Assert.IsTrue(attacker.IsNear(hero.Location));
                    using (new SeededEngine(2)) attacker.Brain.Attack(hero, false);
                    Assert.AreEqual(2, Eyes(hero));
                } else {
                    var cure = hero.FindItem("Potion_Curing");
                    cure.State = ItemState.is_Blessed;
                    hero.UseItem(cure, null);
                    Assert.IsNull(hero.FindItem("Potion_Curing"));
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_EyesMissing));
                }

                // Compare the snapshot with the actual result. Do not prescribe how
                // growth and the EyesMissing effect should interact.
                int eyes = Eyes(hero);
                bool missing = hero.Effects.FindEffectByID(EffectID.eid_EyesMissing) != null;
                Console.WriteLine("{0}: {1} normal eyes, EyesMissing={2}", useFume ? "Fume" : "Blessed Curing", eyes, missing);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(eyes, Eyes(hero));
                Assert.AreEqual(missing, hero.Effects.FindEffectByID(EffectID.eid_EyesMissing) != null);
                CheckRings(hero);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
