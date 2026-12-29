using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Creatures
{
    [TestFixture]
    public class PursuitTests
    {
        private static NWGameSpace Start()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            var game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            return game;
        }

        [Test]
        public void ThorApproachesForMeleeOnlyWhenHammerCannotHitAtRange()
        {
            using (new SeededEngine(59)) {
                var game = Start();
                var hero = game.Player;
                var hammer = TestWorld.SpawnItem(hero, "Mjollnir", 1, true);
                var thor = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thor);
                TestWorld.RunTurns(game, 1);
                Assert.AreSame(thor, hammer.Owner);
                Assert.IsTrue(hammer.InUse);

                // A straight corridor rules out diagonal steps and intervening creatures.
                var field = hero.CurrentField;
                for (int x = 4; x <= 10; x++) {
                    for (int y = 9; y <= 11; y++) {
                        Assert.IsNull(field.FindCreature(x, y));
                        var tile = field.GetTile(x, y);
                        tile.Background = PlaceID.pid_Floor;
                        tile.Foreground = (ushort)(y == 10 ? PlaceID.pid_Undefined : PlaceID.pid_WallN);
                    }
                }
                var serpent = game.FindCreature(GlobalVars.cid_Jormungand);
                thor.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, 5, 10, StaticData.MapArea, true, false);
                serpent.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, 8, 10, StaticData.MapArea, true, false);
                Assert.IsTrue(thor.CanShoot(serpent));
                int hp = serpent.HPCur;
                thor.Brain.Attack(serpent, true);
                Assert.AreEqual(new ExtPoint(5, 10), thor.Location, "remote-only must not approach");
                Assert.IsNull(serpent.LastAttacker, "remote-only must not waste a throw");

                thor.Brain.Attack(serpent, false);
                Assert.AreEqual(new ExtPoint(6, 10), thor.Location);
                thor.Brain.Attack(serpent, false);
                Assert.AreEqual(new ExtPoint(7, 10), thor.Location);
                Assert.IsNull(serpent.LastAttacker);
                Assert.AreEqual(hp, serpent.HPCur);
                thor.Brain.Attack(serpent, false);
                Assert.AreSame(thor, serpent.LastAttacker);
                Assert.Less(serpent.HPCur, hp, "only melee can damage this target");

                var rat = game.AddCreatureEx(hero.LayerID, hero.Field.X, hero.Field.Y, 4, 10, game.FindDataEntry("Rat").GUID);
                Assert.IsTrue(thor.CanShoot(rat));
                thor.Brain.Attack(rat, false);
                Assert.AreEqual(new ExtPoint(7, 10), thor.Location);
                Assert.AreSame(thor, rat.LastAttacker);
                Assert.AreEqual(CreatureState.Dead, rat.State, "throw against a vulnerable target");
                Assert.IsTrue(hammer.InUse);
            }
        }

        [Test]
        public void PlayerThrowsOneWeaponAtTheRangeLimitAndSpendsOneTurn()
        {
            CheckPlayerThrow("FlintKnife", 24, 24, 4, 8);
            CheckPlayerThrow("FlintKnife", 24, 25, 0, 0);
            CheckPlayerThrow("CrudeSpear", 22, 22, 8, 11);
            CheckPlayerThrow("CrudeSpear", 22, 23, 0, 0);
        }

        private static void CheckPlayerThrow(string sign, int range, int distance, int minDamage, int maxDamage)
        {
            const int startX = 5;
            const int y = 8;
            const int ratHP = 30;
            int landX = startX + range;
            int targetX = startX + distance;
            int turn;
            ExtPoint ratLocation;
            int ratHealth;
            string attempt = sign + " at " + distance + " tiles";
            using (new SeededEngine(59)) {
                using (var game = Start()) {
                    var hero = game.Player;
                    hero.DropAll();
                    hero.Strength = 34;
                    hero.Luck = 10;
                    hero.Level = 1;

                    var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
                    for (int x = startX; x <= targetX; x++) {
                        Assert.IsNull(field.FindCreature(x, y), attempt);
                        Assert.IsNull(field.FindItem(x, y), attempt);
                        var tile = field.GetTile(x, y);
                        tile.Background = PlaceID.pid_Floor;
                        tile.Foreground = (ushort)PlaceID.pid_Undefined;
                    }
                    hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, startX, y, StaticData.MapArea, true, false);
                    var rat = game.AddCreatureEx(hero.LayerID, 1, 1, targetX, y, game.FindDataEntry("Rat").GUID);
                    Assert.AreSame(rat, field.FindCreature(targetX, y), attempt);
                    rat.HPMax = rat.HPCur = ratHP;

                    var weapon = TestWorld.SpawnItem(hero, sign, 1, true);
                    Assert.IsNotNull(weapon, attempt);
                    weapon.Count = 2;
                    weapon.Bonus = 0;
                    weapon.State = ItemState.is_Normal;
                    hero.WearItem(weapon);
                    Assert.AreSame(weapon, hero.PrimaryWeapon, attempt);

                    turn = hero.Turn;
                    int floorItems = field.Items.Count;
                    int dir = Directions.GetDirByCoords(startX, y, targetX, y);
                    // Measure the impact before the scheduler can move the rat or recover its HP.
                    using (new SeededEngine(61)) {
                        game.DoPlayerAction(CreatureAction.caAttackShoot, dir);
                    }

                    int damage = ratHP - rat.HPCur;
                    Console.WriteLine("{0}: damage {1}, pack {2}, impact turn {3}", attempt, damage, weapon.Count, hero.Turn);
                    Assert.That(damage, Is.InRange(minDamage, maxDamage), attempt);
                    Assert.AreSame(distance == range ? hero : null, rat.LastAttacker, attempt);
                    Assert.AreSame(weapon, hero.PrimaryWeapon, attempt);
                    Assert.AreEqual(1, weapon.Count, attempt);
                    Assert.AreEqual(floorItems + 1, field.Items.Count, attempt);
                    AssertGroundWeapon((Item)field.FindItem(landX, y), sign, attempt);
                    if (targetX != landX) {
                        Assert.IsNull(field.FindItem(targetX, y), attempt);
                    }
                    Assert.AreEqual(turn, hero.Turn, attempt);
                    Assert.AreEqual(TurnState.Done, game.TurnState, attempt);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn, attempt);
                    Assert.AreEqual(TurnState.Wait, game.TurnState, attempt);

                    ratLocation = rat.Location;
                    ratHealth = rat.HPCur;
                    game.SaveGame(SaveLoadScenarios.TestSlot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (var loaded = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                    loaded.LoadGame(SaveLoadScenarios.TestSlot);
                    var hero = loaded.Player;
                    Assert.AreEqual(turn + 1, hero.Turn, attempt);
                    Assert.AreEqual(34, hero.Strength, attempt);
                    Assert.IsNotNull(hero.PrimaryWeapon, attempt);
                    Assert.AreEqual(sign, hero.PrimaryWeapon.Entry.Sign, attempt);
                    Assert.AreEqual(1, hero.PrimaryWeapon.Count, attempt);
                    var field = hero.CurrentField;
                    AssertGroundWeapon((Item)field.FindItem(landX, y), sign, attempt);
                    var rat = (NWCreature)field.FindCreature(ratLocation.X, ratLocation.Y);
                    Assert.IsNotNull(rat, attempt);
                    Assert.AreEqual("Rat", rat.Entry.Sign, attempt);
                    Assert.AreEqual(ratHealth, rat.HPCur, attempt);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void AssertGroundWeapon(Item item, string sign, string attempt)
        {
            Assert.IsNotNull(item, attempt);
            Assert.AreEqual(sign, item.Entry.Sign, attempt);
            Assert.AreEqual(1, item.Count, attempt);
            Assert.IsFalse(item.InUse, attempt);
        }

        [Test]
        public void DetourUsesFirstFreeStep_EvenWhenDestinationIsOccupied()
        {
            var game = Start();
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
            // A wall forces a detour. The only free first step is northeast.
            for (int x = 39; x <= 43; x++) {
                for (int y = 5; y <= 9; y++) {
                    Assert.IsNull(field.FindCreature(x, y));
                    var tile = field.GetTile(x, y);
                    tile.Background = PlaceID.pid_Floor;
                    tile.Foreground = PlaceID.pid_WallN;
                }
            }
            foreach (var pt in new[] { new ExtPoint(40, 7), new ExtPoint(41, 6), new ExtPoint(42, 7) }) {
                field.GetTile(pt.X, pt.Y).Foreground = PlaceID.pid_Undefined;
            }
            hero.TransferTo(GlobalVars.Layer_Asgard, 1, 0, 40, 7, StaticData.MapArea, true, false);
            var goal = new ExtPoint(42, 7);
            var first = new ExtPoint(41, 6);
            Assert.IsFalse(hero.CanMove(field, 41, 7));
            Assert.AreEqual(first, hero.GetStep(goal), "empty destination");

            int rat = game.FindDataEntry("Rat").GUID;
            var target = game.AddCreatureEx(hero.LayerID, 1, 0, goal.X, goal.Y, rat);
            Assert.AreSame(target, field.FindCreature(goal.X, goal.Y));
            Assert.AreEqual(first, hero.GetStep(goal), "approach an occupied destination");
            var blocker = game.AddCreatureEx(hero.LayerID, 1, 0, first.X, first.Y, rat);
            Assert.AreSame(blocker, field.FindCreature(first.X, first.Y));
            Assert.IsTrue(hero.GetStep(goal).IsEmpty, "an occupied intermediate tile still blocks the route");
        }

        [Test]
        public void VigridCombatantsInflictDamageWhileHeroWaitsInMidgard()
        {
            using (new SeededEngine(59)) {
                var game = Start();
                using (new SeededEngine(59)) {
                    game.DoRagnarok();
                }
                var field = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
                Assert.AreEqual(GlobalVars.Land_Vigrid, field.LandID);
                Assert.AreEqual(10, field.Creatures.Count);
                var fighters = new NWR.Creatures.NWCreature[10];
                int[] hp = new int[fighters.Length];
                for (int i = 0; i < fighters.Length; i++) {
                    fighters[i] = field.Creatures[i];
                    hp[i] = fighters[i].HPCur;
                }
                TestWorld.RunTurns(game, 10);
                Assert.AreEqual(GlobalVars.Layer_Midgard, game.Player.LayerID);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                bool damaged = false;
                for (int i = 0; i < fighters.Length; i++) {
                    if (fighters[i].HPCur < hp[i]) damaged = true;
                }
                Assert.IsTrue(damaged, "all combatants still at starting HP");
            }
        }
    }
}
