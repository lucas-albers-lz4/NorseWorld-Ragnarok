using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class VenomDrinkTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static void Drink(NWGameSpace game)
        {
            var hero = game.Player;
            Assert.IsNull(hero.FindItem("Vial"));
            var potion = TestWorld.SpawnItem(hero, "Potion_Venom", 1, true);
            potion.State = ItemState.is_Normal;
            // Keep the actual duration roll, including its first tick on the drinking turn.
            using (new SeededEngine(14)) game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
            Assert.AreEqual(TurnState.Done, game.TurnState);
            Assert.IsNull(hero.FindItem("Potion_Venom"));
            Assert.AreEqual(1, hero.FindItem("Vial").Count);
        }

        [Test]
        public void Venom_BlessingAndCurseKeepTheSameDeadlineRange()
        {
            int[] Rolls(ItemState state)
            {
                using var seed = new SeededEngine(77);
                var rolls = new int[3000];
                for (int i = 0; i < rolls.Length; ++i)
                    rolls[i] = Effect.GetDuration(EffectID.eid_Poisoned, state, true);
                return rolls;
            }

            using var game = Start();
            var normal = Rolls(ItemState.is_Normal);
            CollectionAssert.AreEqual(normal, Rolls(ItemState.is_Blessed));
            CollectionAssert.AreEqual(normal, Rolls(ItemState.is_Cursed));
            Array.Sort(normal);
            Assert.AreEqual(1, normal[0]);
            Assert.AreEqual(200, normal[^1]);
        }

        [Test]
        public void Venom_ExtraDosesKeepOneEarliestDeadline()
        {
            using var game = Start();
            var hero = game.Player;
            var id = EffectID.eid_Poisoned;
            int count = hero.Effects.Count;
            foreach (int turns in new[] { 50, 80, 5, 7 }) {
                hero.AddEffect(id, ItemState.is_Normal, EffectAction.ea_EachTurn, turns, "");
                Assert.AreEqual(count + 1, hero.Effects.Count);
                Assert.AreEqual(turns > 10 ? 50 : 5, hero.Effects.FindEffectByID(id).Duration);
            }
            hero.DoneEffect(id, null);
            Assert.AreEqual(count, hero.Effects.Count);
        }

        [Test]
        public void Venom_InsanityDoesNotRefundElapsedTurns()
        {
            using var seed = new SeededEngine(69);
            using var game = Start();
            var hero = game.Player;
            hero.AddEffect(EffectID.eid_Poisoned, ItemState.is_Normal, EffectAction.ea_EachTurn, 12, "");
            hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
            hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
            game.ProcessGameStep();
            Assert.IsFalse(hero.Prowling);
            Assert.AreEqual(11, hero.Effects.FindEffectByID(EffectID.eid_Poisoned).Duration);
        }

        [Test]
        public void Venom_CountsDownThroughReloadAndKillsOnFinalTick()
        {
            using (new SeededEngine(77))
            using (var game = Start()) {
                var hero = game.Player;
                var host = (TestHost)GlobalVars.nwrHost;
                int deaths = 0;
                host.OnPlayerDeath = () => deaths++;
                Assert.IsTrue(hero.HasAffect(EffectID.eid_Poisoned));
                Drink(game);
                var poison = hero.Effects.FindEffectByID(EffectID.eid_Poisoned);
                Assert.IsNotNull(poison);
                Assert.AreEqual(EffectAction.ea_EachTurn, poison.Action);
                Assert.IsNull(poison.Source);
                int duration = poison.Duration;
                Console.WriteLine("Venom rolled {0} turns", duration);
                Assert.Greater(duration, 2, "Seed must allow a save before the lethal tick");
                Assert.LessOrEqual(duration, 200);
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_ThatMayBeToxic));
                game.ProcessGameStep();
                Assert.AreEqual(duration - 1, poison.Duration);
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                Assert.IsNull(hero.FindItem("Potion_Venom"));
                Assert.AreEqual(1, hero.FindItem("Vial").Count);
                for (int elapsed = 1; elapsed < duration; elapsed++) {
                    FieldPlay.RequireControl(game);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(elapsed, hero.Turn);
                    poison = hero.Effects.FindEffectByID(EffectID.eid_Poisoned);
                    Assert.AreEqual(duration - elapsed, poison.Duration);
                    Assert.AreEqual(0, deaths);
                    game.DoPlayerAction(CreatureAction.caWait, 0);
                    game.ProcessGameStep();
                }
                Assert.AreEqual(CreatureState.Dead, hero.State);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                Assert.AreEqual(1, deaths);
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_KilledByDeadlyPotion));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ImmunityRing_ResistsTheDrinkWithoutLeavingLatentVenom()
        {
            using (new SeededEngine(77))
            using (var game = Start()) {
                var hero = game.Player;
                var ring = TestWorld.SpawnItem(hero, "Ring_Immunity", 1, true);
                ring.State = ItemState.is_Normal;
                game.DoPlayerAction(CreatureAction.caItemWear, ring.UID);
                game.ProcessGameStep();
                Assert.IsTrue(ring.InUse);
                Assert.IsFalse(hero.HasAffect(EffectID.eid_Poisoned));
                Drink(game);
                game.ProcessGameStep();
                Assert.AreEqual(2, hero.Turn);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                CollectionAssert.DoesNotContain(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_ThatMayBeToxic));
                game.DoPlayerAction(CreatureAction.caItemRemove, ring.UID);
                game.ProcessGameStep();
                Assert.IsTrue(hero.HasAffect(EffectID.eid_Poisoned));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                Assert.AreEqual(CreatureState.Alive, hero.State);
                FieldPlay.RequireControl(game);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
