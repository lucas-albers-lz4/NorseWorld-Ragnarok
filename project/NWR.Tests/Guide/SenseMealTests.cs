using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using ZRLib.Map;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class SenseMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void Anssk_SixthSenseSurvivesBlindnessUntilSpongyMassClearsBothGains()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            int x = hero.PosX + 1, y = hero.PosY;
            // Keep the village guard stationary throughout the meal and reload sequence.
            var guard = (NWCreature)hero.CurrentField.FindCreature(x, y);
            Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
            guard.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 50, "");
            Act(game, CreatureAction.caWait, 0);
            Assert.IsTrue(game.IsCreatureVisible(guard, hero.CurrentField.GetTile(x, y)));
            guard.AddEffect(EffectID.eid_Invisibility, ItemState.is_Normal, EffectAction.ea_Persistent, 50, "");
            CheckSight(0, false);

            Use("DeadBody", 1);
            CheckSight(1, false);
            Reload(1, false);
            Use("DeadBody", 1);
            CheckSight(2, false);

            Use("RedMushroom", 5);
            Assert.IsTrue(hero.Blindness);
            // Wait to refresh field of view after both the mushroom and cure.
            Act(game, CreatureAction.caWait, 0);
            CheckSight(2, true);
            int turns = hero.Effects.FindEffectByID(EffectID.eid_Blindness).Duration;
            Reload(2, true);
            Assert.AreEqual(turns, hero.Effects.FindEffectByID(EffectID.eid_Blindness).Duration);

            Use("Potion_Curing", 0);
            Assert.IsFalse(hero.Blindness);
            Act(game, CreatureAction.caWait, 0);
            CheckSight(2, false);
            Use("SpongyMass", 5);
            CheckSight(0, false);
            Reload(0, false);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void Use(string sign, int nutrition)
            {
                int before = CountItems(hero, sign);
                var item = TestWorld.SpawnItem(hero, sign, 1, true);
                item.State = ItemState.is_Normal;
                if (sign == "DeadBody") {
                    var corpse = new NWCreature(game, null);
                    corpse.InitEx(game.FindDataEntry("Anssk").GUID, true, false);
                    corpse.State = CreatureState.Dead;
                    corpse.Turn = -10;
                    item.Contents.Add(corpse);
                }
                int food = hero.Satiety;
                Act(game, CreatureAction.caItemUse, item.UID);
                Assert.AreEqual(before, CountItems(hero, sign), sign);
                Assert.AreEqual(food + nutrition - 1, hero.Satiety, sign);
            }

            void CheckSight(int sense, bool blind)
            {
                var tile = hero.CurrentField.GetTile(x, y);
                Assert.AreSame(guard, hero.CurrentField.FindCreature(x, y));
                Assert.IsNotNull(guard.Effects.FindEffectByID(EffectID.eid_Invisibility));
                Assert.AreEqual(sense, hero.GetAbility(AbilityID.Ab_SixthSense));
                Assert.AreEqual(blind, hero.Blindness);
                Assert.AreEqual(!blind, tile.HasState(BaseTile.TS_SEEN));
                Assert.AreEqual(sense > 0, hero.CheckVisible(guard));
                Assert.AreEqual(sense > 0 && !blind, game.IsCreatureVisible(guard, tile));
            }

            void Reload(int sense, bool blind)
            {
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                guard = (NWCreature)hero.CurrentField.FindCreature(x, y);
                Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
                CheckSight(sense, blind);
            }
        }
    }
}
