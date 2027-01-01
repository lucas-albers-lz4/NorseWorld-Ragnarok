using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using ZRLib.Map;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class BlindSightTests
    {
        [Test]
        public void RedMushroom_HidesVisibleGuardOnEatingTurn() => CheckView(null);

        [Test]
        public void Curing_RestoresFacingViewOnDrinkingTurn() => CheckView("Potion_Curing");

        [Test]
        public void BlindnessExpiry_RestoresFacingViewOnLastTick() => CheckView("FoodRation");

        [Test]
        public void SecondDoseExtendsBlindnessButBothExpireWithoutCuring()
        {
            using var seed = new SeededEngine(69);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            hero.Satiety = 2000;
            int left = 0;
            foreach (string sign in new[] { "RedMushroom", "Potion_Blindness" }) {
                var dose = TestWorld.SpawnItem(hero, sign, 1, true);
                dose.State = ItemState.is_Normal;
                Act(game, CreatureAction.caItemUse, dose.UID);
                int now = hero.Effects.FindEffectByID(EffectID.eid_Blindness).Duration;
                Assert.That(now - left, Is.InRange(49, 199));
                left = now;
            }
            int turn = hero.Turn;
            for (int i = 0; i < left; i++) {
                Assert.IsTrue(hero.Blindness);
                Act(game, CreatureAction.caWait, 0);
            }
            Assert.IsFalse(hero.Blindness);
            Assert.AreEqual(turn + left, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CheckView(string recovery)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            using var seed = new SeededEngine(69);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using var game = TravelTests.Load();
            ((TestHost)GlobalVars.nwrHost).CircularFOV = false;
            var hero = game.Player;
            Act(game, CreatureAction.caMove, Directions.DtSouthEast);
            var guard = hero.CurrentField.AddCreature(35, 13, GlobalVars.cid_Guardsman);
            guard.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 50, "");
            Sight(true);
            Consume("RedMushroom");
            Assert.IsTrue(hero.Blindness);
            if (recovery == null) {
                Sight(false);
            } else {
                // Start recovery with a freshly calculated blind view, independent
                // of whether eating the mushroom refreshed it in the first place.
                game.SaveGame(slot);
                game.LoadGame(slot);
                hero = game.Player;
                guard = (NWCreature)hero.CurrentField.FindCreature(35, 13);
                Sight(false);
                // Shorten only the timer. A ration advances the final tick without
                // granting sight, changing direction or refreshing the view itself.
                if (recovery == "FoodRation") hero.Effects.FindEffectByID(EffectID.eid_Blindness).Duration = 1;
                int formation = ((LeaderBrain)hero.Brain).Dir;
                Consume(recovery);
                Assert.IsFalse(hero.Blindness);
                Assert.AreEqual(formation, ((LeaderBrain)hero.Brain).Dir);
                Sight(true);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void Consume(string sign)
            {
                var item = hero.FindItem(sign) ?? TestWorld.SpawnItem(hero, sign, 1, true);
                item.State = ItemState.is_Normal;
                Act(game, CreatureAction.caItemUse, item.UID);
            }

            void Sight(bool visible)
            {
                var field = hero.CurrentField;
                Assert.AreEqual(Directions.DtSouthEast, hero.LastDir);
                Assert.AreSame(guard, field.FindCreature(35, 13));
                Assert.IsFalse(field.GetTile(33, 11).HasState(BaseTile.TS_SEEN), "behind");
                var ahead = field.GetTile(35, 13);
                Assert.AreEqual(visible, game.IsCreatureVisible(guard, ahead), "guard ahead");
                Assert.AreEqual(visible, ahead.HasState(BaseTile.TS_SEEN), "terrain ahead");
            }
        }
    }
}
