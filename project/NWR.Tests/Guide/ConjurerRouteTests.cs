using System;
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
    public class ConjurerRouteTests
    {
        [Test]
        public void Conjurer_BuysTravelAndLearnsIllusorySelfFromFortressSupplies()
        {
            using var seed = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            var host = (TestHost)GlobalVars.nwrHost;
            host.ForwardQueuedEvents = true;
            // Match the village and links of the Viking shopping route, but roll
            // a Conjurer starting pack that includes a spare Knowledge scroll.
            int index = 0;
            SeededEngine village = null, links = null;
            host.OnProgressLabel = () => {
                if (game.GetLayer(index++).EntryID == GlobalVars.Layer_Midgard)
                    village = new SeededEngine(10);
                if (index == game.LayersCount) links = new SeededEngine(91);
            };
            try {
                game.InitBegin();
            } finally {
                host.OnProgressLabel = null;
                links?.Dispose();
                village?.Dispose();
            }
            using (new SeededEngine(18)) {
                game.SelectHero("Conjurer", "Student");
                game.InitEnd();
            }
            var hero = game.Player;
            Assert.AreEqual(0, hero.Turn);
            Assert.AreEqual(1000, hero.Money);
            Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Spellcasting));
            var spare = hero.FindItem("Scroll_Knowledge");
            Assert.IsNotNull(spare);
            if (Environment.GetEnvironmentVariable("MIDGARD_LESSONS_START") is string path)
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
            }
            using var route = new SeededEngine(69);
            for (int skill = 2; skill <= 3; skill++) {
                GuideProgressionTests.ReadFortressKnowledge(game, lessonSeed: 52);
                Assert.AreEqual(skill, hero.GetSkill(SkillID.Sk_Spellcasting));
            }
            void Drink(string sign)
            {
                var item = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(sign).GUID);
                Assert.IsNotNull(item, sign);
                WalkTo(hero, item.PosX, item.PosY, 90);
                Collect(hero, item);
                Act(game, CreatureAction.caItemUse, item.UID);
                Assert.AreEqual(-1, hero.Items.IndexOf(item));
            }
            Assert.AreSame(spare, hero.FindItem("Scroll_Knowledge"));
            Assert.AreEqual(5, hero.MPMax);
            Drink("Potion_RaiseMagic");
            Assert.AreEqual(6, hero.MPMax);
            Assert.AreEqual(5, hero.MPCur);
            Drink("Potion_RestoreMagic");
            Assert.AreEqual(6, hero.MPCur);
            var creatures = hero.CurrentField.Creatures;
            int before = creatures.Count;
            Act(game, CreatureAction.caSpellUse, (int)EffectID.eid_IllusorySelf);
            Assert.AreEqual(0, hero.MPCur);
            Assert.AreEqual(before + 1, creatures.Count);
            Assert.IsTrue(creatures[before].Illusion);
            Assert.AreEqual(0, creatures[before].Items.Count);
            Assert.IsNull(creatures[before].Effects.FindEffectByID(EffectID.eid_Invisibility));
            foreach (var part in creatures[before].Body.Parts) Assert.IsNull(part.Item);
            Assert.AreEqual(hero.CLSID, creatures[before].CLSID);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            if (Environment.GetEnvironmentVariable("MIDGARD_LESSONS_RESULT") is string result)
                System.IO.File.WriteAllText(result, $"{hero.Turn} {hero.Money}");
        }
    }
}
