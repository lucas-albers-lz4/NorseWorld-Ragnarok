using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // GOD-11, guide pp. 57–59. Compare the same two-tile duel, not travel
    // or Ragnarok. Supply one potion but use each profession's own ring and kit.
    [TestFixture]
    public class BalderProfessionTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        // Keep bystanders out of the fight and prevent retreats from changing
        // the turn comparison. The second square also becomes Hela's position.
        private static void StageDuel(NWGameSpace game)
        {
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            for (int y = 9; y <= 11; y++) {
                for (int x = 9; x <= 12; x++) {
                    Assert.IsNull(field.FindCreature(x, y));
                    var tile = field.GetTile(x, y);
                    tile.Background = PlaceID.pid_Grass;
                    bool floor = y == 10 && (x == 10 || x == 11);
                    tile.Foreground = (ushort)(floor ? PlaceID.pid_Undefined : PlaceID.pid_Mountain);
                }
            }
            game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 10, 10, StaticData.MapArea, true, false);
        }

        private static void CheckDelivery(NWGameSpace game, string role, int turns)
        {
            var hero = game.Player;
            Assert.AreEqual(role, hero.Entry.Sign);
            Assert.AreEqual(turns, hero.Turn, role);
            Assert.AreEqual(CreatureState.Alive, hero.State, role);
            Assert.IsNull(hero.FindItem("Potion_Invulnerability"));
            Assert.IsNull(hero.FindItem("Ring_SoulTrapping"));
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hela, "Ring_SoulTrapping"));
            var ring = hela.FindItem("Ring_SoulTrapping");
            Assert.AreSame(hela, ring.Owner);
            Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
            Assert.AreEqual(QuestItemState.Completed,
                game.CheckQuestItem(GlobalVars.iid_SoulTrapping_Ring, GlobalVars.cid_Hela));
            var balder = game.FindCreature(GlobalVars.cid_Balder);
            Assert.IsNotNull(balder, role);
            Assert.AreEqual(CreatureState.Alive, balder.State, role);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Asgard, 1, 0), balder.CurrentField);
        }

        [Test]
        public void StartingRings_OnePotionEach_DefeatThokkAndFreeBalderAcrossReload()
        {
            foreach (string role in new[] { "Viking", "Blacksmith", "Alchemist", "Sage", "Woodsman", "Conjurer" }) {
                using (new SeededEngine(58)) {
                    SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                    int turns;
                    using (var game = TravelTests.Load(Slot)) {
                        game.SelectHero(role, "Rescuer");
                        var hero = game.Player;
                        Assert.AreEqual(role, hero.Entry.Sign);
                        Assert.AreEqual(0, hero.Turn);
                        Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
                        var ring = hero.FindItem("Ring_SoulTrapping");
                        Assert.AreEqual(0, ring.Bonus);
                        var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                        var hela = game.FindCreature(GlobalVars.cid_Hela);
                        Assert.IsNotNull(thokk);
                        Assert.IsNotNull(hela);
                        StageDuel(game);
                        var potion = TestWorld.SpawnItem(hero, "Potion_Invulnerability", 1, true);
                        potion.State = ItemState.is_Normal;
                        Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Potion_Invulnerability"));
                        // Starter kits consume different numbers of random draws.
                        using (new SeededEngine(59)) QuestAcquisitionTests.DrinkProtection(game);
                        int duration = hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration;
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, ring.UID);
                        Assert.IsTrue(ring.InUse);
                        Assert.AreSame(thokk, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk));
                        int swings = 0;
                        using (new SeededEngine(57)) {
                            while (thokk.State == CreatureState.Alive && swings < duration - 3) {
                                Assert.AreSame(thokk, hero.CurrentField.FindCreature(11, 10));
                                QuestAcquisitionTests.Act(game, CreatureAction.caAttackMelee, Directions.DtEast);
                                swings++;
                            }
                        }
                        Assert.AreEqual(CreatureState.Dead, thokk.State, role);
                        Assert.AreSame(hero, thokk.LastAttacker);
                        Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, ring.UID);
                        Assert.IsFalse(ring.InUse);
                        Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
                        Assert.AreSame(hela, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Hela));
                        QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                        Assert.AreSame(ring, hela.FindItem("Ring_SoulTrapping"));
                        turns = swings + 4; // Drink, equip, remove, wait for handoff.
                        Assert.AreEqual(duration - (turns - 1), hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration, role);
                        Console.WriteLine("{0}: {1} swings, {2} turns", role, swings, turns);
                        CheckDelivery(game, role, turns);
                        game.SaveGame(Slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                    using (var game = TravelTests.Load(Slot)) {
                        CheckDelivery(game, role, turns);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }
    }
}
