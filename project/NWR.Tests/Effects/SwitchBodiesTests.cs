using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class SwitchBodiesTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Scroll = "Scroll_BodiesSwitch";

        private static NWCreature Add(Player hero, string sign, int x, int xp)
        {
            var actor = hero.CurrentField.AddCreature(x, 10, hero.Space.FindDataEntry(sign).GUID);
            actor.Experience = xp;
            actor.Stamina = -100;
            return actor;
        }

        private enum FieldSetup { Alone, Rat, RatFirst, GiantFirst, Escort }

        // FORM-12/13. Freeze the bystanders for the reading turn and isolate
        // the ranking from procedurally generated residents and hazards.
        private static void Read(FieldSetup setup, bool confused, bool packed = false)
        {
            using (new SeededEngine(58)) {
                bool inheritsMace;
                bool pair = setup == FieldSetup.RatFirst || setup == FieldSetup.GiantFirst;
                string expected = setup == FieldSetup.Escort ? "Guardsman" :
                    confused && setup != FieldSetup.Alone ? "Rat" : pair ? "HillGiant" : "Viking";
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                    field.FillBackground(PlaceID.pid_Floor);
                    field.FillForeground(PlaceID.pid_Undefined);
                    field.Creatures.Clear();
                    field.Items.Clear();
                    hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 10, StaticData.MapArea, true, false);
                    hero.Experience = 37;
                    Assert.IsTrue(hero.FindItem("Mace").InUse);
                    NWCreature rat = null, strong = null;
                    if (setup == FieldSetup.GiantFirst) strong = Add(hero, "HillGiant", 12, 19);
                    if (pair || setup == FieldSetup.Rat) {
                        rat = Add(hero, "Rat", 8, 7);
                        Assert.Greater(rat.GetAttackRate(hero, 0), 0.5f);
                    }
                    if (pair) {
                        if (strong == null) strong = Add(hero, "HillGiant", 12, 19);
                        var escort = Add(hero, "Guardsman", 11, 0);
                        hero.RecruitMercenary(escort, escort, false);
                        Assert.Less(strong.GetAttackRate(hero, 0), 0.5f);
                        Assert.Less(strong.GetAttackRate(hero, 0), escort.GetAttackRate(hero, 0));
                        Assert.Less(escort.GetAttackRate(hero, 0), rat.GetAttackRate(hero, 0));
                    } else if (setup == FieldSetup.Escort) {
                        strong = Add(hero, "Guardsman", 12, 19);
                        hero.RecruitMercenary(strong, strong, false);
                        Assert.AreSame(strong, ((LeaderBrain)hero.Brain).Members[1]);
                        Assert.Less(strong.GetAttackRate(hero, 0), 0.5f);
                    }
                    var target = expected == "Rat" ? rat : strong;
                    inheritsMace = target != null && target.FindItem("Mace") != null;
                    if (target != null) {
                        var bag = Item.CreateItem(target, game.FindDataEntry("RedBag").GUID, true);
                        TestWorld.SpawnItemInContainer(bag, "Potion_Curing", 2);
                        var ring = Item.CreateItem(target, game.FindDataEntry("Ring_Ashes").GUID, true);
                        ring.State = ItemState.is_Cursed;
                        ring.InUse = true;
                        Assert.AreEqual(1, target.GetAbility(AbilityID.Resist_Heat));
                    }
                    if (confused) hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
                    var scroll = Item.CreateItem(hero, game.FindDataEntry(Scroll).GUID, true);
                    if (packed) {
                        var pack = Item.CreateItem(hero, game.FindDataEntry("RedBag").GUID, true);
                        Assert.IsTrue(hero.PutInBag(pack, scroll));
                    }
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_ScrollDisappears));
                    int result = target != null ? RS.rs_YouSwitchBodies :
                        setup == FieldSetup.Alone ? RS.rs_NoCreatureExists : RS.rs_YouAreMostPowerful;
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(result));
                    Check(hero, expected, setup, pair, packed, inheritsMace);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) Check(game.Player, expected, setup, pair, packed, inheritsMace);
            }
        }

        private static void Check(Player hero, string expected, FieldSetup setup, bool pair, bool packed, bool inheritsMace)
        {
            var field = hero.CurrentField;
            bool switched = expected != "Viking";
            Assert.AreEqual(1, hero.Turn);
            Assert.AreEqual(switched && setup != FieldSetup.Escort ? hero.Entry.Name : "HarnessHero", hero.Name);
            Assert.AreEqual(expected == "Rat" ? 7 : switched ? 19 : 37, hero.Experience);
            Assert.AreEqual(hero.Space.FindDataEntry(expected).GUID, hero.CLSID);
            Assert.AreSame(hero, field.FindCreature(expected == "Rat" ? 8 : switched ? 12 : 10, 10));
            Assert.AreEqual(pair ? 3 : setup == FieldSetup.Rat && !switched ? 2 : 1, field.Creatures.Count);
            var party = ((LeaderBrain)hero.Brain).Members;
            Assert.AreEqual(pair ? 2 : 1, party.Count);
            Assert.AreSame(hero, party[0]);
            if (pair) {
                Assert.AreSame(party[1], field.FindCreature(11, 10));
                Assert.IsTrue(((NWCreature)party[1]).Mercenary);
                Assert.AreEqual(expected == "Rat" ? "HillGiant" : "Rat",
                    ((NWCreature)field.FindCreature(expected == "Rat" ? 12 : 8, 10)).Entry.Sign);
            }
            Assert.IsNull(hero.FindItem(Scroll));
            Assert.IsNull(field.Items.FindByCLSID(hero.Space.FindDataEntry(Scroll).GUID), "spent scroll");
            if (switched) {
                Assert.IsNull(field.FindCreature(10, 10));
                Assert.AreEqual(inheritsMace, hero.FindItem("Mace") != null, "target mace");
                var mace = field.Items.FindByCLSID(hero.Space.FindDataEntry("Mace").GUID);
                Assert.AreSame(field, mace.Owner);
                Assert.AreEqual(new ExtPoint(10, 10), mace.Location);
                Assert.IsFalse(mace.InUse);
                if (packed) {
                    var dropped = field.Items.FindByCLSID(hero.Space.FindDataEntry("RedBag").GUID);
                    Assert.AreEqual(0, dropped.Contents.Count);
                }
                var bag = hero.FindItem("RedBag");
                Assert.AreSame(hero, bag.Owner);
                Assert.AreSame(bag, hero.Space.FindEntity(bag.UID));
                Assert.AreEqual(1, bag.Contents.Count);
                var dose = (Item)bag.Contents[0];
                Assert.AreEqual("Potion_Curing", dose.Entry.Sign);
                Assert.AreEqual(2, dose.Count);
                Assert.AreSame(bag, dose.Owner);
                var ring = hero.FindItem("Ring_Ashes");
                Assert.AreSame(hero, ring.Owner);
                Assert.IsTrue(ring.InUse);
                Assert.AreEqual(ItemState.is_Cursed, ring.State);
                Assert.IsNotNull(hero.Body.GetOccupiedPart(ring));
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
            } else {
                Assert.IsTrue(hero.FindItem("Mace").InUse);
                Assert.AreEqual(0, field.Items.Count);
                if (setup == FieldSetup.Rat) Assert.AreEqual("Rat", ((NWCreature)field.FindCreature(8, 10)).Entry.Sign);
            }
            Assert.AreEqual(expected, hero.Entry.Sign);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void StrongAndWeak_EitherOrder_ConfusionSelectsRatInsteadOfGiant()
        {
            foreach (var setup in new[] { FieldSetup.RatFirst, FieldSetup.GiantFirst }) {
                Read(setup, false);
                Read(setup, true);
            }
        }

        [Test]
        public void SelectedEscort_LeavesPartyWhenItsBodyBecomesThePlayer()
        {
            Read(FieldSetup.Escort, false);
        }

        [Test]
        public void AloneOrStrongest_SpendsScrollWithoutSwitchingUnlessConfusedWithRat()
        {
            Read(FieldSetup.Alone, false);
            Read(FieldSetup.Alone, true);
            Read(FieldSetup.Rat, false);
            Read(FieldSetup.Rat, true, true);
        }
    }
}
