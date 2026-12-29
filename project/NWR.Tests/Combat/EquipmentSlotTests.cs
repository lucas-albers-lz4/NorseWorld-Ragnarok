using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Combat
{
    [TestFixture]
    public class EquipmentSlotTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start()
        {
            var game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            return game;
        }

        private static Item Supply(Player player, string sign)
        {
            Item item = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            return item;
        }

        private static NWGameSpace Reload(NWGameSpace game)
        {
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
        }

        // Guide pp. 40, 54 and 56. Compare the same hero with the matching
        // resistance ring on and off, isolating the climate from enemy turns.
        private static void CheckClimate(string sign, bool bridge, int message)
        {
            var game = Start();
            var player = game.Player;
            Item ring = Supply(player, sign);
            player.WearItem(ring);
            Assert.IsTrue(ring.InUse);
            if (bridge) {
                player.TransferTo(GlobalVars.Layer_Midgard, 1, 6, 46, 1, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Land_Bifrost, player.CurrentField.LandID);
            } else {
                // Exclude incidental hazards from a random landing in Niflheim.
                var field = game.GetField(GlobalVars.Layer_Niflheim, 0, 0);
                Assert.IsNull(field.FindCreature(40, 8));
                var tile = field.GetTile(40, 8);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = PlaceID.pid_Undefined;
                player.TransferTo(GlobalVars.Layer_Niflheim, 0, 0, 40, 8, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Layer_Niflheim, player.LayerID);
            }
            player.DoTurn();
            Assert.AreEqual(CreatureState.Alive, player.State, "protected before reload");
            player = Reload(game).Player;
            player.DoTurn();
            Assert.AreEqual(CreatureState.Alive, player.State, "protected after reload");
            player.RemoveItem(player.FindItem(sign));
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(1)) {
                player.DoTurn();
            }
            Assert.AreEqual(CreatureState.Dead, player.State);
            CollectionAssert.Contains(messages, BaseLocale.Format(message, new object[] { player.Name }));
        }

        [Test]
        public void AshesProtectsOnBifrost_UntilRemoved()
        {
            CheckClimate("Ring_Ashes", true, RS.rs_BifrostFlameDeath);
        }

        [Test]
        public void InsulationProtectsInNiflheim_UntilRemoved()
        {
            CheckClimate("Ring_Insulation", false, RS.rs_NiflheimFrostDeath);
        }

        [Test]
        public void EquippedMaceAndTwoHandedBow_ReserveTheCorrectHandsAfterReload()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            Item mace = player.PrimaryWeapon;
            Assert.IsNotNull(mace);
            Item bow = Supply(player, "LongBow");
            Item shield = Supply(player, "Shield_3");
            Assert.IsFalse(player.CanBeUsed(bow), "mace occupies right hand");
            player.RemoveItem(mace);
            player.WearItem(shield);
            Assert.IsFalse(player.CanBeUsed(bow), "shield occupies left hand");
            player.RemoveItem(shield);
            Assert.IsTrue(player.CanBeUsed(bow));
            player.WearItem(bow);
            Assert.IsFalse(player.CanBeUsed(shield));

            player = Reload(game).Player;
            bow = player.PrimaryWeapon;
            Assert.AreEqual("LongBow", bow.Entry.Sign);
            shield = player.FindItem("Shield_3");
            Assert.IsNotNull(shield);
            Assert.IsFalse(player.CanBeUsed(shield), "loaded bow needs both hands");
            player.RemoveItem(bow);
            Assert.IsTrue(player.CanBeUsed(shield));
            Assert.IsTrue(player.CanBeUsed(player.FindItem("Mace")));
        }

        // Strategy Guide pp. 3, 40, 46 and 48. The fixture has ten fingers.
        [Test]
        public void FullHands_RejectEleventhRingBeforeAndAfterReload()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            Item startingRing = player.FindItem("Ring_SoulTrapping");
            Assert.IsTrue(startingRing.InUse);
            player.RemoveItem(startingRing);
            for (int i = 0; i < 10; i++) {
                Item ring = Supply(player, "Ring_Ashes");
                Assert.IsTrue(player.CanBeUsed(ring));
                player.WearItem(ring);
            }
            Item extra = Supply(player, "Ring_Insulation");
            Assert.IsFalse(player.CanBeUsed(extra));
            player.WearItem(extra);
            Assert.IsFalse(extra.InUse, "no free finger");
            Assert.IsTrue(player.HasAffect(EffectID.eid_Ice));

            player = Reload(game).Player;
            extra = player.FindItem("Ring_Insulation");
            Assert.IsNotNull(extra);
            Assert.IsFalse(player.CanBeUsed(extra));
            Item ashes = player.FindItem("Ring_Ashes");
            player.RemoveItem(ashes);
            Assert.IsTrue(player.CanBeUsed(extra));
            player.WearItem(extra);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Ice));
            Assert.IsFalse(player.HasAffect(EffectID.eid_Fire));
        }

        [Test]
        public void CursedRing_RemovalRefusedWithoutReleasingFinger()
        {
            Player player = Start().Player;
            Item ring = Supply(player, "Ring_Immunity");
            Assert.IsTrue(player.HasAffect(EffectID.eid_Poisoned));
            ring.State = ItemState.is_Cursed;
            player.WearItem(ring);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Poisoned));
            var finger = player.Body.GetOccupiedPart(ring);
            Assert.IsNotNull(finger);
            player.RemoveItem(ring);
            Assert.IsTrue(ring.InUse);
            Assert.AreSame(ring, finger.Item);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Poisoned));
            ring.State = ItemState.is_Normal;
            player.RemoveItem(ring);
            Assert.IsNull(finger.Item);
            Assert.IsTrue(player.HasAffect(EffectID.eid_Poisoned));
        }
    }
}
