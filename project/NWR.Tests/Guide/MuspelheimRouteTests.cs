using System;
using System.Collections.Generic;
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
    public class MuspelheimRouteTests
    {
        private static void PrepareAtFortress(NWGameSpace game, bool export)
        {
            var hero = game.Player;
            // Stage only the fortress approach. Use its generated floor stock
            // and select the Levitation lesson from the Knowledge scroll.
            hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 40, 11, StaticData.MapArea, true, false);
            if (export && Environment.GetEnvironmentVariable("MIDGARD_MUSPELHEIM_START") is string path)
                SaveLoadScenarios.ExportMobileCheckpoint(game, path);
            CollectSupplies(game);
        }

        private static void CollectSupplies(NWGameSpace game)
        {
            var hero = game.Player;
            Item Take(string sign)
            {
                var item = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(sign).GUID);
                Assert.IsNotNull(item, sign);
                WalkTo(hero, item.PosX, item.PosY, 90);
                Collect(hero, item);
                return item;
            }
            Assert.IsFalse(hero.HasMovement(Movements.mkFly));
            GuideProgressionTests.ReadFortressKnowledge(game, lessonSeed: 28);
            Assert.IsTrue(hero.HasMovement(Movements.mkFly));
            var stop = Take("Scroll_TimeStop");
            FieldPlay.UseScrollOn(game, Take("Scroll_Blessing"), EffectID.eid_Blessing, stop);
            Assert.AreEqual(ItemState.is_Blessed, stop.State);
            var recall = Take("Scroll_Recall");
            var wand = Take("Wand_Wishing");
            Wish(hero, wand, "glass ocarina", spendTurn: true);
            Assert.AreEqual(1, CountItems(hero, "GlassOcarina"));
            Act(game, CreatureAction.caItemUse, recall.UID);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Act(game, CreatureAction.caItemUse, stop.UID);
            Assert.IsTrue(game.TimeStop);
        }

        [Test]
        public void Viking_FliesToLostArtifactAndPlaysHomeWithFortressSupplies() => Recover(revisit: false);

        [Test]
        public void Viking_RetreatsThenRecoversOneArtifactFromAnotherLanding() => Recover(revisit: true);

        private static void Recover(bool revisit)
        {
            using var seed = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            ((TestHost)GlobalVars.nwrHost).ForwardQueuedEvents = true;
            game.InitBegin();
            game.SelectHero("Viking", "Collector");
            game.InitEnd();
            // Muspelheim generation reseeds the engine. Pin subsequent actions,
            // leaving its terrain, inhabitants and artifact placement untouched.
            using var route = new SeededEngine(69);
            var selection = LostArtifactGenerationTests.CheckSelection(game);
            PrepareAtFortress(game, export: !revisit);
            FlyAndReturn(game, selection, revisit);
        }

        [Test]
        public void Viking_BuysTravelingAndMeadAndRecoversMuspelheimRelic()
        {
            using var seed = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            ReachFortress(game);
            using var route = new SeededEngine(69);
            var selection = LostArtifactGenerationTests.CheckSelection(game);
            CollectSupplies(game);
            string relic = FlyAndReturn(game, selection, revisit: false);
            var hero = game.Player;
            Assert.AreEqual(682, hero.Money);
            if (Environment.GetEnvironmentVariable("MIDGARD_MUSPELHEIM_RESULT") is string path)
                System.IO.File.WriteAllText(path, $"{relic} {hero.Turn} {hero.Money}");
        }

        internal static void ReachFortress(NWGameSpace game, int? bazaarSeed = null, string exportVariable = "MIDGARD_MUSPELHEIM_VILLAGE",
            int? crossroadsSeed = null)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            // Both the relic and five-Eye routes share this generated village.
            // NPC responses to attacks affect which turns refresh shop stock.
            host.ForwardQueuedEvents = true;
            int index = 0;
            SeededEngine village = null;
            SeededEngine links = null;
            SeededEngine bazaar = null;
            SeededEngine crossroads = null;
            host.OnProgressLabel = () => {
                var layer = game.GetLayer(index++);
                if (bazaarSeed.HasValue && layer.EntryID == GlobalVars.Layer_Svartalfheim3) {
                    // InitLayer first clears all fields, then populates them in row order.
                    // The cave builder resets its RNG before the last field (the Bazaar).
                    int remaining = 2 * layer.W * layer.H - 1;
                    host.OnProgressStep = () => {
                        if (--remaining == 0) {
                            bazaar = new SeededEngine(bazaarSeed.Value);
                            host.OnProgressStep = null;
                        }
                    };
                }
                // Disk layout changes the length of the crossing and later shop refreshes.
                if (crossroadsSeed.HasValue && layer.EntryID == GlobalVars.Layer_Crossroads)
                    crossroads = new SeededEngine(crossroadsSeed.Value);
                if (layer.EntryID == GlobalVars.Layer_Midgard)
                    village = new SeededEngine(10);
                if (index == game.LayersCount) links = new SeededEngine(91);
            };
            try {
                game.InitBegin();
                Assert.IsNotNull(village);
            } finally {
                host.OnProgressLabel = null;
                host.OnProgressStep = null;
                links?.Dispose();
                crossroads?.Dispose();
                bazaar?.Dispose();
                village?.Dispose();
            }
            using (new SeededEngine(69)) {
                game.SelectHero("Viking", "Collector");
                game.InitEnd();
            }
            var hero = game.Player;
            Assert.AreEqual(1000, hero.Money);
            if (Environment.GetEnvironmentVariable(exportVariable) is string path)
                SaveLoadScenarios.ExportMobileCheckpoint(game, path);
            using (new SeededEngine(2))
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Mead", 850));
            using (new SeededEngine(35))
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Scroll_Traveling", 850));
            Assert.AreEqual(682, hero.Money);
            using (new SeededEngine(58)) {
                ThokkRouteTests.TravelConfused(game, 393, GlobalVars.Layer_Asgard);
                Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
                Assert.IsFalse(hero.Confused);
                WalkTo(hero, 40, 11, 90);
                Act(game, CreatureAction.caMove, Directions.DtZenith);
                Assert.AreEqual(GlobalVars.Layer_GodsFortress, hero.LayerID);
                Console.WriteLine("Reached fortress on turn " + hero.Turn);
            }
        }

        private static string FlyAndReturn(NWGameSpace game, HashSet<string> selection, bool revisit)
        {
            var hero = game.Player;
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_MusicalAcuity));
            Act(game, CreatureAction.caItemUse, hero.FindItem("GlassOcarina").UID);
            var relic = LostArtifactExitTests.FindArtifact(game, GlobalVars.Land_Muspelheim, out var source);
            Assert.IsNotNull(relic);
            Assert.AreSame(source, hero.CurrentField);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_MusicalAcuity));
            string sign = relic.Entry.Sign;
            var site = relic.Location.Clone();
            Console.WriteLine("Muspelheim arrival {0} on turn {1}, {2} at {3}", hero.Location, hero.Turn, sign, site);

            if (revisit) {
                var landing = hero.Location.Clone();
                PlayToVisitedLand(game, hero.FindItem("GlassOcarina"), GlobalVars.Land_Village);
                int retreated = hero.Turn;
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                Assert.AreEqual(retreated, hero.Turn);
                Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                Assert.IsNull(hero.FindItem(sign));
                Assert.IsTrue(game.TimeStop);
                CollectionAssert.AreEquivalent(selection, LostArtifactGenerationTests.CheckSelection(game));

                // Target the land learned on the first untrained performance.
                // Reload invalidates the original item and field references.
                using (new SeededEngine(43))
                    PlayToVisitedLand(game, hero.FindItem("GlassOcarina"), GlobalVars.Land_Muspelheim);
                relic = LostArtifactExitTests.FindArtifact(game, GlobalVars.Land_Muspelheim, out source);
                Assert.IsNotNull(relic);
                Assert.AreEqual(sign, relic.Entry.Sign);
                Assert.AreEqual(site, relic.Location);
                Assert.AreSame(source, relic.Owner);
                Assert.AreSame(source, hero.CurrentField);
                Assert.AreNotEqual(landing, hero.Location);
                Console.WriteLine("Re-entered Muspelheim at {0} on turn {1}", hero.Location, hero.Turn);
            }

            // Route with full knowledge of the site and occupied squares.
            while (!hero.Location.Equals(site)) {
                Assert.IsTrue(game.TimeStop);
                int dir = FieldPlay.Search(hero.Location, source.Width, source.Height, FieldPlay.Order,
                    (x, y) => hero.CanMove(source, x, y) && source.FindCreature(x, y) == null,
                    (x, y) => site.Equals(x, y) ? 0 : -1, out _);
                Assert.AreNotEqual(Directions.DtNone, dir);
                Act(game, CreatureAction.caMove, dir);
            }
            Collect(hero, relic);
            Assert.AreSame(relic, hero.FindItem(sign));
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_Muspelheim, hero.CurrentField.LandID);
            Assert.AreEqual(site, hero.Location);
            Assert.IsTrue(game.TimeStop);
            Assert.AreEqual(1, CountItems(hero, sign));
            Assert.AreSame(hero, hero.FindItem(sign).Owner);
            CollectionAssert.AreEquivalent(selection, LostArtifactGenerationTests.CheckSelection(game));

            var host = (TestHost)GlobalVars.nwrHost;
            var instrument = hero.FindItem("GlassOcarina");
            game.DoPlayerAction(CreatureAction.caItemUse, instrument.UID);
            Assert.AreSame(instrument, host.PendingTarget.Source);
            host.AnswerLand(GlobalVars.Land_Village);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(1, CountItems(hero, sign));
            Assert.AreSame(hero, hero.FindItem(sign).Owner);
            Assert.AreEqual(1, CountItems(hero, "GlassOcarina"));
            Assert.IsNull(LostArtifactExitTests.FindArtifact(game, GlobalVars.Land_Muspelheim, out _));
            CollectionAssert.AreEquivalent(selection, LostArtifactGenerationTests.CheckSelection(game));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Console.WriteLine("Returned with {0} on turn {1}", sign, hero.Turn);
            return sign;
        }
    }
}
