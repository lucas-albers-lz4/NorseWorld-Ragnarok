using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class LavaStrikeTests
    {
        [Test]
        public void ThirdDiagonalIsInReachButFourthAndReaderAreExcluded()
        {
            foreach (bool confused in new[] { false, true }) {
                foreach (var (reader, blocked) in new[] { (3, false), (3, true), (4, false), (0, false) }) {
                    bool reachesCorner = reader == 3 && !blocked;
                    int distant = reader + 4;
                    using var seed = new SeededEngine(58);
                    string root = AppDomain.CurrentDomain.BaseDirectory;
                    using var game = HarnessBootstrap.Init(root);
                    const int slot = SaveLoadScenarios.TestSlot;
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var field = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
                    for (int y = 0; y <= distant; y++) {
                        for (int x = 0; x <= distant; x++) {
                            var tile = field.GetTile(x, y);
                            tile.Background = (ushort)(x == y && (x == reader || x == distant || (x == 0 && !blocked))
                                ? PlaceID.pid_Grass : PlaceID.pid_Rock);
                            tile.Foreground = PlaceID.pid_Undefined;
                        }
                    }
                    Assert.IsNull(field.FindCreature(0, 0));
                    Assert.IsNull(field.FindCreature(reader, reader));
                    hero.TransferTo(GlobalVars.Layer_Asgard, 0, 0, reader, reader, StaticData.MapArea, true, false);
                    if (confused)
                        hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                    var scroll = TestWorld.SpawnItem(hero, "Scroll_LavaStrike", 1, true);
                    scroll.State = ItemState.is_Normal;
                    int turn = hero.Turn;
                    int hp = hero.HPCur;
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    Assert.IsNull(hero.FindItem("Scroll_LavaStrike"));
                    Assert.AreEqual(turn + 1, hero.Turn);
                    int rocks = Check();
                    game.SaveGame(slot);
                    game.LoadGame(slot);
                    hero = game.Player;
                    field = hero.CurrentField;
                    Assert.AreEqual(rocks, Check());

                    int Check()
                    {
                        Assert.AreEqual(hp, hero.HPCur);
                        Assert.AreEqual(confused, hero.Confused);
                        Assert.AreEqual(PlaceID.pid_Grass, field.GetTile(reader, reader).BackBase);
                        Assert.AreEqual(PlaceID.pid_Grass, field.GetTile(distant, distant).BackBase);
                        Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(reader, reader).Foreground);
                        Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(distant, distant).Foreground);
                        Assert.AreEqual(!reachesCorner || confused ? PlaceID.pid_Undefined : PlaceID.pid_LavaPool,
                            field.GetTile(0, 0).Foreground);
                        int count = 0;
                        for (int i = 0; i < field.Items.Count; i++) {
                            var item = field.Items[i];
                            if (item.Entry.Sign != "BlueRock") continue;
                            Assert.AreEqual(0, item.PosX);
                            Assert.AreEqual(0, item.PosY);
                            count += item.Count;
                        }
                        if (confused && reachesCorner) Assert.That(count, Is.InRange(2, 5));
                        else Assert.AreEqual(0, count);
                        return count;
                    }
                }
            }
        }
    }
}
