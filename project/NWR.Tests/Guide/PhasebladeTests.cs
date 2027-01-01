using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class PhasebladeTests
    {
        [Test]
        public void Phaseblade_PhysicalDamageAndHitRollsWithAndWithoutPhasing()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8",
                SaveLoadScenarios.TestSlot);
            // Characterize the current C# implementation. The Viking adds
            // 15–25 to the blade's 4–16, even after drinking Phasing.
            foreach (bool phased in new[] { false, true }) {
                Assert.AreEqual(19, Strike(phased, 35)); // minimum, hit roll 8
                Assert.AreEqual(41, Strike(phased, 12)); // maximum, hit roll 34
            }

            // At 75 ToHit, the same roll of 35 hits only while solid.
            // The guide's special bonuses do not offset the generic -40.
            Assert.AreEqual(27, Strike(false, 162)); // roll 35
            Assert.AreEqual(0, Strike(true, 162));
            Assert.AreEqual(38, Strike(false, 27));  // roll 74
            Assert.AreEqual(0, Strike(false, 10));   // roll 75
        }

        private static int Strike(bool phased, int seed)
        {
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            hero.Strength = 18;
            hero.ToHit = 75;
            hero.SetAbility(AbilityID.Ab_LongBlade, 0);
            int min = hero.DBMin, max = hero.DBMax;
            var blade = TestWorld.SpawnItem(hero, "Phaseblade", 1, true);
            blade.State = ItemState.is_Normal;
            VillageShop.Equip(game, blade, true);
            Assert.AreEqual(min + 4, hero.DBMin);
            Assert.AreEqual(max + 16, hero.DBMax);
            if (phased) {
                var potion = TestWorld.SpawnItem(hero, "Potion_Phasing", 1, true);
                potion.State = ItemState.is_Normal;
                Act(game, CreatureAction.caItemUse, potion.UID);
            } else {
                Act(game, CreatureAction.caWait, 0);
            }
            Assert.AreEqual(phased, hero.Effects.FindEffectByID(EffectID.eid_Phase) != null);
            Assert.AreSame(blade, hero.PrimaryWeapon);
            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 100;
            rat.ArmorClass = 0;
            rat.SetAbility(AbilityID.Ab_Parry, 0);
            int turn = hero.Turn;
            using (new SeededEngine(seed))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            int damage = 100 - rat.HPCur;
            Assert.AreSame(hero, rat.LastAttacker);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return damage;
        }
    }
}
