using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // G23, guide pp. 60–61. Stage arrival and musical training, but use
    // the generated artifact and real pickup, targeted escape and save actions.
    [TestFixture]
    public class LostArtifactExitTests
    {
        internal static Item FindArtifact(NWGameSpace game, int land, out NWField source)
        {
            source = null;
            Item found = null;
            for (int i = 0; i < game.LayersCount; i++) {
                var layer = game.GetLayer(i);
                for (int y = 0; y < layer.H; y++)
                    for (int x = 0; x < layer.W; x++) {
                        var field = layer.GetField(x, y);
                        if (field.LandID != land) continue;
                        for (int j = 0; j < field.Items.Count; j++) {
                            var item = field.Items[j];
                            if (Array.IndexOf(LostArtifactGenerationTests.Lost, item.Entry.Sign) < 0) continue;
                            Assert.IsNull(found, "Multiple lost artifacts in one land");
                            found = item;
                            source = field;
                        }
                    }
            }
            return found;
        }

        private static void Extract(bool muspelheim)
        {
            using var seed = new SeededEngine(60);
            string sign;
            int turn;
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                game.InitBegin();
                game.SelectHero("Viking", "Collector");
                game.InitEnd();
                var hero = game.Player;
                var village = hero.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Village, village.LandID);
                Assert.IsTrue(village.Visited);
                var instrument = TestWorld.SpawnItem(hero, "GlassOcarina", 1, true);
                instrument.State = ItemState.is_Normal;
                hero.SetAbility(AbilityID.Ab_MusicalAcuity, 1);

                int land = muspelheim ? GlobalVars.Land_Muspelheim : GlobalVars.Land_Crypt;
                var relic = FindArtifact(game, land, out var source);
                Assert.IsNotNull(relic);
                sign = relic.Entry.Sign;
                Assert.AreEqual(1, relic.Count);
                Assert.AreEqual(0, QuestAcquisitionTests.CountItems(hero, sign));
                int x = relic.PosX, y = relic.PosY;
                Assert.IsTrue(hero.CanMove(source, x, y));
                Assert.IsNull(source.FindCreature(x, y));
                Assert.IsNull(source.FindGate(x, y));

                // Isolate extraction from random combat and the fatal spread of
                // neighboring lava during pickup. Leave the relic tile untouched.
                source.Creatures.Clear();
                if (muspelheim) {
                    for (int j = y - 1; j <= y + 1; j++)
                        for (int i = x - 1; i <= x + 1; i++) {
                            var tile = source.GetTile(i, j);
                            if (tile != null && tile.BackBase == PlaceID.pid_Lava)
                                tile.Background = PlaceID.pid_Ground;
                        }
                }
                hero.TransferTo(source.Layer.EntryID, source.Coords.X, source.Coords.Y, x, y,
                    StaticData.MapArea, true, false);
                Assert.AreSame(source, hero.CurrentField);
                turn = hero.Turn;
                QuestAcquisitionTests.Collect(hero, relic);
                Assert.AreSame(relic, hero.FindItem(sign));
                FieldPlay.RequireControl(game);
                game.DoPlayerAction(CreatureAction.caItemUse, instrument.UID);
                ((TestHost)GlobalVars.nwrHost).AnswerLand(village.LandID);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 2, hero.Turn);
                Assert.AreSame(village, hero.CurrentField);
                Assert.AreSame(relic, hero.FindItem(sign));
                Console.WriteLine("{0} recovered from {1} {2} at {3},{4}", sign, source.LandEntry.Sign,
                    source.Coords, x, y);
                game.SaveGame(SaveLoadScenarios.TestSlot);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual(turn + 2, hero.Turn);
                Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, sign));
                Assert.AreSame(hero, hero.FindItem(sign).Owner);
                int land = muspelheim ? GlobalVars.Land_Muspelheim : GlobalVars.Land_Crypt;
                Assert.IsNull(FindArtifact(game, land, out _), "Artifact respawned after reload");
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void GeneratedCryptArtifact_ReturnsToVillageByGlassOcarinaAndReloads()
        {
            Extract(false);
        }

        [Test]
        public void GeneratedMuspelheimArtifact_ReturnsToVillageByGlassOcarinaAndReloads()
        {
            Extract(true);
        }
    }
}
