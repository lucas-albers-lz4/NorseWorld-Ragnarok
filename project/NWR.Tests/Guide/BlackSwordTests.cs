using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class BlackSwordTests
    {
        private sealed class Rolls(int contact, int damage) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == 101 ? contact : maxValue == 11 ? damage : base.Next(maxValue);
        }

        // The guide describes a cursed 30–240 weapon with a 95% chance to
        // hurt its user. Record what the actual Mjollnir substitute does.
        [Test]
        public void WishedSwordIsRemovableAndOnlyDealsTheWieldersBaseDamage()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var wand = PickUpWand(hero, 56);
            Wish(hero, wand, "Mjollnir", spendTurn: true);
            Assert.IsNull(hero.FindItem("Mjollnir"));
            Assert.AreEqual(1, CountItems(hero, "BlackSword"));
            var sword = hero.FindItem("BlackSword");
            Assert.AreEqual(ItemState.is_Normal, sword.State);

            DisruptionHornTests.Chamber(game);
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            int min = hero.DBMin, max = hero.DBMax;
            VillageShop.Equip(game, sword, true);
            Assert.AreSame(sword, hero.PrimaryWeapon);
            Assert.AreEqual(min, hero.DBMin);
            Assert.AreEqual(max, hero.DBMax);
            hero.ToHit = 50;
            hero.Strength = 18;
            hero.SetAbility(AbilityID.Ab_LongBlade, 0);
            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.ArmorClass = 0;
            rat.SetAbility(AbilityID.Ab_Parry, 0);
            rat.HPMax = rat.HPCur = 300;
            game.SaveGame(9);

            foreach (var (roll, damage, expected) in new[] { (0, 0, 15), (49, 10, 25), (50, 0, 0) }) {
                game.LoadGame(9);
                hero = game.Player;
                sword = hero.FindItem("BlackSword");
                Assert.AreSame(sword, hero.PrimaryWeapon);
                Assert.AreEqual(ItemState.is_Normal, sword.State);
                Assert.AreEqual(min, hero.DBMin);
                Assert.AreEqual(max, hero.DBMax);
                rat = (NWCreature)hero.CurrentField.FindCreature(hero.PosX - 1, hero.PosY);
                int hp = hero.HPCur, turn = hero.Turn;
                using (new SeededEngine(new Rolls(roll, damage)))
                    game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                // Exclude any retaliation or regeneration during the world step.
                Assert.AreEqual(hp, hero.HPCur, "wielder HP");
                Assert.AreEqual(expected, 300 - rat.HPCur, "target damage");
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
            }
            VillageShop.Equip(game, sword, false);
            game.SaveGame(10);
            game.LoadGame(10);
            Assert.IsNull(game.Player.PrimaryWeapon);
            Assert.IsFalse(game.Player.FindItem("BlackSword").InUse);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
