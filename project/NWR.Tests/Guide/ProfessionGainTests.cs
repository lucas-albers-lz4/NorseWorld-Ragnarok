using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // CLASS-03, guide pp. 46–49. Characterize the remake's overall level,
    // which is distinct from profession mastery in the original game.
    [TestFixture]
    public class ProfessionGainTests
    {
        private const int LevelElevenXP = 16964;
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static void CheckSpecialties(Player player, string hero)
        {
            Assert.AreEqual(hero, player.Entry.Sign);
            Assert.AreEqual(1, player.Attacks, hero);
            Assert.AreEqual(hero == "Viking" ? 1 : 0, player.GetAbility(AbilityID.Ab_BluntWeapon), hero);
            Assert.AreEqual(hero == "Woodsman" ? 50 : 0, player.GetAbility(AbilityID.Ab_LongBow), hero);
            Assert.AreEqual(hero == "Woodsman" ? 30 : 0, player.GetAbility(AbilityID.Ab_CrossBow), hero);
            Assert.AreEqual(hero == "Blacksmith" ? 1 : 0, player.GetSkill(SkillID.Sk_Ironworking), hero);
        }

        private static void CheckGain(Player player, string hero, int maxHealth)
        {
            Assert.AreEqual(1, player.Turn, hero);
            Assert.AreEqual(LevelElevenXP, player.Experience, hero);
            Assert.AreEqual(11, player.Level, hero);
            Assert.AreEqual(maxHealth, player.HPMax_Renamed, hero);
            Assert.AreEqual(maxHealth, player.HPCur, hero);
            CheckSpecialties(player, hero);
        }

        [Test]
        public void EqualExperience_AllSixKeepDistinctCombatAndSmithingAbilitiesAfterReload()
        {
            int? referenceGain = null;
            foreach (string hero in new[] { "Alchemist", "Sage", "Conjurer", "Viking", "Woodsman", "Blacksmith" }) {
                using (new SeededEngine(58)) {
                    int maxHealth;
                    using (var game = HarnessBootstrap.Init(Root)) {
                        game.InitBegin();
                        game.SelectHero(hero, "Comparison");
                        game.InitEnd();
                        var player = game.Player;
                        // RDatabase starts only the Viking at level zero. Award each
                        // threshold in order since a single XP award raises at most one level.
                        bool viking = hero == "Viking";
                        Assert.AreEqual(0, player.Experience, hero);
                        Assert.AreEqual(viking ? 0 : 10, player.Level, hero);
                        CheckSpecialties(player, hero);
                        int[] thresholds = { 28, 70, 164, 372, 782, 1510, 2704, 4552, 7298, 11274 };
                        for (int i = 0; i < thresholds.Length; i++) {
                            int before = player.HPMax_Renamed;
                            player.Experience = thresholds[i];
                            Assert.AreEqual(viking ? i + 1 : 10, player.Level, hero);
                            if (viking) Assert.That(player.HPMax_Renamed - before, Is.InRange(7, 11), hero);
                            else Assert.AreEqual(before, player.HPMax_Renamed, hero);
                            CheckSpecialties(player, hero);
                        }
                        int start = player.HPMax_Renamed;
                        player.Experience = LevelElevenXP - 1;
                        Assert.AreEqual(10, player.Level, hero);
                        Assert.AreEqual(start, player.HPMax_Renamed, hero);
                        CheckSpecialties(player, hero);

                        var potion = TestWorld.SpawnItem(player, "Potion_Experience", 1, true);
                        potion.State = ItemState.is_Normal;
                        player.HPCur = start - 5;
                        // Starting kits can consume different numbers of random draws.
                        using (new SeededEngine(47))
                            game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
                        game.ProcessGameStep();
                        Assert.AreEqual(-1, player.Items.IndexOf(potion), hero);
                        maxHealth = player.HPMax_Renamed;
                        Assert.That(maxHealth - start, Is.InRange(7, 11), hero);
                        referenceGain ??= maxHealth - start;
                        Assert.AreEqual(referenceGain.Value, maxHealth - start, hero);
                        CheckGain(player, hero, maxHealth);
                        game.SaveGame(Slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                    using (var game = HarnessBootstrap.Init(Root)) {
                        game.LoadGame(Slot);
                        CheckGain(game.Player, hero, maxHealth);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }
    }
}
