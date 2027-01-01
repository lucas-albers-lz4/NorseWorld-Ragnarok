using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Guide.DeadlyMealTests;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class WightMealTests
    {
        // Guide p. 26 describes severe damage. Measure before passive recovery
        // to distinguish a maximum change from an ordinary damaging attack.
        [Test]
        public void WightHalvesMaximumAndFillsItEvenForAnInjuredHero()
        {
            using var seed = new SeededEngine(58);
            foreach (int hp in new[] { 30, 1 }) {
                using var game = Start();
                var hero = game.Player;
                hero.HPMax = 30;
                hero.HPCur = hp;
                int xp = hero.Experience;
                Eat(game, "Wight", 6);
                Assert.AreEqual(15, hero.HPMax);
                Assert.AreEqual(15, hero.HPCur);
                hero = Reload(game, CreatureState.Alive);
                Assert.AreEqual(15, hero.HPMax_Renamed);
                Assert.AreEqual(15, hero.HPCur);
                Assert.AreEqual(xp, hero.Experience);
            }
        }

        [Test]
        public void WightKillsBelowFourMaximumDespiteSecondLife()
        {
            using var seed = new SeededEngine(58);
            foreach (int max in new[] { 4, 3, 1 }) {
                using var game = Start();
                var hero = game.Player;
                var life = TestWorld.SpawnItem(hero, "Potion_SecondLife", 1, true);
                Act(game, CreatureAction.caItemUse, life.UID);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                hero.HPMax = hero.HPCur = max;
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                messages.Clear();
                Eat(game, "Wight", 6);
                Assert.AreEqual(max / 2, hero.HPCur);
                Assert.AreEqual(max / 2, hero.HPMax);
                Assert.AreEqual(max < 4, messages.Contains(BaseLocale.GetStr(RS.rs_Starved)));
                hero = Reload(game, max < 4 ? CreatureState.Dead : CreatureState.Alive);
                Assert.AreEqual(max / 2, hero.HPMax_Renamed);
                Assert.AreEqual(max / 2, hero.HPCur);
                if (max == 4) Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
            }
        }

        [Test]
        public void WraithGrantsOneExperienceAndOnlyLevelUpRaisesMaximumAndHeals()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            const int nextLevel = 28; // Slot 8 starts at level zero.
            Assert.AreEqual(0, hero.Level);
            hero.Experience = nextLevel - 2;
            hero.HPCur = 1;
            int max = hero.HPMax_Renamed;
            Eat(game, "Wraith", 6);
            Assert.AreEqual(nextLevel - 1, hero.Experience);
            Assert.AreEqual(1, hero.HPCur);
            Assert.AreEqual(max, hero.HPMax);
            hero = Reload(game, CreatureState.Alive);
            Assert.AreEqual(0, hero.Level);
            Assert.AreEqual(nextLevel - 1, hero.Experience);
            Assert.AreEqual(max, hero.HPMax_Renamed);
            Assert.Less(hero.HPCur, max);

            Eat(game, "Wraith", 6);
            int raised = hero.HPMax;
            Assert.That(raised - max, Is.InRange(7, 11));
            Assert.AreEqual(raised, hero.HPCur);
            hero = Reload(game, CreatureState.Alive);
            Assert.AreEqual(nextLevel, hero.Experience);
            Assert.AreEqual(1, hero.Level);
            Assert.AreEqual(raised, hero.HPMax_Renamed);
            Assert.AreEqual(raised, hero.HPCur);
        }
    }
}
