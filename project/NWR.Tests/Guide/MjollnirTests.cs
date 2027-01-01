using System;
using NUnit.Framework;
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
    public class MjollnirTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static Item CheckReturned(Player hero, string sign = "Mjollnir")
        {
            var weapon = hero.FindItem(sign);
            Assert.AreEqual(1, CountItems(hero, sign));
            Assert.AreSame(hero, weapon.Owner);
            Assert.IsTrue(weapon.InUse);
            Assert.AreSame(weapon, hero.PrimaryWeapon);
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(weapon.CLSID));
            return weapon;
        }

        [Test]
        public void Throw_ReturnsToHandAfterHitMissAndWallThenThorAcceptsAfterReload()
        {
            CheckThrow(armor: 0, wall: false);
            CheckThrow(armor: 0, wall: false, strength: 19);
            CheckThrow(armor: 0, wall: false, level: 19);
            CheckThrow(armor: 100, wall: false);
            CheckThrow(armor: 0, wall: true);
        }

        private static NWGameSpace Start(bool wall, int startX = 5)
        {
            var root = AppDomain.CurrentDomain.BaseDirectory;
            var game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", Slot);
            game.LoadGame(Slot);
            var hero = game.Player;
            hero.DropAll();
            hero.Strength = 20;
            hero.Level = 20;
            hero.Luck = 10;
            var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
            TestWorld.ClearCreatures(field);
            for (int x = 0; x <= 12; x++) {
                var tile = field.GetTile(x, 8);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = (ushort)(wall && x == 7 ? PlaceID.pid_WallN : PlaceID.pid_Undefined);
            }
            hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, startX, 8, StaticData.MapArea, true, false);
            return game;
        }

        [Test]
        public void ThrowAcrossFieldEdge_OnlyTheNonreturningWeaponLandsInTheNextField()
        {
            CheckBoundary("FlintKnife", returns: false);
            CheckBoundary("Gungnir", returns: true);
            CheckBoundary("Mjollnir", returns: true);
        }

        private static void CheckBoundary(string sign, bool returns)
        {
            using var seed = new SeededEngine(59);
            using var game = Start(wall: false, startX: 3);
            var hero = game.Player;
            var weapon = TestWorld.SpawnItem(hero, sign, 1, true);
            weapon.State = ItemState.is_Normal;
            Act(game, CreatureAction.caItemWear, weapon.UID);
            Assert.AreSame(weapon, hero.PrimaryWeapon);
            int id = weapon.CLSID;
            const int x = StaticData.FieldWidth - 1;
            var west = game.GetField(hero.LayerID, 0, 1);
            var landing = west.GetTile(x, 8);
            landing.Background = PlaceID.pid_Floor;
            landing.Foreground = (ushort)PlaceID.pid_Undefined;
            Assert.IsNull(west.Items.FindByCLSID(id));
            using (new SeededEngine(61))
                Act(game, CreatureAction.caAttackShoot, Directions.GetDirByCoords(3, 8, 0, 8));
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(id));
            if (returns) {
                Assert.AreSame(weapon, CheckReturned(hero, sign));
                Assert.IsNull(west.Items.FindByCLSID(id), sign + " also on the neighboring floor");
            } else {
                Assert.AreSame(weapon, west.FindItem(x, 8));
                Assert.IsNull(hero.FindItem(sign));
            }
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            west = game.GetField(hero.LayerID, 0, 1);
            if (returns) {
                CheckReturned(hero, sign);
                Assert.IsNull(west.Items.FindByCLSID(id));
            } else {
                Assert.IsNull(hero.FindItem(sign));
                Assert.AreEqual(id, west.FindItem(x, 8).CLSID);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CheckThrow(int armor, bool wall, int strength = 20, int level = 20)
        {
            using var seed = new SeededEngine(59);
            using var game = Start(wall);
            var hero = game.Player;
            hero.Strength = strength;
            hero.Level = level;
            var hammer = TestWorld.SpawnItem(hero, "Mjollnir", 1, true);
            hammer.State = ItemState.is_Normal;
            Act(game, CreatureAction.caItemWear, hammer.UID);
            Assert.AreSame(hammer, CheckReturned(hero));
            var rat = game.AddCreatureEx(hero.LayerID, 1, 1, 9, 8, game.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 200;
            rat.ArmorClass = armor;
            int turn = hero.Turn;
            int dir = Directions.GetDirByCoords(5, 8, 9, 8);
            using (new SeededEngine(61))
                game.DoPlayerAction(CreatureAction.caAttackShoot, dir);
            int damage = 200 - rat.HPCur;
            // A missed roll still sets LastAttacker. The wall prevents the attack entirely.
            Assert.AreSame(wall ? null : hero, rat.LastAttacker);
            if (!wall && armor == 0) {
                // Compare against live weapon data, not a prescribed guide damage range.
                int bonus = (int)Math.Round(hero.Strength / 14.0 + hero.Luck / 40.0 + hero.Level / 6.0);
                int baseDamage = damage - bonus - hammer.Bonus;
                Assert.That(baseDamage, Is.InRange(hammer.GetAttribute(ItemAttribute.ia_DamageMin),
                    hammer.GetAttribute(ItemAttribute.ia_DamageMax)));
            } else {
                Assert.AreEqual(0, damage);
            }
            Assert.AreSame(hammer, CheckReturned(hero));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreSame(hammer, CheckReturned(hero));
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            hammer = CheckReturned(hero);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
            var thor = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thor);
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
            Assert.AreEqual(0, CountItems(hero, "Mjollnir"));
            Assert.AreEqual(1, CountItems(thor, "Mjollnir"));
            Assert.AreSame(hammer, thor.FindItem("Mjollnir"));
            Assert.AreSame(thor, hammer.Owner);
            Assert.IsNull(hero.PrimaryWeapon);
            Assert.IsTrue(QuestValidationTests.RequireQuest(game, GlobalVars.iid_Mjollnir).IsComplete);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
