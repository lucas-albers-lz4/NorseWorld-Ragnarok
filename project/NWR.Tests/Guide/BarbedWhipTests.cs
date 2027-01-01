using System;
using NUnit.Framework;
using NWR.Creatures;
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
    public class BarbedWhipTests
    {
        [Test]
        public void BarbedWhip_ExhaustedAndRechargedHitsLeaveHostileDwarfWithItsGear()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8",
                SaveLoadScenarios.TestSlot);
            foreach (bool charged in new[] { false, true }) {
                Strike(charged, 35, 25);
                Strike(charged, 12, 45);
            }
        }

        private static void Strike(bool charged, int attackSeed, int expectedDamage)
        {
            using var seed = new SeededEngine(58);
            using var game = TravelTests.Load();
            ((TestHost)GlobalVars.nwrHost).ForwardQueuedEvents = true;
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            var whip = TestWorld.SpawnItem(hero, "BarbedWhip", 1, true);
            whip.State = ItemState.is_Normal;
            Assert.AreEqual(0, whip.Bonus);
            if (charged) {
                var scroll = TestWorld.SpawnItem(hero, "Scroll_Recharging", 1, true);
                scroll.State = ItemState.is_Normal;
                using (new SeededEngine(8))
                    FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, whip);
            } else {
                Act(game, CreatureAction.caWait, 0);
            }
            int charges = charged ? 15 : 0;
            Assert.AreEqual(charges, whip.Bonus);
            int min = hero.DBMin, max = hero.DBMax;
            VillageShop.Equip(game, whip, true);
            Assert.AreEqual(min + 10, hero.DBMin);
            Assert.AreEqual(max + 20, hero.DBMax);
            hero.ToHit = 150;

            // The dwarf is hostile, carries its own gear and survives even a
            // maximum hit. A death drop cannot masquerade as surrender.
            var field = hero.CurrentField;
            NWCreature dwarf;
            using (new SeededEngine(58))
                dwarf = field.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("LowerDwarf").GUID);
            Assert.IsTrue(dwarf.IsEnemy(hero));
            int hp = dwarf.HPCur;
            Assert.Greater(hp, expectedDamage);
            Assert.Greater(dwarf.Items.Count, 0);
            var inventory = new (Item Gear, int Count)[dwarf.Items.Count];
            for (int i = 0; i < inventory.Length; i++)
                inventory[i] = (dwarf.Items[i], dwarf.Items[i].Count);
            var alignment = dwarf.Alignment;
            int turn = hero.Turn;
            using (new SeededEngine(attackSeed))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            Assert.AreSame(hero, dwarf.LastAttacker);
            Assert.AreEqual(expectedDamage, hp - dwarf.HPCur);
            CheckHit();
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            CheckHit();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void CheckHit()
            {
                Assert.AreSame(whip, hero.PrimaryWeapon);
                Assert.AreEqual(charges, whip.Bonus);
                Assert.AreEqual(CreatureState.Alive, dwarf.State);
                Assert.AreEqual(alignment, dwarf.Alignment);
                Assert.IsTrue(dwarf.IsEnemy(hero));
                Assert.AreEqual(inventory.Length, dwarf.Items.Count);
                foreach (var (gear, count) in inventory) {
                    Assert.AreSame(dwarf, gear.Owner);
                    Assert.AreEqual(count, gear.Count);
                    Assert.GreaterOrEqual(dwarf.Items.IndexOf(gear), 0);
                    Assert.AreEqual(-1, field.Items.IndexOf(gear));
                    Assert.AreEqual(-1, hero.Items.IndexOf(gear));
                }
            }
        }
    }
}
