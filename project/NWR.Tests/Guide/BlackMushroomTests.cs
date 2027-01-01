using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class BlackMushroomTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            Assert.AreEqual(0, game.Player.GetSkill(SkillID.Sk_FireVision));
            TestWorld.SpawnItem(game.Player, "BlackMushroom", 1, true).State = ItemState.is_Normal;
            return game;
        }

        private sealed class MushroomRoll(int damage) : Random(58)
        {
            public override int Next(int maxValue) => maxValue == 21 ? damage : base.Next(maxValue);
        }

        private static void Eat(NWGameSpace game, int damage)
        {
            var hero = game.Player;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(new MushroomRoll(damage)))
                game.DoPlayerAction(CreatureAction.caItemUse, hero.FindItem("BlackMushroom").UID);
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_YourEyesBleed));
            Assert.IsNull(hero.FindItem("BlackMushroom"));
        }

        [Test]
        public void DamageEndpointsAndFireVisionAfterFiveHundredTurnsAndReload()
        {
            using var seed = new SeededEngine(58);
            foreach (int damage in new[] { 0, 20 }) {
                using var game = Start();
                var hero = game.Player;
                hero.HPMax = hero.HPCur = 40;
                hero.Satiety = 1000;
                int turn = hero.Turn;
                Eat(game, damage);
                Assert.AreEqual(40 - damage, hero.HPCur);
                Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_FireVision));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(1004, hero.Satiety);
                TestWorld.RunTurns(game, 500);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(turn + 501, hero.Turn);
                Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_FireVision));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_FireVision));
                Assert.IsNull(hero.FindItem("BlackMushroom"));

                // Use the earned skill through the direction prompt, without
                // invoking the ray handler directly or supplying a wand.
                var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                rat.HPMax = rat.HPCur = 100;
                var host = (TestHost)GlobalVars.nwrHost;
                game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_FireVision);
                Assert.AreEqual(EffectID.eid_FireVision, host.PendingTarget.EffID);
                host.AnswerDirection(Directions.DtWest);
                Assert.IsNull(host.PendingTarget);
                Assert.That(100 - rat.HPCur, Is.InRange(2, 40));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 502, hero.Turn);
                Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_FireVision));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void LethalDoseConsumesSecondLifeOrKillsTheHero()
        {
            using var seed = new SeededEngine(58);
            foreach (bool protectedHero in new[] { false, true }) {
                using var game = Start();
                var hero = game.Player;
                if (protectedHero) {
                    var potion = TestWorld.SpawnItem(hero, "Potion_SecondLife", 1, true);
                    potion.State = ItemState.is_Normal;
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                }
                hero.HPCur = 20;
                Eat(game, 20);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                if (protectedHero) {
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(20, hero.HPCur);
                    CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_SecondLife));
                    game.ProcessGameStep();
                    Assert.AreEqual(100, hero.GetSkill(SkillID.Sk_FireVision));
                } else {
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_KilledByMushroom));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void DeathDropsOnlyUneatenMushroomsEvenOntoAnExistingStack()
        {
            using var seed = new SeededEngine(58);
            var remaining = new int[4];
            foreach (int ground in new[] { 0, 1 })
            foreach (int carried in new[] { 1, 2 }) {
                using var game = Start();
                var hero = game.Player;
                var field = hero.CurrentField;
                var meal = hero.FindItem("BlackMushroom");
                meal.Count = (ushort)carried;
                int id = meal.CLSID;
                Assert.IsNull(field.Items.FindByCLSID(id));
                if (ground > 0) {
                    var existing = field.AddItem(hero.PosX, hero.PosY, id);
                    existing.Count = 1;
                    existing.Bonus = meal.Bonus;
                    existing.State = meal.State;
                    existing.Identified = true;
                }
                hero.HPCur = 20;
                Eat(game, 20);
                Assert.AreEqual(CreatureState.Dead, hero.State);
                field.RepackItems();
                int total = 0;
                for (int i = 0; i < field.Items.Count; i++) {
                    var item = field.Items[i];
                    if (item.CLSID != id) continue;
                    Assert.AreSame(field, item.Owner);
                    Assert.AreEqual(hero.Location, item.Location);
                    Assert.Greater(item.Count, 0);
                    total += item.Count;
                }
                remaining[ground * 2 + carried - 1] = total;
                Console.WriteLine($"Carried {carried}, on floor {ground}, after death {total}");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 2 }, remaining);
        }
    }
}
