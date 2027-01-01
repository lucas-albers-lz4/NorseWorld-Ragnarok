using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ScytheTests
    {
        [Test]
        public void GeneratedHelaDropsNoScytheBeforeOrAfterTheExchange()
        {
            using var seed = new SeededEngine(58);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            game.InitBegin();
            game.SelectHero("Viking", "Witness");
            game.InitEnd();
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            Assert.IsNotNull(hela);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Niflheim, 2, 2), hela.CurrentField);
            Assert.AreEqual(0, hela.Items.Count);
            Assert.IsNull(hela.PrimaryWeapon);
            Assert.AreEqual(55, hela.DBMin);
            Assert.AreEqual(100, hela.DBMax);

            // Isolate the final blow on dry ground. Stage the soul, not a second Hela.
            DisruptionHornTests.Chamber(game);
            TestWorld.ApplyEffect(game.Player, EffectID.eid_Invulnerable);
            game.Player.FindItem("Ring_SoulTrapping").Bonus = GlobalVars.cid_Thokk;
            Assert.AreSame(hela, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Hela));
            game.SaveGame(9);
            foreach (bool exchange in new[] { false, true }) {
                game.LoadGame(9);
                var hero = game.Player;
                hela = game.FindCreature(GlobalVars.cid_Hela);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
                if (exchange) {
                    Act(game, CreatureAction.caWait, 0);
                    Assert.IsNotNull(hela.FindItem("Ring_SoulTrapping"));
                    Assert.IsNotNull(game.FindCreature(GlobalVars.cid_Balder));
                }
                hero.ToHit = 200;
                hela.HPCur = 1;
                using (new SeededEngine(12))
                    Act(game, CreatureAction.caAttackMelee,
                        Directions.GetDirByCoords(hero.PosX, hero.PosY, hela.PosX, hela.PosY));
                Assert.AreEqual(CreatureState.Dead, hela.State);
                Assert.AreSame(hero, hela.LastAttacker);

                game.SaveGame(10);
                game.LoadGame(10);
                var floor = game.Player.CurrentField.Items;
                var body = (Item)floor.FindByCLSID(GlobalVars.iid_DeadBody);
                Assert.IsNotNull(body);
                var remains = (NWCreature)body.Contents[0];
                Assert.AreEqual(GlobalVars.cid_Hela, remains.CLSID);
                Assert.IsNull(remains.FindItem("Scythe"));
                Assert.IsNull(floor.FindByCLSID(game.FindDataEntry("Scythe").GUID));
                Assert.IsNull(game.Player.FindItem("Scythe"));
                int ring = GlobalVars.iid_SoulTrapping_Ring;
                var dropped = (Item)floor.FindByCLSID(ring);
                var kept = game.Player.FindItem("Ring_SoulTrapping");
                Assert.AreEqual(exchange, dropped != null);
                Assert.AreEqual(!exchange, kept != null);
                Assert.AreEqual(GlobalVars.cid_Thokk, (dropped ?? kept).Bonus);
                Assert.AreEqual(exchange, QuestValidationTests.RequireQuest(game, ring).IsComplete);
                // Killing Hela frees Balder even without handing in the ring.
                var asgard = game.GetField(GlobalVars.Layer_Asgard, 1, 0).Creatures;
                int released = 0;
                for (int i = 0; i < asgard.Count; i++)
                    if (asgard[i].CLSID == GlobalVars.cid_Balder) released++;
                Assert.AreEqual(1, released);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void HelaStartsWithoutTheScytheButAStagedCopyWorksAfterReload()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            Assert.IsNotNull(hela);
            Assert.IsNull(hela.FindItem("Scythe"));

            // Isolate combat from the unresolved acquisition route on p. 21.
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            int min = hero.DBMin, max = hero.DBMax;
            var scythe = TestWorld.SpawnItem(hero, "Scythe", 1, true);
            scythe.State = ItemState.is_Normal;
            VillageShop.Equip(game, scythe, true);
            Assert.AreSame(scythe, hero.PrimaryWeapon);
            Assert.AreEqual(min + 60, hero.DBMin);
            Assert.AreEqual(max + 360, hero.DBMax);

            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Assert.AreEqual(1, CountItems(hero, "Scythe"));
            Assert.AreSame(hero.FindItem("Scythe"), hero.PrimaryWeapon);
            Assert.AreEqual(min + 60, hero.DBMin);
            Assert.AreEqual(max + 360, hero.DBMax);
            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 500;
            int turn = hero.Turn;
            using (new SeededEngine(12))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            Assert.That(500 - rat.HPCur, Is.InRange(min + 60, max + 360));
            Assert.AreSame(hero, rat.LastAttacker);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            Assert.AreEqual(min, hero.DBMin);
            Assert.AreEqual(max, hero.DBMax);
            int swords = CountItems(hero, "BlackSword");
            var wand = PickUpWand(hero, 56);
            Wish(hero, wand, "Scythe");
            Assert.AreEqual(1, CountItems(hero, "Scythe"));
            Assert.AreEqual(swords + 1, CountItems(hero, "BlackSword"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
