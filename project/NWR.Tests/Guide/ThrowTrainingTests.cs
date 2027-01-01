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
    public class ThrowTrainingTests
    {
        [Test]
        public void CrudeSpear_ThrowDamageAccuracyAndTraining()
        {
            Compare("CrudeSpear", AbilityID.Ab_Spear, 5, 8);
        }

        [Test]
        public void FlintKnife_ThrowDamageAccuracyAndTraining()
        {
            Compare("FlintKnife", AbilityID.Ab_ShortBlades, 1, 5);
        }

        private static void Compare(string sign, AbilityID melee, int min, int max)
        {
            using var seed = new SeededEngine(59);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8",
                SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            hero.DropAll();
            hero.Strength = 18;
            hero.Level = 1;
            hero.Luck = 10;
            var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
            TestWorld.ClearCreatures(field);
            for (int x = 5; x <= 8; x++) {
                var tile = field.GetTile(x, 8);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = (ushort)PlaceID.pid_Undefined;
            }
            hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, 5, 8, StaticData.MapArea, true, false);
            var stack = TestWorld.SpawnItem(hero, sign, 11, true);
            stack.State = ItemState.is_Normal;
            Act(game, CreatureAction.caItemWear, stack.UID);
            // Use three tiles so the full spear stack and last pair both reach.
            var target = game.AddCreatureEx(hero.LayerID, 1, 1, 8, 8, game.FindDataEntry("Rat").GUID);
            target.HPMax = target.HPCur = 200;
            target.ArmorClass = 0;
            target.SetAbility(AbilityID.Ab_Parry, 0);
            target.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");

            int Throw(int roll, int weaponSkill = 0, int marksman = 0, int bonus = 0)
            {
                hero.SetAbility(melee, weaponSkill);
                hero.SetAbility(AbilityID.Ab_Marksman, marksman);
                stack.Bonus = bonus;
                target.LastAttacker = null;
                int turn = hero.Turn, count = stack.Count, hp = target.HPCur;
                using (new SeededEngine(roll))
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
                int damage = hp - target.HPCur;
                Assert.AreSame(hero, target.LastAttacker);
                Assert.AreEqual(weaponSkill, hero.GetAbility(melee));
                Assert.AreEqual(marksman + (damage > 0 ? 1 : 0), hero.GetAbility(AbilityID.Ab_Marksman));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreSame(stack, hero.PrimaryWeapon);
                Assert.AreEqual(count - 1, stack.Count);
                Assert.AreEqual(bonus, stack.Bonus);
                return damage;
            }

            // The staged stats add 2 to the base roll. Isolate each skill from
            // the item bonus by repeating the same maximum roll.
            Assert.AreEqual(min + 2, Throw(35));
            Assert.AreEqual(max + 2, Throw(12));
            Assert.AreEqual(max + 2, Throw(12, weaponSkill: 90));
            Assert.AreEqual(max + 2, Throw(12, marksman: 90));
            Assert.AreEqual(max + 8, Throw(12, bonus: 6));

            // Accuracy roll 43 misses both weapons without help.
            Assert.AreEqual(0, Throw(43));
            Assert.AreEqual(0, Throw(43, weaponSkill: 90));
            int trained = Throw(43, marksman: 90);
            Assert.Greater(trained, 0);
            Assert.AreEqual(trained + 6, Throw(43, bonus: 6));
            // At roll 49 the extra spear accuracy from a +6 bonus is decisive.
            Assert.AreEqual(sign == "CrudeSpear", Throw(50, bonus: 6) > 0);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
