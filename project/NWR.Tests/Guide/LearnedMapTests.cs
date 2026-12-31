using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Map;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class LearnedMapTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static void CheckMap(NWGameSpace game, bool mapped)
        {
            var field = game.Player.CurrentField;
            var stairs = (NWTile)field.GetTile(2, 2);
            var pit = (NWTile)field.GetTile(2, 3);
            Assert.AreEqual(PlaceID.pid_StairsDown, stairs.ForeBase);
            Assert.IsTrue(field.IsTrap(2, 3));
            Assert.AreEqual(mapped, stairs.HasState(BaseTile.TS_VISITED));
            Assert.AreEqual(mapped, pit.HasState(BaseTile.TS_VISITED));
            Assert.IsFalse(stairs.HasState(BaseTile.TS_SEEN));
            Assert.IsFalse(pit.Trap_Discovered);
        }

        [Test]
        public void BreleorAndKnowledge_OneSkillTurnMapsLikeANormalScrollAfterReload()
        {
            foreach (string source in new[] { "Scroll_Cartography", "Scroll_Knowledge", "DeadBody" })
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                bool learn = source != "Scroll_Cartography";
                using (var game = TravelTests.Load(Slot)) {
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    // Keep wandering villagers from independently revealing the pit.
                    for (int x = 1; x <= 3; x++)
                        for (int y = 1; y <= 4; y++) {
                            Assert.IsNull(field.FindCreature(x, y));
                            field.GetTile(x, y).Foreground = PlaceID.pid_WallN;
                        }
                    field.GetTile(2, 2).Foreground = PlaceID.pid_StairsDown;
                    field.GetTile(2, 3).Foreground = PlaceID.pid_PitTrap;
                    foreach (int y in new[] { 2, 3 }) field.GetTile(2, y).ExcludeState(BaseTile.TS_VISITED);
                    CheckMap(game, false);
                    Assert.AreEqual(0, hero.GetSkill(SkillID.Sk_Cartography));
                    var item = TestWorld.SpawnItem(hero, source, 1, true);
                    item.State = ItemState.is_Normal;
                    if (source == "DeadBody") {
                        var body = new NWCreature(game, null);
                        body.InitEx(game.FindDataEntry("Breleor").GUID, true, false);
                        body.State = CreatureState.Dead;
                        item.Contents.Add(body);
                    }
                    // Seed 11 selects Cartography in the Knowledge table.
                    using (new SeededEngine(11))
                        game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
                    game.ProcessGameStep();
                    Console.WriteLine("{0} turn {1} skill {2}", source, hero.Turn, hero.GetSkill(SkillID.Sk_Cartography));
                    Assert.AreEqual(-1, hero.Items.IndexOf(item));
                    Assert.AreEqual(1, hero.Turn);
                    Assert.AreEqual(learn ? 1 : 0, hero.GetSkill(SkillID.Sk_Cartography));
                    CheckMap(game, !learn);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load(Slot)) {
                    CheckMap(game, !learn);
                    Assert.AreEqual(learn ? 1 : 0, game.Player.GetSkill(SkillID.Sk_Cartography));
                    if (learn) {
                        game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Cartography);
                        game.ProcessGameStep();
                        Assert.AreEqual(2, game.Player.Turn);
                        CheckMap(game, true);
                        game.SaveGame(Slot);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load(Slot)) {
                    CheckMap(game, true);
                    Assert.AreEqual(learn ? 2 : 1, game.Player.Turn);
                }
            }
        }
    }
}
