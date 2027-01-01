using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class WorshipMessageTests
    {
        [Test]
        public void PrayerAndSacrifice_EnglishArgumentsAndRussianCases()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var host = (TestHost)GlobalVars.nwrHost;
            var locale = new Locale();
            try {
                Check("viking prays to Odin.", "You sacrificed the mace to Odin.");
                Assert.IsTrue(locale.SetLang("Русский"));
                host.LangExt = "ru";
                Check("викинг молится Одину.", "Вы принесли палицу в жертву Одину.");
            } finally {
                host.LangExt = "en";
                Assert.IsTrue(locale.SetLang("English"));
            }
            Check("viking prays to Odin.", "You sacrificed the mace to Odin.");
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void Check(string prayer, string sacrifice)
            {
                var hero = game.Player;
                var deity = game.FindDataEntry("Odin");
                var offering = TestWorld.SpawnItem(hero, "Wand_Death", 1, false);
                Assert.IsFalse(offering.Identified);
                string hidden = offering.GetName(false);
                string formatted = game.ParseMessage(BaseLocale.GetStr(RS.rs_ItemSacrificed), offering, deity);
                StringAssert.Contains(hidden, formatted);
                StringAssert.DoesNotContain(offering.Entry.Name, formatted);
                Assert.AreEqual(deity.Name + "/" + hidden, game.ParseMessage("{1}/{0}", offering, deity));
                var item = TestWorld.SpawnItem(hero, "Mace", 1, true);
                item.State = ItemState.is_Normal;
                host.Messages.Clear();
                using var target = new EffectExt();
                target.SetParam(EffectParams.ep_GodID, GlobalVars.cid_Odin);
                hero.UseEffect(EffectID.eid_Prayer, null, InvokeMode.im_ItSelf, target);
                CollectionAssert.Contains(host.Messages, prayer);
                target.SetParam(EffectParams.ep_Item, item);
                hero.UseEffect(EffectID.eid_Sacrifice, null, InvokeMode.im_ItSelf, target);
                CollectionAssert.Contains(host.Messages, sacrifice);
                Assert.AreEqual(-1, hero.Items.IndexOf(item));
            }
        }
    }
}
