using System;
using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Creatures.Brain.Goals;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class TravelTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        // LAND-08. Insulation isolates Vanseril's melee from the Niflheim cold.
        // Supply the gear and stage the lane, the combatants and the potion timer.
        private static void ApproachVanseril(int ticks)
        {
            const int edge = StaticData.FieldWidth - 1, y = 9;
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var hero = game.Player;
                    var ring = TestWorld.SpawnItem(hero, "Ring_Insulation", 1, true);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, ring.UID);
                    Assert.IsTrue(ring.InUse);
                    Assert.IsFalse(hero.HasAffect(EffectID.eid_Ice));
                    TestWorld.SpawnItem(hero, "Potion_Invulnerability", 1, true);
                    QuestAcquisitionTests.DrinkProtection(game);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));

                    int layer = GlobalVars.Layer_Niflheim;
                    var west = game.GetField(layer, 1, 0);
                    var east = game.GetField(layer, 2, 0);
                    for (int dx = -1; dx <= 2; dx++) {
                        var field = dx <= 0 ? west : east;
                        int x = dx <= 0 ? edge + dx : dx - 1;
                        Assert.IsNull(field.FindCreature(x, y));
                        var tile = field.GetTile(x, y);
                        tile.Background = PlaceID.pid_Floor;
                        tile.Foreground = PlaceID.pid_Undefined;
                    }
                    var demon = game.FindCreature(GlobalVars.cid_Vanseril);
                    Assert.IsNull(west.FindCreature(edge, y - 1));
                    demon.TransferTo(layer, 1, 0, edge, y - 1, StaticData.MapArea, true, false);
                    hero.TransferTo(layer, 1, 0, edge - 1, y, StaticData.MapArea, true, false);
                    Assert.AreSame(demon, west.FindCreature(edge, y - 1));
                    Assert.AreSame(hero, west.FindCreature(edge - 1, y));
                    Assert.IsTrue(demon.IsEnemy(hero));
                    hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration = ticks;

                    int turn = hero.Turn, hp = hero.HPCur;
                    Assert.IsNull(hero.LastAttacker);
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtEast);
                    game.ProcessGameStep();
                    Assert.AreEqual(edge, hero.PosX);
                    Assert.AreSame(demon, hero.LastAttacker);
                    var effect = hero.Effects.FindEffectByID(EffectID.eid_Invulnerable);
                    if (ticks == 1) {
                        Assert.IsNull(effect);
                        Assert.AreEqual(CreatureState.Dead, hero.State);
                    } else {
                        Assert.AreEqual(CreatureState.Alive, hero.State);
                        Assert.AreEqual(hp, hero.HPCur);
                        Assert.AreEqual(turn + 1, hero.Turn);
                        Assert.AreEqual(1, effect.Duration);
                        game.SaveGame(Slot);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void Niflheim_RetreatPastVanserilOnLastProtectedTurn()
        {
            ApproachVanseril(1);
            ApproachVanseril(2);

            // Reload the surviving branch twice. Only the eastward step
            // leaves the demon's field before the next attack.
            foreach (bool retreat in new[] { false, true }) {
                using (new SeededEngine(69))
                using (var game = Load()) {
                    var hero = game.Player;
                    var demon = game.FindCreature(GlobalVars.cid_Vanseril);
                    var west = game.GetField(GlobalVars.Layer_Niflheim, 1, 0);
                    var east = game.GetField(GlobalVars.Layer_Niflheim, 2, 0);
                    const int edge = StaticData.FieldWidth - 1, y = 9;
                    Assert.AreSame(hero, west.FindCreature(edge, y));
                    Assert.AreSame(demon, west.FindCreature(edge, y - 1));
                    Assert.AreEqual(1, hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration);
                    Assert.IsTrue(hero.FindItem("Ring_Insulation").InUse);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
                    Assert.AreEqual(3, hero.Turn);
                    Assert.AreEqual(30, hero.HPCur);
                    Assert.IsNull(hero.LastAttacker);
                    if (retreat) {
                        Walk(game, Directions.DtEast, 1);
                        Assert.AreSame(hero, east.FindCreature(0, y));
                        Assert.IsNull(hero.LastAttacker);
                        Assert.AreSame(demon, west.FindCreature(edge, y - 1));
                        Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
                        Walk(game, Directions.DtEast, 1);
                        Assert.AreSame(hero, east.FindCreature(1, y));
                        Assert.AreEqual(CreatureState.Alive, hero.State);
                        Assert.AreEqual(30, hero.HPCur);
                        Assert.AreEqual(5, hero.Turn);
                    } else {
                        TestWorld.RunTurns(game, 1);
                        Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
                        Assert.AreSame(demon, hero.LastAttacker);
                        Assert.AreEqual(CreatureState.Dead, hero.State);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void OdinWalk_CrossesBesideAnEnemyBeforeFightingItInTheSameField()
        {
            const int x = 27, y = StaticData.FieldHeight - 1;
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var hero = game.Player;
                    int layer = GlobalVars.Layer_Midgard;
                    var south = game.GetField(layer, 3, 3);
                    var north = game.GetField(layer, 3, 2);
                    // Two short paths north. The scout normally tries northeast first.
                    for (int dx = 0; dx <= 1; dx++) {
                        for (int dy = 0; dy <= 2; dy++) {
                            var field = dy == 0 ? south : north;
                            int ty = dy == 0 ? 0 : y + 1 - dy;
                            Assert.IsNull(field.FindCreature(x + dx, ty));
                            var tile = field.GetTile(x + dx, ty);
                            tile.Background = PlaceID.pid_Grass;
                            tile.Foreground = PlaceID.pid_Undefined;
                        }
                    }
                    hero.TransferTo(layer, 3, 3, x, 0, StaticData.MapArea, true, false);
                    var weed = game.AddCreatureEx(layer, 3, 2, x + 1, y, game.FindDataEntry("Retchweed").GUID);
                    Assert.IsTrue(hero.IsEnemy(weed));
                    int turn = hero.Turn, hp = weed.HPCur;
                    OdinRoute.Walk(hero, north.GetLayerTileCoords(x + 1, y - 1));
                    Assert.AreEqual(turn + 2, hero.Turn);
                    Assert.AreSame(hero, north.FindCreature(x + 1, y - 1));
                    Assert.AreSame(weed, north.FindCreature(x + 1, y));
                    Assert.AreEqual(hp, weed.HPCur);

                    // Target the occupied square from the original side. It must
                    // remain reachable via a different crossing into this field.
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouthWest);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    Assert.AreSame(hero, south.FindCreature(x, 0));
                    OdinRoute.Walk(hero, north.GetLayerTileCoords(x + 1, y));
                    Assert.AreEqual(CreatureState.Dead, weed.State);
                    Assert.AreSame(hero, north.FindCreature(x + 1, y));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void CavePickup_LeavesAnEmptyPocketAndReloadsTheWandAcrossTheBoundary()
        {
            const int x = 27, y = StaticData.FieldHeight - 1;
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int charges, layer, ground;
                using (var game = Load()) {
                    var hero = game.Player;
                    layer = GlobalVars.Layer_Svartalfheim1;
                    var pocket = game.GetField(layer, 1, 2);
                    var north = game.GetField(layer, 1, 1);
                    // The only exit is a blind step north. Both diagonals hit walls.
                    for (int dx = -1; dx <= 1; dx++) {
                        pocket.GetTile(x + dx, 0).Foreground = PlaceID.pid_DungeonWall;
                        pocket.GetTile(x + dx, 1).Foreground = PlaceID.pid_DungeonWall;
                        north.GetTile(x + dx, y).Foreground = PlaceID.pid_DungeonWall;
                    }
                    pocket.GetTile(x, 0).Foreground = PlaceID.pid_Undefined;
                    north.GetTile(x, y).Foreground = PlaceID.pid_Undefined;
                    Assert.IsNull(pocket.FindCreature(x, 0));
                    Assert.IsNull(north.FindCreature(x, y));
                    Assert.IsNull(hero.FindItem("Wand_Displacement"));
                    hero.TransferTo(layer, 1, 2, x, 0, StaticData.MapArea, true, false);
                    Assert.AreSame(pocket, hero.CurrentField);
                    Assert.AreSame(hero, pocket.FindCreature(x, 0));
                    var wand = game.AddItemEx(layer, 1, 1, x, y, game.FindDataEntry("Wand_Displacement").GUID);
                    charges = wand.Bonus;
                    Assert.Greater(charges, 0);

                    CaveScout.Collect(game);
                    Assert.AreSame(north, hero.CurrentField);
                    Assert.AreSame(hero, north.FindCreature(x, y));
                    Assert.IsNull(pocket.FindCreature(x, 0));
                    Assert.AreSame(hero, wand.Owner);
                    ground = CaveScout.GroundCount(hero);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var hero = game.Player;
                    Assert.AreSame(hero, game.GetField(layer, 1, 1).FindCreature(x, y));
                    Assert.IsNull(game.GetField(layer, 1, 2).FindCreature(x, 0));
                    Assert.AreEqual(ground, CaveScout.GroundCount(hero));
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Wand_Displacement"));
                    var wand = hero.FindItem("Wand_Displacement");
                    Assert.AreSame(hero, wand.Owner);
                    Assert.AreEqual(charges, wand.Bonus);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void OccupiedFortressStairs_KeepBothOccupantsVisibleAfterReload()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int x, y;
                BSLib.ExtPoint position;
                using (var game = Load()) {
                    var player = game.Player;
                    player.TransferTo(GlobalVars.Layer_Asgard, 0, 0, 40, 11, StaticData.MapArea, true, false);
                    var stairs = player.CurrentField.FindGate(40, 11);
                    Assert.AreEqual(GlobalVars.Layer_GodsFortress, stairs.TargetLayer);
                    var fortress = game.GetField(stairs.TargetLayer, 0, 0);
                    x = stairs.TargetPos.X;
                    y = stairs.TargetPos.Y;
                    Assert.IsNull(fortress.FindCreature(x, y));
                    var rat = game.AddCreatureEx(stairs.TargetLayer, 0, 0, x, y, game.FindDataEntry("Rat").GUID);
                    Assert.AreSame(rat, fortress.FindCreature(x, y));

                    var origin = player.CurrentField;
                    var tiles = new ushort[3, 3];
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++) {
                        if (dx == 0 && dy == 0) continue;
                        var tile = fortress.GetTile(x + dx, y + dy);
                        tiles[dx + 1, dy + 1] = tile.Foreground;
                        tile.Foreground = PlaceID.pid_Tree;
                    }
                    int turn = player.Turn;
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtZenith);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, player.Turn);
                    Assert.AreSame(origin, player.CurrentField);
                    Assert.AreSame(player, origin.FindCreature(40, 11));
                    Assert.AreSame(rat, fortress.FindCreature(x, y));

                    for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++) {
                        if (dx != 0 || dy != 0) fortress.GetTile(x + dx, y + dy).Foreground = tiles[dx + 1, dy + 1];
                    }
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtZenith);
                    Assert.AreSame(fortress, player.CurrentField);
                    Assert.IsTrue(player.CanMove(fortress, player.PosX, player.PosY));
                    Assert.AreEqual(1, Math.Max(Math.Abs(player.PosX - x), Math.Abs(player.PosY - y)));
                    Assert.AreSame(rat, fortress.FindCreature(x, y), "Stair arrival displaced the rat");
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 2, player.Turn);
                    Assert.AreEqual(CreatureState.Alive, rat.State);
                    x = rat.PosX;
                    y = rat.PosY;
                    position = player.Location;
                    Assert.AreSame(rat, fortress.FindCreature(x, y));
                    game.SaveGame(Slot);
                }
                using (var game = Load()) {
                    var fortress = game.GetField(GlobalVars.Layer_GodsFortress, 0, 0);
                    Assert.AreEqual("Rat", ((NWCreature)fortress.FindCreature(x, y)).Entry.Sign);
                    var player = game.Player;
                    Assert.AreSame(fortress, player.CurrentField);
                    Assert.AreEqual(position, player.Location);
                    Assert.AreSame(player, fortress.FindCreature(player.PosX, player.PosY));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void Bifrost_CollapsesOnlyAfterEnteringValhalla()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    var ring = TestWorld.SpawnItem(player, "Ring_Ashes", 1, true);
                    player.WearItem(ring);
                    Assert.IsTrue(ring.InUse);
                    player.TransferTo(GlobalVars.Layer_Midgard, 1, 6, 46, 1, StaticData.MapArea, true, false);
                    var bridge = player.CurrentField;
                    Assert.AreEqual(GlobalVars.Land_Bifrost, bridge.LandID);
                    var landing = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
                    Assert.IsNull(landing.FindCreature(0, 9));
                    var tile = landing.GetTile(0, 9);
                    var original = tile.Foreground;
                    Assert.IsTrue(player.CanMove(landing, 0, 9));
                    tile.Foreground = PlaceID.pid_Tree;
                    Assert.IsFalse(player.CanMove(landing, 0, 9));
                    int turn = player.Turn;
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNorth);
                    game.ProcessGameStep();
                    FieldPlay.RequireSurvival(player, turn);
                    Assert.AreEqual(turn + 1, player.Turn);
                    Assert.AreSame(bridge, player.CurrentField);
                    Assert.AreSame(player, bridge.FindCreature(46, 1));
                    Assert.IsFalse(game.BifrostCollapsed, "Failed crossing must allow another attempt");
                    var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                    string collapse = BaseLocale.GetStr(RS.rs_BifrostCollapses);
                    CollectionAssert.DoesNotContain(messages, collapse);

                    tile.Foreground = original;
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNorth);
                    game.ProcessGameStep();
                    FieldPlay.RequireSurvival(player, turn + 1);
                    Assert.AreEqual(turn + 2, player.Turn);
                    Assert.AreSame(landing, player.CurrentField);
                    Assert.AreSame(player, landing.FindCreature(0, 9));
                    Assert.IsTrue(game.BifrostCollapsed);
                    CollectionAssert.Contains(messages, collapse);
                    game.SaveGame(Slot);
                }
                using (var game = Load()) {
                    Assert.IsTrue(game.BifrostCollapsed);
                    Assert.AreEqual(GlobalVars.Land_Valhalla, game.Player.CurrentField.LandID);
                    Assert.AreSame(game.Player, game.Player.CurrentField.FindCreature(0, 9));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void UseTravelItem(NWGameSpace game, Item item, NWCreature escort = null)
        {
            var player = game.Player;
            var origin = player.CurrentField;
            int x = player.PosX, y = player.PosY, turn = player.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
            // Muspelheim changes terrain during the turn. Check the landing first.
            Assert.IsTrue(player.CanMove(player.CurrentField, player.PosX, player.PosY));
            if (escort != null) Assert.AreSame(escort, CheckEscort(player));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, player.Turn);
            Assert.AreEqual(CreatureState.Alive, player.State);
            Assert.AreNotSame(player, origin.FindCreature(x, y));
            if (origin != player.CurrentField) Assert.AreEqual(-1, origin.Creatures.IndexOf(player));
            Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
            Assert.IsTrue(player.CurrentField.Visited);
            if (player.LayerID != GlobalVars.Layer_Muspelheim)
                Assert.IsTrue(player.CanMove(player.CurrentField, player.PosX, player.PosY));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void ReadTraveling(ItemState state, bool drinkMead)
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                string snapshot;
                using (var game = Load()) {
                    var player = game.Player;
                    var village = player.CurrentField;
                    var scroll = TestWorld.SpawnItem(player, "Scroll_Traveling", 1, true);
                    scroll.State = state;
                    if (drinkMead) {
                        var mead = TestWorld.SpawnItem(player, "Potion_Mead", 1, true);
                        mead.State = ItemState.is_Normal;
                        game.DoPlayerAction(CreatureAction.caItemUse, mead.UID);
                        game.ProcessGameStep();
                        Assert.AreEqual(1, player.Turn);
                        Assert.IsNull(player.FindItem("Potion_Mead"));
                    }
                    Assert.AreEqual(drinkMead, player.Confused);
                    UseTravelItem(game, scroll);
                    Assert.IsNull(player.FindItem("Scroll_Traveling"));
                    if (drinkMead || state == ItemState.is_Cursed) {
                        // This seed takes the random branch out of the village.
                        Assert.AreNotSame(village, player.CurrentField);
                        Assert.AreEqual(drinkMead ? GlobalVars.Land_Caves : GlobalVars.Land_Alfheim,
                            player.CurrentField.LandID);
                    } else {
                        Assert.AreSame(village, player.CurrentField);
                    }
                    Console.WriteLine("Traveling {0}, mead {1}: {2} {3} {4}", state, drinkMead,
                        player.LayerID, player.Field, player.Location);
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player));
                    Assert.IsNull(player.FindItem("Scroll_Traveling"));
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Traveling_NormalStaysInVillage()
        {
            ReadTraveling(ItemState.is_Normal, false);
        }

        [Test]
        public void Traveling_CursedChangesField()
        {
            ReadTraveling(ItemState.is_Cursed, false);
        }

        [Test]
        public void Traveling_AfterMeadChangesField()
        {
            ReadTraveling(ItemState.is_Normal, true);
        }

        [Test]
        public void Traveling_MeadOverridesBlessing()
        {
            ReadTraveling(ItemState.is_Blessed, true);
        }

        [Test]
        public void Transport_OutsideBazaarOnSameLayerReturnsToVillage()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                string snapshot;
                using (var game = Load()) {
                    var player = game.Player;
                    var village = player.CurrentField;
                    player.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 33, 14, StaticData.MapArea, true, false);
                    var scroll = QuestAcquisitionTests.CollectAt(player, "Scroll_Transport", 38, 14);
                    Assert.AreEqual(ItemState.is_Normal, scroll.State);
                    player.TransferTo(GlobalVars.Layer_Svartalfheim3, 0, 0, -1, -1, StaticData.MapArea, true, false);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Svartalfheim3, 0, 0), player.CurrentField);
                    Assert.AreNotEqual(GlobalVars.Field_Bazaar, player.CurrentField.EntryID);
                    UseTravelItem(game, scroll);
                    Assert.AreSame(village, player.CurrentField);
                    Assert.IsNull(player.FindItem("Scroll_Transport"));
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(Slot);
                }
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player));
                    Assert.AreEqual(GlobalVars.Land_Village, player.CurrentField.LandID);
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Assert.IsNull(player.FindItem("Scroll_Transport"));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // Seed 5 selects Mimer's Well. It has no legal landing at zero
        // swimming. The same spell can reach water with swimming enabled.
        private static void TravelToWell(bool swimmer)
        {
            using (new SeededEngine(5)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                string snapshot;
                using (var game = Load()) {
                    var player = game.Player;
                    var village = player.CurrentField;
                    var guard = (NWCreature)village.FindCreature(34, 11);
                    player.RecruitMercenary(guard, guard, false);
                    Assert.AreEqual(0, player.GetAbility(AbilityID.Ab_Swimming));
                    var scroll = TestWorld.SpawnItem(player, "Scroll_Traveling", 1, true);
                    scroll.State = ItemState.is_Cursed;
                    if (swimmer) player.SetAbility(AbilityID.Ab_Swimming, 100);
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    Assert.AreEqual(1, player.Turn);
                    Assert.IsNull(player.FindItem("Scroll_Traveling"));
                    Assert.AreSame(village, guard.CurrentField);
                    Assert.AreSame(guard, village.FindCreature(guard.PosX, guard.PosY));
                    if (swimmer) {
                        Assert.AreEqual(GlobalVars.Land_MimerWell, player.CurrentField.LandID);
                        Assert.AreEqual(PlaceID.pid_Water, player.CurrentField.GetTile(player.PosX, player.PosY).BackBase);
                    } else {
                        AssertPosition(game, 2, 33, 11, 1);
                        Assert.IsFalse(game.GetField(GlobalVars.Layer_MimerWell, 0, 0).Visited);
                        CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages,
                            BaseLocale.GetStr(RS.rs_NothingHappens));
                    }
                    Assert.IsTrue(player.CanMove(player.CurrentField, player.PosX, player.PosY));
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player));
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Assert.IsTrue(player.CanMove(player.CurrentField, player.PosX, player.PosY));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void CursedTraveling_CannotStrandNonSwimmerInWellRock()
        {
            TravelToWell(false);
        }

        [Test]
        public void CursedTraveling_SwimmerReachesWellWithoutEscort()
        {
            TravelToWell(true);
        }

        [Test]
        public void GlassOcarina_MuspelheimExitOnlyReachesPreviouslyVisitedFields()
        {
            // This landing is away from the hel dragon and spreading lava.
            // Rejecting the forest spends another full turn in Muspelheim.
            using (new SeededEngine(74)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using var game = Load();
                var hero = game.Player;
                var instrument = TestWorld.SpawnItem(hero, "GlassOcarina", 1, true);
                instrument.State = ItemState.is_Normal;
                UseTravelItem(game, instrument);
                Assert.AreEqual(GlobalVars.Land_Muspelheim, hero.CurrentField.LandID);
                Assert.Greater(hero.GetAbility(AbilityID.Ab_MusicalAcuity), 0);
                var origin = hero.CurrentField;
                var host = (TestHost)GlobalVars.nwrHost;
                var known = game.GetField(GlobalVars.Layer_Midgard, 2, 3);
                Assert.AreEqual(GlobalVars.Land_Forest, known.LandID);
                var midgard = game.GetLayerByID(GlobalVars.Layer_Midgard);
                for (int y = 0; y < midgard.H; y++)
                    for (int x = 0; x < midgard.W; x++) {
                        var field = midgard.GetField(x, y);
                        if (field.LandID == GlobalVars.Land_Forest) Assert.IsFalse(field.Visited);
                    }

                // A host may submit a target that was never offered by the desktop menu.
                int turn = hero.Turn, oldX = hero.PosX, oldY = hero.PosY;
                game.DoPlayerAction(CreatureAction.caItemUse, instrument.UID);
                host.AnswerLand(GlobalVars.Land_Forest);
                Assert.AreSame(origin, hero.CurrentField, "unvisited forest");
                Assert.AreSame(hero, origin.FindCreature(oldX, oldY));
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NothingHappens));
                game.ProcessGameStep();
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreSame(origin, hero.CurrentField);
                Assert.AreEqual(turn + 1, hero.Turn);
                // Stage one remembered section among many sharing the same land name.
                known.Visited = true;
                // Terrain regeneration reseeds the engine on each Muspelheim turn.
                using var returnTrip = new SeededEngine(4);
                game.DoPlayerAction(CreatureAction.caItemUse, instrument.UID);
                host.AnswerLand(GlobalVars.Land_Forest);
                Assert.AreSame(known, hero.CurrentField);
                Assert.IsTrue(hero.CanMove(known, hero.PosX, hero.PosY));
                Assert.AreSame(hero, known.FindCreature(hero.PosX, hero.PosY));
                Assert.AreSame(instrument, hero.FindItem("GlassOcarina"));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 2, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void GlassOcarina_NoLandingLeavesPlayerAndGuardInVillage()
        {
            using (new SeededEngine(5)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    var village = player.CurrentField;
                    var guard = (NWCreature)village.FindCreature(34, 11);
                    player.RecruitMercenary(guard, guard, false);
                    // Supply the visit and musical training to target the well without swimming.
                    game.GetField(GlobalVars.Layer_MimerWell, 0, 0).Visited = true;
                    player.SetAbility(AbilityID.Ab_MusicalAcuity, 1);
                    var instrument = TestWorld.SpawnItem(player, "GlassOcarina", 1, true);
                    game.DoPlayerAction(CreatureAction.caItemUse, instrument.UID);
                    var host = (TestHost)GlobalVars.nwrHost;
                    Assert.IsNotNull(host.PendingTarget);
                    host.AnswerLand(GlobalVars.Land_MimerWell);
                    game.ProcessGameStep();
                    AssertPosition(game, 2, 33, 11, 1);
                    Assert.AreSame(guard, CheckEscort(player));
                    Assert.AreSame(instrument, player.FindItem("GlassOcarina"));
                    CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NothingHappens));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void RandomLanding_OnlyLegalTileIsTheOriginCorner()
        {
            using (new SeededEngine(5)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    var field = game.GetField(GlobalVars.Layer_Midgard, 2, 3);
                    Assert.IsNull(field.FindCreature(0, 0));
                    field.GetTile(0, 0).Background = player.CurrentField.GetTile(33, 11).Background;
                    field.GetTile(0, 0).Foreground = PlaceID.pid_Undefined;
                    Assert.IsTrue(player.CanMove(field, 0, 0));
                    player.TransferTo(player.LayerID, 2, 3, -1, -1, BSLib.ExtRect.Create(0, 0, 0, 0), true, false);
                    AssertPosition(game, 3, 0, 0, 0);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void EscortTransfer_OnlyLocalLandingIsTheOriginCorner()
        {
            using (new SeededEngine(5)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using var game = Load();
                var hero = game.Player;
                var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
                hero.RecruitMercenary(guard, guard, false);
                var field = game.GetField(GlobalVars.Layer_Midgard, 2, 3);
                for (int y = 0; y <= 5; y++)
                for (int x = 0; x <= 5; x++) {
                    var tile = field.GetTile(x, y);
                    tile.Background = PlaceID.pid_Grass;
                    tile.Foreground = (ushort)(x == y && x <= 1 ? PlaceID.pid_Undefined : PlaceID.pid_Tree);
                }
                Assert.IsNull(field.FindCreature(0, 0));
                Assert.IsNull(field.FindCreature(1, 1));
                hero.TransferTo(hero.LayerID, 2, 3, 1, 1, StaticData.MapArea, true, true);
                Assert.AreSame(guard, field.FindCreature(0, 0));
                Assert.AreSame(guard, CheckEscort(hero));
                Assert.AreSame(hero, field.FindCreature(1, 1));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static NWCreature CheckEscort(Player player, bool requireWalkable = true)
        {
            var party = ((LeaderBrain)player.Brain).Members;
            Assert.AreEqual(2, party.Count);
            var guard = party[1];
            Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
            Assert.AreSame(player.CurrentField, guard.CurrentField);
            Assert.AreSame(guard, player.CurrentField.FindCreature(guard.PosX, guard.PosY));
            if (requireWalkable) {
                Assert.IsTrue(guard.CanMove(player.CurrentField, guard.PosX, guard.PosY),
                    "Escort on impassable terrain at " + guard.Location);
            }
            return guard;
        }

        private static void CheckOrder(LeaderBrain brain, NWCreature guard, int direction, int x, int y)
        {
            var target = new BSLib.ExtPoint(x, y);
            brain.Dir = direction;
            Assert.AreEqual(target, brain.GetMemberPosition(guard), "First order " + direction);
            brain.Dir = direction;
            Assert.AreEqual(target, brain.GetMemberPosition(guard), "Repeated order " + direction);
        }

        [Test]
        public void EscortTarget_UsesCurrentLeaderOnFirstAndRotatedOrdersAfterRecruitmentAndReload()
        {
            using (new SeededEngine(48)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var hero = game.Player;
                    var brain = (LeaderBrain)hero.Brain;
                    var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
                    hero.RecruitMercenary(guard, guard, false);
                    Assert.AreSame(guard, CheckEscort(hero));
                    Assert.AreEqual(PartyFormation.pfWedge, brain.Formation);

                    // In the southeast wedge the first escort is two tiles north of the leader.
                    CheckOrder(brain, guard, Directions.DtSouthEast, 33, 9);
                    CheckOrder(brain, guard, Directions.DtNorth, 31, 13);
                    CheckOrder(brain, guard, Directions.DtSouth, 35, 9);
                    CheckOrder(brain, guard, Directions.DtEast, 31, 9);
                    CheckOrder(brain, guard, Directions.DtWest, 35, 13);
                    CheckOrder(brain, guard, Directions.DtNorthEast, 31, 11);
                    CheckOrder(brain, guard, Directions.DtNorthWest, 33, 13);
                    CheckOrder(brain, guard, Directions.DtSouthWest, 35, 11);
                    AssertPosition(game, 2, 33, 11, 0);
                    Assert.AreSame(guard, hero.CurrentField.FindCreature(34, 11));
                    hero.PartyFormation = PartyFormation.pfChain;
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Load()) {
                    var hero = game.Player;
                    var brain = (LeaderBrain)hero.Brain;
                    var guard = CheckEscort(hero);
                    Assert.AreEqual(PartyFormation.pfChain, brain.Formation);
                    Assert.AreEqual(Directions.DtPlace, brain.Dir);
                    Assert.AreEqual(hero.Location, brain.GetMemberPosition(guard), "No order on reload");
                    CheckOrder(brain, guard, Directions.DtSouthEast, 32, 10);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static string RecordedTile(NWCreature actor)
        {
            var field = actor.CurrentField;
            var tile = field.GetTile(actor.PosX, actor.PosY);
            return string.Format("{0} {1} {2} {3} {4}", actor.Location, tile.BackBase, tile.ForeBase,
                actor.State, actor.CanMove(field, actor.PosX, actor.PosY));
        }

        [Test]
        public void GlassOcarina_UntrainedTripWithGuard_ThenChooseVillageAfterReload()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                string snapshot, heroTile, guardTile;
                using (var game = Load()) {
                    var player = game.Player;
                    var village = player.CurrentField;
                    var guard = (NWCreature)village.FindCreature(34, 11);
                    player.RecruitMercenary(guard, guard, false);
                    var instrument = TestWorld.SpawnItem(player, "GlassOcarina", 1, true);
                    instrument.State = ItemState.is_Normal;
                    Assert.AreEqual(0, player.GetAbility(AbilityID.Ab_MusicalAcuity));
                    UseTravelItem(game, instrument, guard);
                    Assert.AreEqual(GlobalVars.Layer_Muspelheim, player.LayerID);
                    Assert.AreEqual(-1, village.Creatures.IndexOf(guard));
                    Assert.AreSame(guard, CheckEscort(player, requireWalkable: false));
                    heroTile = RecordedTile(player);
                    guardTile = RecordedTile(guard);
                    Console.WriteLine("Muspelheim after turn: hero {0}, guard {1}", heroTile, guardTile);
                    Assert.AreSame(instrument, player.FindItem("GlassOcarina"));
                    Assert.AreEqual(1, player.GetAbility(AbilityID.Ab_MusicalAcuity));
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                // Muspelheim regeneration replaced the outbound seed. Pin the
                // village return separately, away from the field boundary.
                using (new SeededEngine(4))
                using (var game = Load()) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player));
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    var guard = CheckEscort(player, requireWalkable: false);
                    Assert.AreEqual(heroTile, RecordedTile(player));
                    Assert.AreEqual(guardTile, RecordedTile(guard));
                    Assert.AreEqual(1, player.GetAbility(AbilityID.Ab_MusicalAcuity));
                    var instrument = player.FindItem("GlassOcarina");
                    Assert.IsNotNull(instrument);
                    var host = (TestHost)GlobalVars.nwrHost;
                    game.DoPlayerAction(CreatureAction.caItemUse, instrument.UID);
                    Assert.IsNotNull(host.PendingTarget);
                    Assert.AreSame(instrument, host.PendingTarget.Source);
                    host.AnswerLand(GlobalVars.Land_Village);
                    Assert.IsNull(host.PendingTarget);
                    Assert.AreSame(guard, CheckEscort(player));
                    game.ProcessGameStep();
                    Assert.AreEqual(2, player.Turn);
                    Assert.AreEqual(CreatureState.Alive, guard.State);
                    Assert.AreEqual(GlobalVars.Land_Village, player.CurrentField.LandID);
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Assert.AreSame(guard, CheckEscort(player));
                    Assert.AreSame(instrument, player.FindItem("GlassOcarina"));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckDisk(Player player, int x, int y, int turn)
        {
            var field = player.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Crossroads, field.LandID);
            Assert.AreEqual(turn, player.Turn);
            Assert.AreEqual(x, player.PosX);
            Assert.AreEqual(y, player.PosY);
            Assert.AreSame(player, field.FindCreature(x, y));
            Assert.AreEqual(PlaceID.pid_cr_Disk_Pressed, field.GetTile(x, y).ForeBase);
        }

        [Test]
        public void Crossroads_PressedDiskLastsUntilDeparture()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int x, y;
                using (var game = Load()) {
                    var player = game.Player;
                    var scroll = TestWorld.SpawnItem(player, "Scroll_Traveling", 1, true);
                    scroll.State = ItemState.is_Blessed;
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    Assert.IsNull(player.FindItem("Scroll_Traveling"));
                    x = player.PosX;
                    y = player.PosY;
                    CheckDisk(player, x, y, 1);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load()) {
                    var player = game.Player;
                    CheckDisk(player, x, y, 1);
                    TestWorld.RunTurns(game, 1);
                    CheckDisk(player, x, y, 2);
                    // The random landing in Grynr Halls can be beside a FireDragon.
                    // Isolate disk departure from its breath on the arrival turn.
                    player.SetAbility(AbilityID.Resist_Heat, 1);
                    FieldPlay.CrossToHalls(game);
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        internal static void LaunchShip(NWGameSpace game, int direction)
        {
            var player = game.Player;
            var ship = player.FindItem("Skidbladnir");
            Assert.IsNotNull(ship);
            int x = player.PosX + Directions.Data[direction].DX;
            int y = player.PosY + Directions.Data[direction].DY;
            Assert.AreEqual(PlaceID.pid_Water, player.CurrentField.GetTile(x, y).BackBase);
            Assert.IsFalse(player.Sail);
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.IsNull(host.PendingTarget);
            game.DoPlayerAction(CreatureAction.caItemUse, ship.UID);
            Assert.IsNotNull(host.PendingTarget);
            Assert.AreSame(ship, host.PendingTarget.Source);
            Assert.AreEqual(EffectID.eid_Skidbladnir, host.PendingTarget.EffID);
            host.AnswerDirection(direction);
            game.ProcessGameStep();
            Assert.IsTrue(player.Sail);
            Assert.AreSame(player, player.CurrentField.FindCreature(x, y));
        }

        private static void LaunchInVillage(NWGameSpace game)
        {
            var player = game.Player;
            TestWorld.SpawnItem(player, "Skidbladnir", 1, true);
            // Two water tiles next to the village start, dry in the original save.
            for (int x = 31; x <= 32; x++) {
                Assert.IsNull(player.CurrentField.FindCreature(x, 11));
                var tile = player.CurrentField.GetTile(x, 11);
                tile.Background = PlaceID.pid_Water;
                tile.Foreground = PlaceID.pid_Undefined;
            }
            Assert.IsFalse(player.CanMove(player.CurrentField, 32, 11));
            LaunchShip(game, Directions.DtWest);
        }

        private static NWCreature CheckGuard(Player player, bool aboard)
        {
            var party = ((LeaderBrain)player.Brain).Members;
            Assert.AreEqual(2, party.Count);
            var guard = party[1];
            Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
            Assert.IsTrue(guard.Mercenary);
            var escort = (EscortGoal)guard.Brain.FindGoalByKind(GoalKind.gk_Escort);
            Assert.AreSame(player, escort.Leader);
            Assert.AreEqual(aboard, player.Sail);
            Assert.AreEqual(aboard, guard.Effects.FindEffectByID(EffectID.eid_Sail) != null);
            var passengers = player.FindItem("Skidbladnir").Contents;
            Assert.AreEqual(aboard ? 1 : 0, passengers.Count);
            var field = player.CurrentField;
            Assert.AreSame(player, field.FindCreature(player.PosX, player.PosY));
            int onFoot = 0;
            for (int i = 0; i < field.Creatures.Count; i++) {
                if (field.Creatures[i].Mercenary) onFoot++;
            }
            Assert.AreEqual(aboard ? 0 : 1, onFoot);
            if (aboard) {
                Assert.AreSame(guard, passengers[0]);
                Assert.AreEqual(player.Location, guard.Location);
            } else {
                Assert.AreSame(guard, field.FindCreature(guard.PosX, guard.PosY));
            }
            return guard;
        }

        private static void BlockLaunch(bool enemy)
        {
            using (new SeededEngine(98)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    var field = player.CurrentField;
                    var guard = (NWCreature)field.FindCreature(34, 11);
                    player.RecruitMercenary(guard, guard, false);
                    var ship = TestWorld.SpawnItem(player, "Skidbladnir", 1, true);
                    Assert.IsNull(field.FindCreature(32, 11));
                    if (enemy) {
                        var rat = game.AddCreatureEx(player.LayerID, player.Field.X, player.Field.Y,
                            32, 11, game.FindDataEntry("Rat").GUID);
                        Assert.AreSame(rat, field.FindCreature(32, 11));
                        Assert.IsTrue(player.IsEnemy(rat));
                    }
                    var water = field.GetTile(32, 11);
                    water.Background = PlaceID.pid_Water;
                    water.Foreground = (ushort)(enemy ? PlaceID.pid_Undefined : PlaceID.pid_Tree);
                    int speed = player.Speed;
                    game.DoPlayerAction(CreatureAction.caItemUse, ship.UID);
                    ((TestHost)GlobalVars.nwrHost).AnswerDirection(Directions.DtWest);
                    Assert.AreSame(player, field.FindCreature(33, 11));
                    Assert.IsFalse(player.Sail, "Boarded on dry land");
                    Assert.AreEqual(speed, player.Speed);
                    Assert.AreSame(guard, CheckGuard(player, false));
                    Assert.AreSame(guard, field.FindCreature(34, 11));
                    game.ProcessGameStep();
                    Assert.AreSame(guard, CheckGuard(player, false));
                    game.SaveGame(Slot);
                }
                using (var game = Load()) {
                    CheckGuard(game.Player, false);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Sailing_TreeOnWaterBlocksBoarding()
        {
            BlockLaunch(enemy: false);
        }

        [Test]
        public void Sailing_HostileOnWaterBlocksBoarding()
        {
            BlockLaunch(enemy: true);
        }

        [Test]
        public void Sailing_UsingShipAgainDoesNotDuplicateTheGuard()
        {
            using (new SeededEngine(98)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    var guard = (NWCreature)player.CurrentField.FindCreature(34, 11);
                    player.RecruitMercenary(guard, guard, false);
                    LaunchInVillage(game);
                    int speed = player.Speed;
                    game.DoPlayerAction(CreatureAction.caItemUse, player.FindItem("Skidbladnir").UID);
                    var host = (TestHost)GlobalVars.nwrHost;
                    if (host.PendingTarget != null) host.AnswerDirection(Directions.DtWest);
                    game.ProcessGameStep();
                    Assert.AreSame(guard, CheckGuard(player, true));
                    Assert.AreEqual(speed, player.Speed);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Sailing_DropShipOnlyAfterReturningToLand()
        {
            using (new SeededEngine(98)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    LaunchInVillage(game);
                    var ship = player.FindItem("Skidbladnir");
                    game.DoPlayerAction(CreatureAction.caItemDrop, ship.UID);
                    game.ProcessGameStep();
                    Assert.AreSame(ship, player.FindItem("Skidbladnir"));
                    Assert.IsTrue(player.Sail);
                    Walk(game, Directions.DtEast, 1);
                    Assert.IsFalse(player.Sail);
                    game.DoPlayerAction(CreatureAction.caItemDrop, ship.UID);
                    game.ProcessGameStep();
                    Assert.IsNull(player.FindItem("Skidbladnir"));
                    Assert.AreSame(ship, player.CurrentField.Items.FindByCLSID(ship.CLSID));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Sailing_ReloadKeepsOnePassengerUntilDisembarking()
        {
            using (new SeededEngine(98)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    var player = game.Player;
                    var guard = (NWCreature)player.CurrentField.FindCreature(34, 11);
                    player.RecruitMercenary(guard, guard, false);
                    LaunchInVillage(game);
                    Assert.AreSame(guard, CheckGuard(player, true));
                    // Older saves also wrote the same passenger in the terrain.
                    guard.EnterField(player.CurrentField);
                    game.SaveGame(Slot);
                    guard.LeaveField();
                }
                using (var game = Load()) {
                    var player = game.Player;
                    CheckGuard(player, true);
                    Walk(game, Directions.DtWest, 1);
                    CheckGuard(player, true);
                    game.SaveGame(Slot);
                    game.LoadGame(Slot);
                    var guard = CheckGuard(player, true);
                    Walk(game, Directions.DtEast, 2);
                    Assert.AreSame(guard, CheckGuard(player, false));
                    game.SaveGame(Slot);
                }
                using (var game = Load()) {
                    CheckGuard(game.Player, false);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void ReloadShip(bool populated)
        {
            using (new SeededEngine(98)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int turn;
                using (var game = Load()) {
                    LaunchInVillage(game);
                    turn = game.Player.Turn;
                    game.SaveGame(Slot);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    if (populated) {
                        int dry = FreeSlots(1);
                        SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", dry);
                        game.LoadGame(dry);
                        Assert.AreNotEqual(PlaceID.pid_Water, game.Player.CurrentField.GetTile(32, 11).BackBase);
                    }
                    game.LoadGame(Slot);
                    var player = game.Player;
                    var field = player.CurrentField;
                    AssertPosition(game, 2, 32, 11, turn);
                    Assert.AreEqual(PlaceID.pid_Water, field.GetTile(32, 11).BackBase);
                    Assert.AreEqual(0, player.GetAbility(AbilityID.Ab_Swimming));
                    Assert.IsNotNull(player.FindItem("Skidbladnir"));
                    Assert.IsTrue(player.Sail, "Lost sailing on load");
                    Assert.IsTrue(player.CanMove(field, 31, 11));
                    Walk(game, Directions.DtWest, 1);
                    AssertPosition(game, 2, 31, 11, turn + 1);
                    Assert.IsTrue(player.Sail);
                    Walk(game, Directions.DtEast, 2);
                    AssertPosition(game, 2, 33, 11, turn + 3);
                    Assert.IsFalse(player.Sail);
                    Assert.IsNotNull(player.FindItem("Skidbladnir"));
                    Assert.IsFalse(player.CanMove(field, 32, 11));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Sailing_FreshLoadPreservesMovementUntilLandfall()
        {
            ReloadShip(populated: false);
        }

        [Test]
        public void Sailing_PreviousWorldHasDryLandAtLaunchTile()
        {
            ReloadShip(populated: true);
        }

        private static void CheckVillageSight(NWGameSpace game, bool circular)
        {
            AssertPosition(game, 2, 34, 12, 1);
            var field = game.Player.CurrentField;
            Assert.IsTrue(field.GetTile(35, 13).HasState(BaseTile.TS_SEEN), "ahead");
            Assert.AreEqual(circular, field.GetTile(33, 11).HasState(BaseTile.TS_SEEN), "behind");
            Assert.AreEqual(Directions.DtSouthEast, game.Player.LastDir);
        }

        [Test]
        public void Reload_PreservesFacingAndDirectionalSightAfterWalking()
        {
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = Load()) {
                    ((TestHost)GlobalVars.nwrHost).CircularFOV = false;
                    Walk(game, Directions.DtSouthEast, 1);
                    CheckVillageSight(game, false);
                    Assert.AreEqual(Directions.DtSouthEast, ((LeaderBrain)game.Player.Brain).Dir);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                foreach (bool circular in new[] { false, true }) {
                    using (var game = HarnessBootstrap.Init(Root)) {
                        ((TestHost)GlobalVars.nwrHost).CircularFOV = circular;
                        game.LoadGame(Slot);
                        CheckVillageSight(game, circular);
                        Assert.AreEqual(Directions.DtPlace, ((LeaderBrain)game.Player.Brain).Dir,
                            "Reload must not issue a new formation order");
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }

        [Test]
        public void Reload_AfterWaitingKeepsAllAroundSightUntilTheNextStep()
        {
            using var seed = new SeededEngine(69);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (var game = Load()) {
                ((TestHost)GlobalVars.nwrHost).CircularFOV = false;
                Walk(game, Directions.DtSouthEast, 1);
                CheckVillageSight(game, false);
                game.DoPlayerAction(CreatureAction.caWait, 0);
                game.ProcessGameStep();
                AssertPosition(game, 2, 34, 12, 2);
                Assert.IsTrue(game.Player.CurrentField.GetTile(33, 11).HasState(BaseTile.TS_SEEN));
                game.SaveGame(Slot);
            }
            using (var game = HarnessBootstrap.Init(Root)) {
                ((TestHost)GlobalVars.nwrHost).CircularFOV = false;
                game.LoadGame(Slot);
                AssertPosition(game, 2, 34, 12, 2);
                var field = game.Player.CurrentField;
                Assert.IsTrue(field.GetTile(33, 11).HasState(BaseTile.TS_SEEN), "behind after waiting");
                Assert.IsTrue(field.GetTile(35, 13).HasState(BaseTile.TS_SEEN), "ahead after waiting");
                Assert.AreEqual(Directions.DtPlace, ((LeaderBrain)game.Player.Brain).Dir);
                Walk(game, Directions.DtEast, 1);
                Assert.IsFalse(field.GetTile(34, 12).HasState(BaseTile.TS_SEEN), "directional sight resumes");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void WalkFromVillageToForest_ReloadOnBothSides_AndReturn()
        {
            // Keep villagers' movement repeatable along the slot8 route.
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (NWGameSpace game = Load()) {
                    AssertPosition(game, 2, 33, 11, 0);
                    Assert.IsFalse(game.GetField(GlobalVars.Layer_Midgard, 2, 3).Visited);

                    // Walk around the shops and out through the south gate.
                    Walk(game, Directions.DtSouthEast, 1);
                    Walk(game, Directions.DtEast, 7);
                    Walk(game, Directions.DtSouthEast, 1);
                    Walk(game, Directions.DtEast, 4);
                    Walk(game, Directions.DtSouthEast, 1);
                    Walk(game, Directions.DtSouth, 3);
                    AssertPosition(game, 2, 47, StaticData.FieldHeight - 1, 17);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                using (NWGameSpace game = Load()) {
                    AssertPosition(game, 2, 47, StaticData.FieldHeight - 1, 17);
                    Walk(game, Directions.DtSouth, 1);
                    AssertPosition(game, 3, 47, 0, 18);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                using (NWGameSpace game = Load()) {
                    AssertPosition(game, 3, 47, 0, 18);
                    Walk(game, Directions.DtNorth, 1);
                    AssertPosition(game, 2, 47, StaticData.FieldHeight - 1, 19);
                    Assert.IsTrue(game.GetField(GlobalVars.Layer_Midgard, 2, 3).Visited);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void WalkToOldman_ReloadClearAndReturn()
        {
            PlayOldmanRoute();
        }

        [Test]
        public void NavigateToOldman_EarnDemonBaneAndReload()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            ForestRoute("Viking", Slot);
        }

        [Test]
        public void BuyVillageArmor_ReloadAndEarnDemonBane()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            ForestRoute("Viking", Slot, shop: true);
        }

        private static int FreeSlots(int slots)
        {
            int first = 10;
            string saves = Path.Combine(Root, "save");
            for (int i = 0; i < slots; i++) {
                if (Directory.GetFiles(saves, "rgame_" + (first + i) + ".*").Length == 0) continue;
                first += i + 1;
                i = -1;
            }
            return first;
        }

        // The SDL replay supplies only the turn-zero save. Keep its checkpoints
        // separate from both the launcher slots and any earlier replay.
        internal static int ForestRoute(string hero, int startSlot, bool requireXP = true, bool shop = false,
            Random random = null, Action prepareNames = null)
        {
            int first = FreeSlots(shop ? 3 : 2);
            int meeting = shop ? first + 1 : first;
            using (new SeededEngine(random ?? new Random(69))) {
                bool fightFume = false;
                Action<NWGameSpace> checkPurchase = null;
                if (shop) {
                    using (var game = Load(startSlot)) {
                        prepareNames?.Invoke();
                        CheckStart(game, hero);
                        fightFume = VillageShop.NeedsBow(game);
                        checkPurchase = VillageShop.BuyArmor(game, fightFume);
                        game.SaveGame(first);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                string snapshot;
                using (var game = Load(shop ? first : startSlot)) {
                    var player = game.Player;
                    if (shop) checkPurchase(game);
                    else CheckStart(game, hero);
                    var elder = game.FindCreature(GlobalVars.cid_Oldman);
                    Assert.IsNotNull(elder);
                    Assert.AreEqual(GlobalVars.Layer_Midgard, elder.LayerID);
                    Assert.AreEqual(GlobalVars.Land_Forest, elder.CurrentField.LandID);
                    Console.WriteLine("{0} at {1},{2}, Oldman in field {3},{4} at {5},{6}", hero,
                        player.PosX, player.PosY, elder.Field.X, elder.Field.Y, elder.PosX, elder.PosY);
                    var ring = player.FindItem("Ring_Regeneration");
                    if (ring != null && !ring.InUse && player.CanBeUsed(ring)) {
                        FieldPlay.RequireControl(game);
                        int turn = player.Turn;
                        game.DoPlayerAction(CreatureAction.caItemWear, ring.UID);
                        game.ProcessGameStep();
                        Assert.IsTrue(ring.InUse);
                        Assert.AreEqual(turn + 1, player.Turn);
                        Console.WriteLine("Equipped the starting Ring of Regeneration");
                    }
                    if (fightFume) VillageShop.PrepareForFume(game);
                    WalkForest(game, elder);
                    AssertWaitingForClearance(game);
                    Console.WriteLine("Met Oldman on turn {0}, HP {1}, XP {2}", player.Turn, player.HPCur, player.Experience);
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(meeting);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                var reward = DialogScenarios.OldmanReward(Root);
                string offer = DialogScenarios.RequiredText(reward.ParentNode, "Condition");
                using (var game = Load(meeting)) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player), "At Oldman");
                    AssertWaitingForClearance(game);
                    var elder = game.FindCreature(GlobalVars.cid_Oldman);
                    FieldPlay.ClearAndReturn(game, elder, 500, avoidTraps: true, requireXP: requireXP, fightFume: fightFume);
                    Assert.IsTrue(player.IsNear(elder.Location));
                    DialogScenarios.RequireSwords(elder, player, 1, 0);
                    Assert.IsTrue(DialogScript.Check(elder, player, offer));
                    Assert.IsTrue(DialogScript.Check(elder, player, DialogScenarios.RequiredText(reward, "Condition")));
                    Assert.IsTrue(DialogScript.Check(elder, player, DialogScenarios.RequiredText(reward, "Action")));
                    DialogScenarios.RequireSwords(elder, player, 0, 1);
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(meeting + 1);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load(meeting + 1)) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player), "After reward");
                    var elder = game.FindCreature(GlobalVars.cid_Oldman);
                    Assert.IsNotNull(elder);
                    Assert.AreSame(player.CurrentField, elder.CurrentField);
                    Assert.IsTrue(player.IsNear(elder.Location));
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    Assert.AreEqual(CreatureState.Alive, elder.State);
                    DialogScenarios.RequireSwords(elder, player, 0, 1);
                    Assert.IsFalse(DialogScript.Check(elder, player, offer));
                    Console.WriteLine("OK  {0} earned DemonBane, retained {1} XP in slot {2}", hero, player.Experience, meeting + 1);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                return meeting + 1;
            }
        }

        internal static void EquipDemonBane(NWGameSpace game)
        {
            var player = game.Player;
            var old = player.PrimaryWeapon ?? player.FindItem("LongBow");
            if (old != null && old.InUse) VillageShop.Equip(game, old, false);
            VillageShop.Equip(game, player.FindItem("DemonBane"), true);
            Assert.AreEqual("DemonBane", player.PrimaryWeapon.Entry.Sign);
        }

        internal static void ScoutCaves(string hero, string route)
        {
            bool viaRiver = route == "river-odin-no-wish";
            bool observeCaptives = viaRiver || route == "discover-odin-no-wish";
            bool noWish = route == "scout-odin-no-wish" || observeCaptives;
            bool provisionEarly = route == "discover-odin-no-wish" && hero == "Viking";
            if (noWish && !provisionEarly) Assert.AreEqual("Alchemist", hero);
            bool temple = route != "scout-caves";
            int start = temple ? ForestRoute(hero, 0, requireXP: false, shop: true) : 0;
            if (provisionEarly) {
                // Return from Oldman before entering the caves. No wand or
                // other cave pickup is needed to finance the two purchases.
                OdinRoute.RunWithoutWishes(start, FreeSlots(7), observeCaptives);
                return;
            }
            int arrival = FreeSlots(2);
            int slot = arrival + 1;
            using (new SeededEngine(69)) {
                string snapshot;
                float weight;
                int remaining;
                using (var game = Load(start)) {
                    if (temple) EquipDemonBane(game);
                    else CheckStart(game, hero);
                    CaveScout.Descend(game);
                    game.SaveGame(arrival);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    CaveScout.Collect(game);
                    remaining = CaveScout.GroundCount(game.Player);
                    snapshot = PlayerSnapshot.Describe(game.Player);
                    weight = game.Player.TotalWeight;
                    game.SaveGame(slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load(slot)) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player));
                    Assert.AreEqual(weight, player.TotalWeight, 0.001);
                    Assert.AreEqual(remaining, CaveScout.GroundCount(player));
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Console.WriteLine("OK  {0} reloaded slot {1} on turn {2}, HP {3}, XP {4}, weight {5}",
                        hero, slot, player.Turn, player.HPCur, player.Experience, weight);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            if (route == "discover-odin") OdinRoute.Run(slot, FreeSlots(7), discover: true);
            else if (route == "scout-odin") OdinRoute.Run(slot, FreeSlots(4));
            else if (noWish) OdinRoute.RunWithoutWishes(slot, FreeSlots(7), observeCaptives, viaRiver);
            else if (temple) ScoutTemple(slot);
        }

        private static void ScoutTemple(int pickup)
        {
            int first = FreeSlots(3);
            using (new SeededEngine(69)) {
                string snapshot;
                int food;
                using (var game = Load(pickup)) {
                    var player = game.Player;
                    Assert.AreEqual("DemonBane", player.PrimaryWeapon.Entry.Sign);
                    CaveScout.ScoutForSpear(game, first);
                    snapshot = PlayerSnapshot.Describe(player);
                    food = player.Satiety;
                    game.SaveGame(first + 2);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load(first + 2)) {
                    var player = game.Player;
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(player));
                    Assert.AreEqual(food, player.Satiety);
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    Assert.AreEqual(GlobalVars.Land_DeepCaves, player.CurrentField.LandID);
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Assert.AreEqual("DemonBane", player.PrimaryWeapon.Entry.Sign);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(player, "Gungnir"));
                    Assert.AreSame(player, player.FindItem("Gungnir").Owner);
                    Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Gungnir, GlobalVars.cid_Odin));
                    Console.WriteLine("OK  Gungnir in slot {0} on turn {1}, HP {2}, XP {3}, satiety {4}",
                        first + 2, player.Turn, player.HPCur, player.Experience, food);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckStart(NWGameSpace game, string hero)
        {
            var player = game.Player;
            Assert.AreEqual(hero, player.Entry.Sign);
            AssertPosition(game, 2, player.PosX, player.PosY, 0);
            Assert.IsFalse(GlobalVars.Debug_Divinity || GlobalVars.Debug_Fury || GlobalVars.Debug_Freeze);
        }

        internal static void WalkForest(NWGameSpace game, NWCreature elder)
        {
            var player = game.Player;
            int waits = 0;
            var villageVisits = new int[StaticData.FieldWidth, StaticData.FieldHeight];
            bool askPassage = false;
            for (int i = 0; i <= 250; i++) {
                FieldPlay.RequireControl(game);
                var previous = player.CurrentField;
                if (previous == elder.CurrentField && player.IsNear(elder.Location)) {
                    Console.WriteLine("Waited {0} turns for a path", waits);
                    return;
                }
                if (i == 250) break;
                // Moving villagers can keep reversing the shortest path. If we
                // circle back repeatedly, let MoveTo request that they yield.
                if (!askPassage && previous.LandID == GlobalVars.Land_Village &&
                    ++villageVisits[player.PosX, player.PosY] >= 4) {
                    askPassage = true;
                    Console.WriteLine("Routing through occupied village tiles on turn " + player.Turn);
                }
                int dir = FieldPlay.ForestStep(player, elder, askPassage);
                int turn = player.Turn;
                // A merchant can close the shop doors around the hero.
                if (dir == Directions.DtNone) {
                    // A paid-up Alchemist needed 71 waits for the smithy to reopen.
                    // Keep these waits inside the original 250-action walk.
                    Assert.Less(waits, 120, "No route to Oldman on turn " + turn);
                    waits++;
                    game.DoPlayerAction(CreatureAction.caWait, 0);
                } else {
                    game.DoPlayerAction(CreatureAction.caMove, dir);
                }
                game.ProcessGameStep();
                FieldPlay.RequireSurvival(player, turn);
                Assert.AreEqual(CreatureState.Alive, elder.State, "Oldman turn " + player.Turn);
                Assert.Greater(player.Turn, turn);
                if (player.CurrentField != previous) {
                    Assert.AreEqual(-1, previous.Creatures.IndexOf(player));
                    Assert.AreSame(player, player.CurrentField.FindCreature(player.PosX, player.PosY));
                    Assert.IsTrue(player.CurrentField.Visited);
                    Console.WriteLine("Entered {0},{1} on turn {2}, HP {3}", player.Field.X, player.Field.Y,
                        player.Turn, player.HPCur);
                }
            }
            Assert.Fail("Did not reach Oldman within 250 moves");
        }

        internal static void PlayOldmanRoute()
        {
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int meetingTurn;
                using (NWGameSpace game = Load()) {
                    NWCreature elder = game.FindCreature(GlobalVars.cid_Oldman);
                    Assert.IsNotNull(elder);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 3, 4), elder.CurrentField);
                    Walk(game, "366666663666632222");
                    AssertPosition(game, 3, 47, 0, 18);
                    Walk(game, "236663966666636636636666633333");
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 3, 3), game.Player.CurrentField);
                    Walk(game, "63336333633");
                    Assert.AreSame(elder.CurrentField, game.Player.CurrentField);
                    Assert.AreEqual(59, game.Player.Turn);
                    FieldPlay.Approach(game, elder, 80);
                    meetingTurn = game.Player.Turn;
                    Console.WriteLine("Met Oldman on turn " + meetingTurn);
                    AssertWaitingForClearance(game);
                    game.SaveGame(Slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (NWGameSpace game = Load()) {
                    Assert.AreEqual(meetingTurn, game.Player.Turn);
                    AssertWaitingForClearance(game);
                    var elder = game.FindCreature(GlobalVars.cid_Oldman);
                    FieldPlay.ClearAndReturn(game, elder, 350);
                    var reward = DialogScenarios.OldmanReward(Root);
                    Assert.IsTrue(DialogScript.Check(elder, game.Player, DialogScenarios.RequiredText(reward, "Condition")));
                    DialogScenarios.RequireSwords(elder, game.Player, 1, 0);
                    game.SaveGame(Slot);
                    Console.WriteLine("Oldman offset {0} {1}", elder.PosX - game.Player.PosX, elder.PosY - game.Player.PosY);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void AssertWaitingForClearance(NWGameSpace game)
        {
            Player player = game.Player;
            NWCreature elder = game.FindCreature(GlobalVars.cid_Oldman);
            Assert.IsNotNull(elder);
            Assert.AreEqual(CreatureState.Alive, player.State);
            Assert.Greater(player.HPCur, 0);
            Assert.AreSame(elder.CurrentField, player.CurrentField);
            Assert.AreEqual(CreatureState.Alive, elder.State);
            Assert.IsTrue(player.IsNear(elder.Location));
            DialogScenarios.RequireSwords(elder, player, 1, 0);
            var reward = DialogScenarios.OldmanReward(Root);
            Assert.IsTrue(DialogScript.Check(elder, player, DialogScenarios.RequiredText(reward.ParentNode, "Condition")));
            Assert.IsFalse(DialogScript.Check(elder, player, DialogScenarios.RequiredText(reward, "Condition")));
        }

        // Numeric keypad replay. Require each movement to vacate the previous tile.
        private static void Walk(NWGameSpace game, string keypad)
        {
            foreach (char key in keypad) {
                switch (key) {
                    case '6': Walk(game, Directions.DtEast, 1); break;
                    case '2': Walk(game, Directions.DtSouth, 1); break;
                    case '3': Walk(game, Directions.DtSouthEast, 1); break;
                    case '9': Walk(game, Directions.DtNorthEast, 1); break;
                    default: throw new ArgumentException("Unknown movement key " + key);
                }
            }
        }

        internal static NWGameSpace Load(int slot = Slot)
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            game.LoadGame(slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        private static void Walk(NWGameSpace game, int direction, int steps)
        {
            Player player = game.Player;
            for (int i = 0; i < steps; i++) {
                NWField previous = player.CurrentField;
                int x = player.PosX, y = player.PosY, turn = player.Turn;
                game.DoPlayerAction(CreatureAction.caMove, direction);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, player.Turn);
                Assert.AreNotSame(player, previous.FindCreature(x, y), "Did not vacate tile on turn " + player.Turn);
                if (previous != player.CurrentField) {
                    Assert.AreEqual(-1, previous.Creatures.IndexOf(player), "Player remained in previous field");
                }
            }
        }

        private static void AssertPosition(NWGameSpace game, int fieldY, int x, int y, int turn)
        {
            Player player = game.Player;
            NWField field = game.GetField(GlobalVars.Layer_Midgard, 2, fieldY);
            Assert.AreSame(field, player.CurrentField);
            Assert.AreEqual(fieldY == 2 ? GlobalVars.Land_Village : GlobalVars.Land_Forest, field.LandID);
            Assert.IsTrue(field.Visited);
            Assert.AreEqual(x, player.PosX);
            Assert.AreEqual(y, player.PosY);
            Assert.AreSame(player, field.FindCreature(x, y));
            Assert.IsTrue(field.Creatures.IndexOf(player) >= 0);
            Assert.AreEqual(turn, player.Turn);
            Assert.AreEqual(CreatureState.Alive, player.State);
            Assert.Greater(player.HPCur, 0);
        }
    }
}
