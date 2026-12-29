using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class LycanthropyEffectsTests
    {
        // FORM-04. A Gnome has no ring slot until the seeded Weird Fume attack.
        // Supply Ashes and trigger lycanthropy directly, then save one tick before expiry.
        [Test]
        public void SavedWerewolf_RestoresGnomeAndFreeFingerAfterCursedRingDrops()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using (new SeededEngine(48)) {
                BSLib.ExtPoint tile;
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var gnome = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Gnome").GUID);
                    Assert.IsNotNull(gnome);
                    tile = gnome.Location;
                    Assert.AreEqual(50f, gnome.Weight);
                    var ring = Item.CreateItem(gnome, game.FindDataEntry("Ring_Ashes").GUID, true);
                    ring.State = ItemState.is_Cursed;
                    Assert.IsFalse(gnome.CanBeUsed(ring));
                    var fume = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("WeirdFume").GUID);
                    Assert.IsTrue(fume.IsNear(tile));
                    using (new SeededEngine(5)) fume.Brain.Attack(gnome, false);
                    WearCursedRing(gnome, ring);

                    gnome.UseEffect(EffectID.eid_Lycanthropy, null, InvokeMode.im_ItSelf, null);
                    Assert.AreSame(ring, CheckDroppedRing(game, tile, transformed: true));
                    gnome.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var ring = CheckDroppedRing(game, tile, transformed: true);
                    var wolf = (NWCreature)game.Player.CurrentField.FindCreature(tile.X, tile.Y);
                    wolf.Stamina = 0; // Keep the restored Gnome on the drop tile.
                    wolf.DoTurn();
                    Assert.AreSame(ring, CheckDroppedRing(game, tile, transformed: false));
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var ring = CheckDroppedRing(game, tile, transformed: false);
                    var gnome = (NWCreature)game.Player.CurrentField.FindCreature(tile.X, tile.Y);
                    gnome.PickupItem(ring);
                    Assert.AreEqual(-1, gnome.CurrentField.Items.IndexOf(ring));
                    WearCursedRing(gnome, ring);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void WearCursedRing(NWCreature gnome, Item ring)
        {
            Assert.AreSame(gnome, ring.Owner);
            Assert.AreEqual(1f, gnome.TotalWeight);
            Assert.AreEqual(0, gnome.GetAbility(AbilityID.Resist_Heat));
            Assert.IsTrue(gnome.CanBeUsed(ring));
            gnome.WearItem(ring);
            gnome.RemoveItem(ring);
            Assert.IsTrue(ring.InUse);
            Assert.AreSame(ring, gnome.Body.Parts.Single(p => p.Type == (int)BodypartType.bp_Finger).Item);
            Assert.AreEqual(1, gnome.GetAbility(AbilityID.Resist_Heat));
        }

        private static Item CheckDroppedRing(NWGameSpace game, BSLib.ExtPoint tile, bool transformed)
        {
            var target = (NWCreature)game.Player.CurrentField.FindCreature(tile.X, tile.Y);
            Assert.IsNotNull(target);
            Assert.AreEqual(game.FindDataEntry(transformed ? "Werewolf" : "Gnome").GUID, target.CLSID);
            Assert.AreEqual(transformed ? 75f : 50f, target.Weight);
            Assert.AreEqual(transformed, target.Prowling);
            Assert.AreEqual(0, target.Items.Count);
            Assert.AreEqual(0f, target.TotalWeight);
            Assert.AreEqual(0, target.GetAbility(AbilityID.Resist_Heat));
            var ring = DroppedGear(game.Player, tile, "Ring_Ashes");
            Assert.IsNull(target.Body.GetOccupiedPart(ring));
            Assert.AreEqual(!transformed, target.CanBeUsed(ring));
            return ring;
        }

        // Stage Ashes, both curses, the infection roll and the last forced tick.
        // A forced drop frees the slots and ends bonuses without lifting a curse.
        [Test]
        public void Lycanthropy_DropsCursedGearWithoutRestoringItsBonusesAfterReload()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using (new SeededEngine(58)) {
                BSLib.ExtPoint start;
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    start = hero.Location;
                    var ring = TestWorld.SpawnItem(hero, "Ring_Ashes", 1, true);
                    var mace = hero.PrimaryWeapon;
                    Assert.AreEqual("Mace", mace.Entry.Sign);
                    ring.State = mace.State = ItemState.is_Cursed;
                    hero.WearItem(ring);
                    hero.RemoveItem(ring);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(ring));
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(mace));
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                    Assert.AreEqual(17, hero.DBMin);
                    Assert.AreEqual(33, hero.DBMax);

                    hero.UseEffect(EffectID.eid_Lycanthropy, null, InvokeMode.im_Use, null);
                    using (new SeededEngine(14)) TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(GlobalVars.cid_Werewolf, hero.CLSID);
                    Assert.AreEqual(TurnState.Skip, game.TurnState);
                    Assert.AreEqual(1, hero.Turn);
                    Assert.AreSame(ring, DroppedGear(hero, start, "Ring_Ashes"));
                    Assert.AreSame(mace, DroppedGear(hero, start, "Mace"));
                    hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                    game.ProcessGameStep();
                    game.ProcessGameStep();
                    CheckUnarmedViking(game, start);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    CheckUnarmedViking(game, start);
                    var ring = DroppedGear(hero, start, "Ring_Ashes");
                    int dir = Directions.GetDirByCoords(hero.PosX, hero.PosY, start.X, start.Y);
                    game.DoPlayerAction(CreatureAction.caMove, dir);
                    game.ProcessGameStep();
                    Assert.AreEqual(start, hero.Location);
                    game.DoPlayerAction(CreatureAction.caItemPickup, ring.UID);
                    game.ProcessGameStep();
                    Assert.AreSame(ring, hero.FindItem("Ring_Ashes"));
                    Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(ring));
                    CheckRecoveredRing(game);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    CheckRecoveredRing(game);
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_Ashes");
                    game.DoPlayerAction(CreatureAction.caItemWear, ring.UID);
                    game.ProcessGameStep();
                    Assert.AreEqual(5, hero.Turn);
                    hero.RemoveItem(ring);
                    Assert.IsTrue(ring.InUse);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(ring));
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static Item DroppedGear(Player hero, BSLib.ExtPoint start, string sign)
        {
            Item found = null;
            var floor = hero.CurrentField.Items;
            for (int i = 0; i < floor.Count; i++) {
                if (floor[i].Entry.Sign != sign || !floor[i].Location.Equals(start)) continue;
                Assert.IsNull(found, sign);
                found = floor[i];
            }
            Assert.IsNotNull(found, sign);
            Assert.AreSame(hero.CurrentField, found.Owner);
            Assert.AreEqual(ItemState.is_Cursed, found.State);
            Assert.IsFalse(found.InUse, sign + " is on the ground");
            return found;
        }

        private static void CheckUnarmedViking(NWGameSpace game, BSLib.ExtPoint start)
        {
            var hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(2, hero.Turn);
            Assert.AreEqual(GlobalVars.cid_Viking, hero.CLSID);
            Assert.IsFalse(hero.Prowling);
            Assert.AreEqual(0, hero.Items.Count);
            Assert.AreEqual(0f, hero.TotalWeight);
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
            Assert.AreEqual(15, hero.DBMin);
            Assert.AreEqual(25, hero.DBMax);
            Assert.AreEqual(0, hero.ArmorClass);
            Assert.IsTrue(hero.CanBeUsed(DroppedGear(hero, start, "Mace")));
            Assert.IsTrue(hero.CanBeUsed(DroppedGear(hero, start, "Ring_Ashes")));
        }

        private static void CheckRecoveredRing(NWGameSpace game)
        {
            var hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(4, hero.Turn);
            Assert.AreEqual(1, hero.Items.Count);
            var ring = hero.FindItem("Ring_Ashes");
            Assert.AreSame(hero, ring.Owner);
            Assert.AreEqual(ring.Weight, hero.TotalWeight);
            Assert.AreEqual(ItemState.is_Cursed, ring.State);
            Assert.IsFalse(ring.InUse);
            Assert.IsNull(hero.Body.GetOccupiedPart(ring));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
        }

        [Test]
        public void Lycanthropy_ReplacingEffectsDuringTick_StopsOldList()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            NWGameSpace game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            Player player = game.Player;
            EffectsList effects = player.Effects;

            // Force the usual random trigger, with two earlier entries still awaiting a tick.
            effects.Add(new Effect(game, player, EffectID.eid_Blindness, null, EffectAction.ea_Persistent, 5, 1));
            effects.Add(new Effect(game, player, EffectID.eid_Blessing, null, EffectAction.ea_Persistent, 5, 1));
            var trigger = new Effect(game, player, EffectID.eid_Lycanthropy, null, EffectAction.ea_EachTurn, 5, 1);
            effects.Add(trigger);
            effects.Execute();

            Assert.IsTrue(player.Prowling);
            Assert.AreEqual(1, effects.Count);
            Effect prowling = effects.FindEffectByID(EffectID.eid_Prowling);
            Assert.IsNotNull(prowling);
            // Execute catches and logs invalid indexes, so an exception assertion alone misses the bug.
            StringAssert.DoesNotContain("EffectsList.execute():", File.ReadAllText(HarnessBootstrap.LogPath));
            Assert.AreEqual(5, trigger.Duration, "The discarded effect must not keep ticking.");

            int duration = prowling.Duration;
            effects.Execute();
            Assert.AreEqual(duration - 1, prowling.Duration);
            player.ProwlingEnd();
            effects.Clear();
        }
    }
}
