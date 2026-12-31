using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class CancellationWandTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Wand = "Wand_Cancellation";

        private static Item Supply(Player hero, string sign)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            item.State = ItemState.is_Normal;
            return item;
        }

        private static void Fire(NWGameSpace game, int direction)
        {
            var wand = Supply(game.Player, Wand);
            wand.Bonus = 2;
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
            Assert.AreSame(wand, host.PendingTarget.Source);
            Assert.AreEqual(EffectID.eid_Cancellation, host.PendingTarget.EffID);
            host.AnswerDirection(direction);
            Assert.IsNull(host.PendingTarget);
            Assert.AreEqual(1, wand.Bonus);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // WAND-09 / G18. Resolve the ray and inspect both sides before a world
        // tick can move the targets. Distinguish aiming in place from being hit.
        [Test]
        public void Cancellation_CompareSelfIncomingAndWyvernThroughRemovalAndReload()
        {
            using (new SeededEngine(91)) {
                CheckHero(false);
                CheckHero(true);
                CheckWyvern();
            }
        }

        private static void Powers(Player hero, bool hit, bool worn, int armor)
        {
            var mantle = hero.FindItem("SilverMantle");
            Assert.AreEqual(worn, mantle.InUse);
            Assert.AreEqual(worn, hero.Body.GetOccupiedPart(mantle) != null);
            Assert.AreEqual(armor, hero.ArmorClass);
            Assert.AreEqual(0, mantle.Bonus);
            Assert.AreEqual(hit ? 0 : 100, hero.GetSkill(SkillID.Sk_FireVision));
            Assert.AreEqual(hit ? 0 : 2, hero.GetSkill(SkillID.Sk_Alchemy));
            Assert.AreEqual(hit ? 0 : 1, hero.GetAbility(AbilityID.Resist_Acid));
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
        }

        private static void GuardFiresWest(NWGameSpace game)
        {
            var hero = game.Player;
            var guard = (NWCreature)hero.CurrentField.FindCreature(hero.PosX + 1, hero.PosY);
            Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
            var wand = Item.CreateItem(guard, game.FindDataEntry(Wand).GUID, true);
            wand.State = ItemState.is_Normal;
            wand.Bonus = 2;
            using (var aim = new EffectExt()) {
                aim.ReqParams = new EffectParams(EffectParams.ep_Direction);
                aim.SetParam(EffectParams.ep_Direction, Directions.DtWest);
                guard.UseItem(wand, aim);
            }
            Assert.AreEqual(1, wand.Bonus);
        }

        private static void CheckHero(bool incoming)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            int armor;
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                hero.SetSkill(SkillID.Sk_FireVision, 100);
                hero.SetSkill(SkillID.Sk_Alchemy, 2);
                hero.SetAbility(AbilityID.Resist_Acid, 1);
                hero.UseItem(Supply(hero, "Potion_SecondLife"), null);
                var mantle = Supply(hero, "SilverMantle");
                Assert.IsTrue(mantle.Entry.Effects == null || mantle.Entry.Effects.Length == 0);
                armor = hero.ArmorClass;
                hero.WearItem(mantle);
                Powers(hero, false, true, armor + 1);
                // Positive control for a real equipped resistance. Unlike the
                // mantle this item has a ChangeAbility effect to unwind.
                hero.WearItem(Supply(hero, "Ring_Ashes"));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                if (incoming) {
                    GuardFiresWest(game);
                } else {
                    Fire(game, Directions.GetDirByCoords(hero.PosX, hero.PosY, hero.PosX, hero.PosY));
                }
                Console.WriteLine("Cancellation incoming={0}, vision {1}, alchemy {2}, acid {3}, AC {4}",
                    incoming, hero.GetSkill(SkillID.Sk_FireVision), hero.GetSkill(SkillID.Sk_Alchemy),
                    hero.GetAbility(AbilityID.Resist_Acid), hero.ArmorClass);
                Assert.AreEqual(incoming ? 0 : 1, hero.GetAbility(AbilityID.Resist_Heat));
                Powers(hero, incoming, true, armor + 2);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Powers(hero, incoming, true, armor + 2);
                var ring = hero.FindItem("Ring_Ashes");
                Assert.IsTrue(ring.InUse);
                Assert.AreEqual(incoming ? 0 : 1, hero.GetAbility(AbilityID.Resist_Heat));
                hero.RemoveItem(ring);
                Assert.IsFalse(ring.InUse);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                Powers(hero, incoming, true, armor + 1);
                hero.RemoveItem(hero.FindItem("SilverMantle"));
                Powers(hero, incoming, false, armor);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Powers(hero, incoming, false, armor);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                hero.WearItem(hero.FindItem("SilverMantle"));
                Powers(hero, incoming, true, armor + 1);
                hero.WearItem(hero.FindItem("Ring_Ashes"));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                Assert.IsFalse(hero.HasAffect(EffectID.eid_Fire));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // #135. A canceled ring and a newly activated one can look identical.
        // A clamp at zero would still steal the newer sources on removal.
        [Test]
        public void Cancellation_StackedRingsDoNotSubtractNewResistanceAfterReload()
        {
            using (new SeededEngine(135)) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var first = Supply(hero, "Ring_Ashes");
                    var second = Supply(hero, "Ring_Ashes");
                    hero.WearItem(first);
                    hero.WearItem(second);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    GuardFiresWest(game);
                    GuardFiresWest(game);
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                    hero.SetAbility(AbilityID.Resist_Heat, 1);
                    hero.RemoveItem(first);
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                    hero.WearItem(first);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    var first = hero.FindItem("Ring_Ashes");
                    Item second = null;
                    for (int i = 0; i < hero.Items.Count; i++) {
                        var item = hero.Items[i];
                        if (item != first && item.CLSID == first.CLSID) second = item;
                    }
                    Assert.IsNotNull(second);
                    Assert.IsTrue(first.InUse && second.InUse);
                    hero.RemoveItem(second);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    hero.RemoveItem(first);
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                    hero.WearItem(second);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void Breath(Player hero, bool active)
        {
            var field = hero.CurrentField;
            var wyvern = (NWCreature)field.FindCreature(hero.PosX - 2, hero.PosY);
            var rat = (NWCreature)field.FindCreature(hero.PosX - 1, hero.PosY);
            Assert.AreEqual("Wyvern", wyvern.Entry.Sign);
            Assert.AreEqual("Rat", rat.Entry.Sign);
            Assert.AreEqual(active ? 100 : 0, wyvern.GetAbility(AbilityID.Resist_Heat));
            Assert.AreEqual(active ? 100 : 0, wyvern.GetSkill(SkillID.Sk_Wyvern_Breath));
            rat.HPMax = rat.HPCur = 100;
            wyvern.Brain.Attack(rat, true);
            if (active) Assert.Less(rat.HPCur, 100);
            else Assert.AreEqual(100, rat.HPCur);
            Assert.AreEqual(2, hero.GetSkill(SkillID.Sk_Alchemy));
        }

        private static void CheckWyvern()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                hero.SetSkill(SkillID.Sk_Alchemy, 2);
                var field = hero.CurrentField;
                foreach (var distance in new[] { 1, 2 }) {
                    int x = hero.PosX - distance;
                    Assert.IsNull(field.FindCreature(x, hero.PosY));
                    var tile = field.GetTile(x, hero.PosY);
                    tile.Background = PlaceID.pid_Floor;
                    tile.Foreground = PlaceID.pid_Undefined;
                    field.AddCreature(x, hero.PosY, game.FindDataEntry(distance == 1 ? "Rat" : "Wyvern").GUID);
                }
                Breath(hero, true);
                Fire(game, Directions.DtWest);
                Breath(hero, false);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                Breath(game.Player, false);
                Assert.AreEqual(1, game.Player.FindItem(Wand).Bonus);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
