using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class LocusMealTests
    {
        // FOOD-06. Follow the ring description. The text for the
        // sleep ray calls its effect a trance. There is no separate trance ID.
        [Test]
        public void KnilbMeal_LocusChoiceAcrossRegionsAndDuringSleep()
        {
            foreach (bool worn in new[] { false, true }) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
                using (new SeededEngine(57))
                using (var game = TravelTests.Load()) {
                    EatKnilb(game, worn);
                    // Keep the region and replace terrain and actors with an
                    // open landing area. This does not test reaching the area.
                    CheckJump(game, GlobalVars.Land_Caves, worn, true);
                    // The two fields on Layer_Asgard are Valhalla and Vigrid.
                    foreach (int land in new[] { GlobalVars.Land_Valhalla, GlobalVars.Land_Vigrid,
                        GlobalVars.Land_Bifrost, GlobalVars.Land_Ocean, GlobalVars.Land_Nidavellir,
                        GlobalVars.Land_Niflheim, GlobalVars.Land_GiollRiver, GlobalVars.Land_Armory,
                        GlobalVars.Land_Jotenheim, GlobalVars.Land_MimerRealm })
                        CheckJump(game, land, worn, false);
                    CheckJump(game, GlobalVars.Land_Caves, worn, false, asleep: true);
                    using (new SeededEngine(1)) {
                        game.ProcessGameStep(); // Sleep expires on the skipped turn.
                        Assert.AreEqual(TurnState.Done, game.TurnState);
                        game.ProcessGameStep(); // Finish the wake-up step before asking for input.
                    }
                    Assert.IsNull(game.Player.Effects.FindEffectByID(EffectID.eid_Sleep));
                    Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
                    CheckJump(game, GlobalVars.Land_Caves, worn, true);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void EatKnilb(NWGameSpace game, bool worn)
        {
            var hero = game.Player;
            hero.Satiety = 1000;
            // Keep the regional damage rules from ending the comparison.
            hero.SetAbility(AbilityID.Resist_Cold, 1);
            hero.SetAbility(AbilityID.Resist_Heat, 1);
            var ring = TestWorld.SpawnItem(hero, "Ring_LocusMastery", 1, true);
            ring.State = ItemState.is_Normal;
            if (worn) QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, ring.UID);
            Assert.AreEqual(worn, ring.InUse);
            var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
            meal.State = ItemState.is_Normal;
            var corpse = new NWCreature(game, null);
            corpse.InitEx(game.FindDataEntry("Knilb").GUID, true, false);
            corpse.State = CreatureState.Dead;
            corpse.Turn = -10;
            meal.Contents.Add(corpse);
            Assert.AreEqual(6, meal.Satiety);
            using (new SeededEngine(1)) QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, meal.UID);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.AreEqual(worn ? 1004 : 1005, hero.Satiety);
            var relocation = hero.Effects.FindEffectByID(EffectID.eid_Relocation);
            Assert.AreEqual(EffectAction.ea_RandomTurn, relocation.Action);
            Assert.IsNull(relocation.Source);
        }

        private static void CheckJump(NWGameSpace game, int land, bool worn, bool allowsChoice, bool asleep = false)
        {
            var hero = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            var field = game.GetRndFieldByLands(land);
            Assert.IsNotNull(field);
            field.Creatures.Clear();
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            hero.TransferTo(field.Layer.EntryID, field.Coords.X, field.Coords.Y, 10, 10, StaticData.MapArea, true, false);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreEqual(land, field.LandID);
            Assert.AreEqual(new ExtPoint(10, 10), hero.Location);
            Assert.IsNull(host.PendingTarget);
            Assert.AreEqual(worn, hero.Effects.FindEffectByID(EffectID.eid_LocusMastery) != null);
            int turn = hero.Turn, food = hero.Satiety;
            if (asleep) {
                hero.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                game.TurnState = TurnState.Skip;
                Assert.IsFalse(hero.HasTurn());
            } else {
                FieldPlay.RequireControl(game);
                game.DoPlayerAction(CreatureAction.caWait, 0);
            }
            // Trigger the meal's random-turn roll on this tick in each region.
            using (new SeededEngine(14)) game.ProcessGameStep();
            Console.WriteLine("{0} worn={1} asleep={2} choice={3} location={4}",
                field.LandEntry.Sign, worn, asleep, host.PendingTarget != null, hero.Location);
            Assert.AreEqual(worn && allowsChoice, host.PendingTarget != null, field.LandEntry.Sign);
            if (host.PendingTarget != null) {
                Assert.AreEqual(EffectID.eid_Relocation, host.PendingTarget.EffID);
                Assert.IsNull(host.PendingTarget.Source);
                Assert.AreEqual(new ExtPoint(10, 10), hero.Location);
                host.AnswerPlace(new ExtPoint(11, 10));
                Assert.IsNull(host.PendingTarget);
                Assert.AreEqual(new ExtPoint(11, 10), hero.Location);
            }
            else Assert.AreEqual(new ExtPoint(70, 9), hero.Location, field.LandEntry.Sign);
            Assert.AreEqual(CreatureState.Alive, hero.State, field.LandEntry.Sign);
            Assert.IsNull(field.FindCreature(10, 10), field.LandEntry.Sign);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreSame(hero, field.FindCreature(hero.PosX, hero.PosY));
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(food - 1, hero.Satiety);
            Assert.AreEqual(!asleep, hero.HasTurn());
            Assert.AreEqual(asleep ? TurnState.Skip : TurnState.Wait, game.TurnState);
        }
    }
}
