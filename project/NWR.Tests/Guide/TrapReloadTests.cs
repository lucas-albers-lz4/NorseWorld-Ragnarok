using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class TrapReloadTests
    {
        static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        [Test]
        public void RestoringADistantCreatureDoesNotFireItsTrapOrReportDamageToTheHero()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            Assert.AreNotSame(game.Player.CurrentField, field);
            field.Creatures.Clear();
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            var rat = field.AddCreature(10, 10, game.FindDataEntry("Rat").GUID);
            rat.HPCur = 1;
            field.AddTrap(10, 10, PlaceID.pid_FireTrap, false);
            game.SaveGame(9);
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            game.LoadGame(9);

            string flames = BaseLocale.GetStr(RS.rs_YouEngulfedInFlames);
            CollectionAssert.DoesNotContain(messages, flames);
            field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            rat = (NWCreature)field.FindCreature(10, 10);
            Assert.AreEqual(CreatureState.Alive, rat.State);
            Assert.AreEqual(1, rat.HPCur);
            Assert.IsFalse(((NWTile)field.GetTile(10, 10)).Trap_Discovered);
            // Normal tile checks still apply the same lethal hazard.
            rat.CheckTile(true);
            CollectionAssert.Contains(messages, flames);
            Assert.AreEqual(CreatureState.Dead, rat.State);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void RestoringTheHeroLeavesAnArrowTrapArmedUntilActualEntry()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            int hp = hero.HPCur, turn = hero.Turn;
            hero.CurrentField.AddTrap(33, 11, PlaceID.pid_ArrowTrap, false);
            game.SaveGame(9);
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            game.LoadGame(9);

            string arrow = BaseLocale.GetStr(RS.rs_YouveWoundedByTheArrow);
            CollectionAssert.DoesNotContain(messages, arrow);
            hero = game.Player;
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(hp, hero.HPCur);
            Assert.IsTrue(hero.CurrentField.IsTrap(33, 11));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
            Assert.AreSame(hero, hero.CurrentField.FindCreature(33, 11));
            CollectionAssert.Contains(messages, arrow);
            Assert.Less(hero.HPCur, hp);
            Assert.IsFalse(hero.CurrentField.IsTrap(33, 11));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
