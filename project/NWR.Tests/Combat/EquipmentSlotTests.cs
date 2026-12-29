using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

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
