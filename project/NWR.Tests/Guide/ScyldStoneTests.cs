using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Guide
{
    // Guide pp. 10 and 43. The English GreenStone entry specifies loose
    // inventory. Isolate the melee roll from Scyld's own combat turns.
    [TestFixture]
    public class ScyldStoneTests
    {
        private static void Strike(Player hero, NWCreature scyld, bool expectHit)
        {
            Assert.IsTrue(hero.IsNear(scyld.Location));
            Assert.AreEqual("Mace", hero.PrimaryWeapon.Entry.Sign);
            int before = scyld.HPCur;
            // Remove ordinary misses as an explanation for the protected cases.
            hero.ToHit = 150;
            using (new SeededEngine(1))
                Assert.AreEqual(expectHit, hero.AttackTo(AttackKind.Melee, scyld, null, null));
            if (expectHit) Assert.Less(scyld.HPCur, before);
            else Assert.AreEqual(before, scyld.HPCur);
            Assert.AreEqual(CreatureState.Alive, scyld.State);
        }

        private static void CheckPacked(Player hero, NWCreature scyld)
        {
            var bag = hero.FindItem("RedBag");
            Assert.AreEqual(1, bag.Contents.Count);
            var stone = (Item)bag.Contents[0];
            Assert.AreEqual("GreenStone", stone.Entry.Sign);
            Assert.AreSame(bag, stone.Owner);
            Assert.IsNull(hero.FindItem("GreenStone"));
            Strike(hero, scyld, false);
            Assert.AreSame(stone, bag.Contents[0]);
            Assert.AreEqual(1, stone.Count);
        }

        [Test]
        public void Scyld_MeleeRequiresALooseGreenStoneBeforeAndAfterRedBagReload()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            using (new SeededEngine(58)) {
                int hp;
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var scyld = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Scyld);
                    var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    Assert.IsNull(hero.FindItem("GreenStone"));
                    Assert.AreEqual(0, bag.Contents.Count);
                    Strike(hero, scyld, false);

                    var stone = TestWorld.SpawnItem(hero, "GreenStone", 1, true);
                    Assert.IsFalse(stone.InUse);
                    Strike(hero, scyld, true);
                    Assert.IsTrue(hero.PutInBag(bag, stone));
                    CheckPacked(hero, scyld);
                    hp = scyld.HPCur;
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var scyld = game.FindCreature(GlobalVars.cid_Scyld);
                    Assert.AreEqual(hp, scyld.HPCur);
                    Assert.AreSame(scyld, hero.CurrentField.FindCreature(scyld.PosX, scyld.PosY));
                    CheckPacked(hero, scyld);
                    var bag = hero.FindItem("RedBag");
                    var stone = (Item)bag.Contents[0];
                    Assert.IsTrue(hero.TakeFromBag(bag, stone));
                    Assert.AreEqual(0, bag.Contents.Count);
                    Assert.IsFalse(stone.InUse);
                    Strike(hero, scyld, true);
                    Assert.AreSame(stone, hero.FindItem("GreenStone"));
                    Assert.AreSame(hero, stone.Owner);
                    Assert.AreEqual(1, stone.Count);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
