using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MoralityDisplayTests
    {
        [Test]
        public void CharacterSheetDistinguishesAllFourMoralityBands()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            foreach (var (score, label) in new[] {
                (100, RS.rs_MoralityHigh), (50, RS.rs_MoralityHigh),
                (49, RS.rs_MoralityAverage), (1, RS.rs_MoralityAverage),
                (0, RS.rs_MoralityLow), (-49, RS.rs_MoralityLow),
                (-50, RS.rs_MoralityAbsent), (-128, RS.rs_MoralityAbsent)
            }) {
                game.Player.Morality = (sbyte)score;
                Assert.AreEqual(BaseLocale.GetStr(label), game.Player.GetMoralityName(), score.ToString());
            }
            game.SaveGame(9);
            game.LoadGame(9);
            Assert.AreEqual(-128, game.Player.Morality);
            Assert.AreEqual(BaseLocale.GetStr(RS.rs_MoralityAbsent), game.Player.GetMoralityName());
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
