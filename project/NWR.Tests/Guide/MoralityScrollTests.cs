using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MoralityScrollTests
    {
        [Test]
        public void Extinction_PenaltyStopsAtMinimumInsteadOfRewardingTheReader()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            // A 15-point penalty from here falls one below the signed byte range.
            hero.Morality = -114;
            var race = game.FindDataEntry("Rat");
            Assert.AreEqual(VolatileState.None, game.GetVolatileState(race.GUID));
            var scroll = TestWorld.SpawnItem(hero, "Scroll_Extinction", 1, true);
            scroll.State = ItemState.is_Normal;
            game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            Assert.IsNotNull(host.PendingInput);
            Assert.AreEqual(-114, hero.Morality);
            host.Answer(race.Name);
            Assert.IsNull(host.PendingInput);
            Assert.AreEqual(VolatileState.Extincted, game.GetVolatileState(race.GUID));
            Assert.IsNull(hero.FindItem("Scroll_Extinction"));
            CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_MoraleLowered));
            Assert.AreEqual(sbyte.MinValue, hero.Morality);

            game.ProcessGameStep();
            Assert.AreEqual(1, hero.Turn);
            Assert.AreEqual(GlobalVars.Layer_Niflheim, hero.LayerID);
            game.SaveGame(slot);
            game.LoadGame(slot);
            Assert.AreEqual(sbyte.MinValue, game.Player.Morality);
            Assert.AreEqual(VolatileState.Extincted, game.GetVolatileState(race.GUID));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
