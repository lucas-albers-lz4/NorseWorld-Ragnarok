using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.DeathRayQuestTests;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class SoulBeamTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void DeathBeam_ThokkSurvivesEitherTargetOrderUntilRemovalAndHandoff()
        {
            foreach (bool thokkFirst in new[] { true, false })
            using (new SeededEngine(59)) {
                using (var game = PrepareLane(2)) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_SoulTrapping");
                    hero.WearItem(ring);
                    Assert.IsTrue(ring.InUse);
                    Assert.AreEqual(0, ring.Bonus);
                    var thokk = Place(game, GlobalVars.cid_Thokk, thokkFirst ? 1 : 2);
                    var rat = hero.CurrentField.AddCreature(thokkFirst ? 18 : 19, 10, game.FindDataEntry("Rat").GUID);
                    int turn = hero.Turn;
                    Fire(game);
                    Assert.AreEqual(CreatureState.Dead, thokk.State);
                    Assert.AreEqual(CreatureState.Dead, rat.State);
                    Assert.AreSame(hero, thokk.LastAttacker);
                    Assert.AreSame(hero, rat.LastAttacker);
                    Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, ring.UID);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load(Slot)) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_SoulTrapping");
                    Assert.IsFalse(ring.InUse);
                    Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                    TestWorld.ApplyEffect(hero, NWR.Effects.EffectID.eid_Invulnerable);
                    var hela = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Hela);
                    QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    Assert.AreSame(hela, ring.Owner);
                    Assert.IsTrue(QuestValidationTests.RequireQuest(game, GlobalVars.iid_SoulTrapping_Ring).IsComplete);
                    Assert.AreEqual(CreatureState.Alive, game.FindCreature(GlobalVars.cid_Balder).State);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
