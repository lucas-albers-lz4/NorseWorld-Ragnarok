using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Specials;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RevivalTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static Item Carry(NWGameSpace game, string sign = "Rat")
        {
            var hero = game.Player;
            var village = hero.CurrentField;
            Assert.IsNull(village.FindCreature(32, 11));
            var victim = game.AddCreatureEx(hero.LayerID, 2, 2, 32, 11, game.FindDataEntry(sign).GUID);
            if (victim is IvyCreeper ivy) {
                var branch = ivy.Add();
                branch.X = 31;
                branch.Y = 11;
            }
            victim.Death("revival test", null);
            game.PrepareFieldTurn(village, true);
            for (int i = 0; i < village.Items.Count; i++) {
                var body = village.Items[i];
                if (body.CLSID == GlobalVars.iid_DeadBody && body.Contents[0] == victim) {
                    hero.PickupItem(body);
                    Assert.AreSame(hero, body.Owner);
                    return body;
                }
            }
            throw new InvalidOperationException("Missing corpse of " + sign);
        }

        // Keep only the player's tile accessible in the radius-three search.
        private static void BlockNeighbors(Player hero)
        {
            var field = hero.CurrentField;
            for (int x = hero.PosX - 3; x <= hero.PosX + 3; x++) {
                for (int y = hero.PosY - 3; y <= hero.PosY + 3; y++) {
                    if (field.IsValid(x, y) && !hero.Location.Equals(x, y))
                        field.GetTile(x, y).Foreground = PlaceID.pid_DungeonWall;
                }
            }
        }

        private static void Open(NWField field, int x, int y)
        {
            Assert.IsNull(field.FindCreature(x, y));
            field.GetTile(x, y).Background = PlaceID.pid_Grass;
            field.GetTile(x, y).Foreground = PlaceID.pid_Undefined;
        }

        [Test]
        public void SameField_FreeAndOccupiedTilesSurviveReload()
        {
            Revive(false, false);
            Revive(false, true);
        }

        [Test]
        public void CarriedAcrossFields_FreeTileSurvivesReload()
        {
            Revive(true, false);
        }

        [Test]
        public void AnimationAcrossFields_PreservesBothOccupantsThroughReload()
        {
            Revive(true, true);
        }

        private static void Revive(bool cross, bool animate)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(90)) {
                int x, y, count;
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var village = hero.CurrentField;
                    var body = Carry(game);
                    var rat = (NWCreature)body.Contents[0];
                    if (cross) hero.TransferTo(hero.LayerID, 2, 3, 47, 0, StaticData.MapArea, true, false);
                    var field = hero.CurrentField;
                    x = hero.PosX;
                    y = hero.PosY + 1;
                    if (cross) {
                        // The old bug wrote the new coordinates into the village.
                        Open(village, x, y);
                        game.AddCreatureEx(hero.LayerID, 2, 2, x, y, game.FindDataEntry("Retchweed").GUID);
                        Assert.IsNull(village.FindCreature(x + 1, y));
                    }
                    count = field.Creatures.Count;
                    if (animate) BlockNeighbors(hero);
                    Open(field, x, y);
                    if (animate) {
                        var ext = new EffectExt();
                        ext.SetParam(EffectParams.ep_Item, body);
                        EffectsFactory.e_Animation(EffectID.eid_Animation, hero, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
                        Assert.AreEqual(hero.Alignment, rat.Alignment);
                    } else {
                        Assert.AreSame(rat, game.RespawnDeadBody(field, new ExtPoint(x, y), body));
                    }
                    Assert.AreEqual(-1, hero.Items.IndexOf(body));
                    Assert.AreSame(rat, Check(game, cross, x, y, count));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var rat = Check(game, cross, x, y, count);
                    var field = game.Player.CurrentField;
                    Open(field, x + 1, y);
                    rat.MoveTo(x + 1, y);
                    Assert.IsNull(field.FindCreature(x, y));
                    Assert.AreSame(rat, Check(game, cross, x + 1, y, count));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static NWCreature Check(NWGameSpace game, bool cross, int x, int y, int count)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreSame(hero, field.FindCreature(hero.PosX, hero.PosY));
            Assert.AreEqual(count + 1, field.Creatures.Count);
            var rat = (NWCreature)field.Creatures.SearchItemByPos(x, y);
            Assert.IsNotNull(rat);
            Assert.AreEqual("Rat", rat.Entry.Sign);
            Assert.AreEqual(CreatureState.Alive, rat.State);
            Assert.AreSame(field, rat.Owner);
            Assert.AreEqual(hero.LayerID, rat.LayerID);
            Assert.AreEqual(field.Coords, rat.Field);
            Assert.AreSame(field, rat.CurrentField);
            Assert.AreSame(rat, field.FindCreature(x, y));
            if (cross) {
                var village = game.GetField(hero.LayerID, 2, 2);
                Assert.AreEqual(-1, village.Creatures.IndexOf(rat));
                Assert.AreEqual("Retchweed", ((NWCreature)village.FindCreature(47, 1)).Entry.Sign);
                Assert.IsNull(village.FindCreature(48, 1));
            }
            return rat;
        }

        [Test]
        public void SegmentedBodies_LeaveOldHeadAndBranchTilesAlone()
        {
            foreach (string sign in new[] { "IvyCreeper", "Snake" }) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using (new SeededEngine(90))
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var body = Carry(game, sign);
                    var field = hero.CurrentField;
                    int x = sign == "Snake" ? 32 : 31;
                    Open(field, x, 11);
                    var guard = game.AddCreatureEx(hero.LayerID, 2, 2, x, 11, game.FindDataEntry("Retchweed").GUID);
                    Assert.IsNotNull(guard);
                    Open(field, 33, 12);
                    var creature = game.RespawnDeadBody(field, new ExtPoint(33, 12), body);
                    Assert.AreSame(guard, field.FindCreature(x, 11), sign);
                    Assert.IsNotNull(creature);
                    Assert.AreSame(creature, field.FindCreature(33, 12));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void Corner_IsValidButAdjacentFieldsAreNot()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(90))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var body = Carry(game);
                var field = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2);
                Open(field, 1, 1);
                hero.TransferTo(field.Layer.EntryID, 1, 2, 1, 1, StaticData.MapArea, true, false);
                BlockNeighbors(hero);
                Assert.IsNull(game.RespawnDeadBody(field, hero.Location, body));
                Open(field, 0, 0);
                var rat = game.RespawnDeadBody(field, hero.Location, body);
                Assert.IsNotNull(rat);
                Assert.AreSame(field, rat.CurrentField);
                Assert.AreSame(rat, field.FindCreature(0, 0));
                Assert.AreSame(hero, field.FindCreature(1, 1));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void NoFreeTile_KeepsCorpseAndCasterForBothEffects()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(90))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var body = Carry(game);
                var rat = (NWCreature)body.Contents[0];
                var ext = new EffectExt();
                ext.SetParam(EffectParams.ep_Item, body);
                BlockNeighbors(hero);
                int count = hero.CurrentField.Creatures.Count;
                EffectsFactory.e_Animation(EffectID.eid_Animation, hero, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                Assert.AreEqual(CreatureState.Dead, rat.State);
                EffectsFactory.e_GolemCreation(EffectID.eid_GolemCreation, hero, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                Assert.AreEqual(count, hero.CurrentField.Creatures.Count);
                Assert.AreSame(rat, body.Contents[0]);
                Assert.AreEqual(CreatureState.Dead, rat.State);
                Assert.GreaterOrEqual(hero.Items.IndexOf(body), 0);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
