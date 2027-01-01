using System;
using System.Linq;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using ZRLib.Core.Body;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class WarVestTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start(out Item vest)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            var hero = game.Player;
            var leather = hero.FindItem("LeatherArmor");
            if (leather != null && leather.InUse) VillageShop.Equip(game, leather, false);
            vest = TestWorld.SpawnItem(hero, "WarVest", 1, true);
            vest.State = ItemState.is_Normal;
            return game;
        }

        [Test]
        public void WarVest_PoisonSpikesAndVenomComparedWithBlessedRejuvenation()
        {
            foreach (var (wear, protectedByPotion) in new[] { (false, false), (true, false), (true, true) }) {
                using var seed = new SeededEngine(77);
                using var game = Start(out var vest);
                var hero = game.Player;
                int armor = hero.ArmorClass;
                if (wear) VillageShop.Equip(game, vest, true);
                else Act(game, CreatureAction.caWait, 0);
                // Item.GetAttribute adds one to the listed 20 defense.
                Assert.AreEqual(armor + (wear ? 21 : 0), hero.ArmorClass);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                if (protectedByPotion) {
                    var potion = TestWorld.SpawnItem(hero, "Potion_Rejuvenation", 1, true);
                    potion.State = ItemState.is_Blessed;
                    Act(game, CreatureAction.caItemUse, potion.UID);
                    Assert.AreEqual(100, hero.GetAbility(AbilityID.Resist_Poison));
                }

                // Enough health for even the highest spike damage.
                int x = hero.PosX - 1, y = hero.PosY, strength = hero.Strength;
                hero.HPMax = hero.HPCur = 50;
                hero.CurrentField.GetTile(x, y).Foreground = PlaceID.pid_PoisonSpikeTrap;
                using (new SeededEngine(77))
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtWest);
                Assert.AreEqual(x, hero.PosX);
                Assert.AreEqual(PlaceID.pid_Undefined, hero.CurrentField.GetTile(x, y).Foreground);
                if (protectedByPotion) {
                    Assert.AreEqual(50, hero.HPCur);
                    Assert.AreEqual(strength, hero.Strength);
                } else {
                    Assert.That(50 - hero.HPCur, Is.InRange(15, 30));
                    Assert.That(strength - hero.Strength, Is.InRange(1, 5));
                }
                game.ProcessGameStep();
                var venom = TestWorld.SpawnItem(hero, "Potion_Venom", 1, true);
                venom.State = ItemState.is_Normal;
                using (new SeededEngine(14))
                    Act(game, CreatureAction.caItemUse, venom.UID);
                Assert.IsNull(hero.FindItem("Potion_Venom"));
                Assert.AreSame(wear ? vest : null, hero.Effects.FindEffectByID(EffectID.eid_Immunity)?.Source);
                Assert.AreEqual(protectedByPotion, hero.Effects.FindEffectByID(EffectID.eid_Poisoned) == null);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void WarVest_RecoveryAndMissingPartsComparedWithBlessedCuring()
        {
            using var seed = new SeededEngine(63);
            using var game = Start(out var vest);
            var hero = game.Player;
            hero.Strength = 20;
            hero.HPCur = 3;
            Act(game, CreatureAction.caWait, 0);
            Assert.AreEqual(6, hero.HPCur);

            // Physical damage to a body part and the walking restriction are separate.
            hero.Body.Parts.First(p => p.Type == (int)BodypartType.bp_Eye).State = Bodypart.STATE_DESTROYED;
            hero.AddEffect(EffectID.eid_LegsMissing, ItemState.is_Normal, EffectAction.ea_Persistent, 40, "");
            int x = hero.PosX;
            VillageShop.Equip(game, vest, true);
            Assert.AreEqual(11, hero.HPCur);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            Assert.IsTrue(hero.FindItem("WarVest").InUse);
            Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreEqual(x, hero.PosX);
            Assert.AreEqual(16, hero.HPCur);
            TestWorld.RunTurns(game, 10);
            Assert.AreEqual(hero.HPMax_Renamed, hero.HPCur);
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_LegsMissing));
            Assert.AreEqual(1, hero.Body.Parts.Count(p => p.Type == (int)BodypartType.bp_Eye && p.State == Bodypart.STATE_DESTROYED));
            var cure = hero.FindItem("Potion_Curing");
            cure.State = ItemState.is_Blessed;
            Act(game, CreatureAction.caItemUse, cure.UID);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_LegsMissing));
            Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreEqual(x - 1, hero.PosX);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
