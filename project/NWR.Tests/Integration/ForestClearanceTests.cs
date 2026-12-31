using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class ForestClearanceTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private const string Orb = "ImprisoningOrb";
        private const string Wand = "Wand_Displacement";

        [Test]
        public void OldmanDialogue_OffersBothWaysToClearTheForest()
        {
            var reward = DialogScenarios.OldmanReward(Root);
            var offer = reward.ParentNode;
            var acceptance = offer.SelectSingleNode("Topic[not(Condition)]");
            Assert.IsNotNull(acceptance);
            StringAssert.Contains("Прогони или одолей всех враждебных тварей в этом лесу",
                DialogScenarios.RequiredText(offer, "Answer"));
            Assert.AreEqual("Я прогоню или одолею их всех!", DialogScenarios.RequiredText(acceptance, "Phrase"));
            Assert.AreEqual("В этом лесу больше нет врагов!", DialogScenarios.RequiredText(reward, "Phrase"));
        }

        // #141. Isolate the last hostile, keeping the forest, neutral actors
        // and Oldman. Supply both tools and save before choosing a target.
        private static void Prepare()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var elder = game.FindCreature(GlobalVars.cid_Oldman);
            var forest = elder.CurrentField;
            for (int i = forest.Creatures.Count - 1; i >= 0; i--) {
                var other = forest.Creatures[i];
                if (other != elder && elder.IsEnemy(other)) forest.Creatures.Delete(i);
            }
            TravelTests.WalkForest(game, elder);
            Assert.IsTrue(elder.FieldCleared);
            var fume = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("WeirdFume").GUID);
            Assert.IsTrue(hero.IsNear(fume.Location));
            Assert.IsTrue(fume.Imprisonable);
            Assert.IsFalse(elder.FieldCleared);
            TestWorld.SpawnItem(hero, Orb, 1, true).State = ItemState.is_Normal;
            var wand = TestWorld.SpawnItem(hero, Wand, 1, true);
            wand.State = ItemState.is_Normal;
            wand.Bonus = 2;
            game.SaveGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static NWCreature Check(NWGameSpace game, bool imprisoned, bool claimed = false)
        {
            var hero = game.Player;
            var elder = game.FindCreature(GlobalVars.cid_Oldman);
            var forest = elder.CurrentField;
            var destination = imprisoned ? game.GetField(GlobalVars.Layer_Vanaheim, 0, 0) : forest;
            var fume = (NWCreature)destination.Creatures.FindByCLSID(game.FindDataEntry("WeirdFume").GUID);
            Assert.IsNotNull(fume);
            Assert.AreSame(destination, fume.CurrentField);
            Assert.AreSame(fume, destination.FindCreature(fume.PosX, fume.PosY));
            Assert.AreEqual(CreatureState.Alive, fume.State);
            Assert.AreEqual(8, fume.HPCur);
            Assert.AreEqual(0, hero.Experience);
            Assert.IsTrue(elder.IsEnemy(fume));
            Assert.IsTrue(fume.HasTurn());
            Assert.AreEqual(imprisoned, forest.Creatures.IndexOf(fume) < 0);
            Assert.AreEqual(imprisoned, elder.FieldCleared);
            Assert.AreSame(forest, hero.CurrentField);
            var reward = DialogScenarios.OldmanReward(Root);
            Assert.AreEqual(imprisoned, DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Condition")));
            Assert.AreEqual(!claimed, DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward.ParentNode, "Condition")));
            DialogScenarios.RequireSwords(elder, hero, claimed ? 0 : 1, claimed ? 1 : 0);
            return fume;
        }

        private static void TargetFume(bool imprison)
        {
            using var game = TravelTests.Load();
            var hero = game.Player;
            // Refresh sight with an ordinary turn after loading.
            QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            var fume = Check(game, false);
            int turn = hero.Turn;
            var origin = fume.Location.Clone();
            Assert.IsTrue(game.IsCreatureVisible(fume, hero.CurrentField.GetTile(fume.PosX, fume.PosY)));
            var item = hero.FindItem(imprison ? Orb : Wand);
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.IsNotNull(host.PendingTarget);
            Assert.AreSame(item, host.PendingTarget.Source);
            Assert.AreEqual(imprison ? EffectID.eid_Imprisoning : EffectID.eid_Displacement, host.PendingTarget.EffID);
            Assert.IsFalse(game.FindCreature(GlobalVars.cid_Oldman).FieldCleared);
            host.AnswerCreatureTarget(fume);
            Assert.IsNull(host.PendingTarget);
            Assert.AreSame(fume, Check(game, imprison));
            if (!imprison) Assert.AreNotEqual(origin, fume.Location);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            FieldPlay.Approach(game, game.FindCreature(GlobalVars.cid_Oldman), 25);
            Assert.AreSame(fume, Check(game, imprison));
            Assert.AreEqual(imprison ? 2 : 1, hero.FindItem(Wand).Bonus);
            Assert.IsNotNull(hero.FindItem(Orb));
            Console.WriteLine("Forest action {0} on turn {1}, target {2} HP {3}, XP {4}", item.Entry.Sign,
                turn, fume.CurrentField.LandEntry.Sign, fume.HPCur, hero.Experience);
            if (imprison) game.SaveGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void ImprisoningOrb_NoLandingKeepsTheEnemyUntilASpaceOpens()
        {
            using var seed = new SeededEngine(66);
            Prepare();
            using var game = TravelTests.Load();
            var hero = game.Player;
            QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            var fume = Check(game, false);
            var origin = fume.Location.Clone();
            var orb = hero.FindItem(Orb);
            var host = (TestHost)GlobalVars.nwrHost;
            var field = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
            // Seal every possible landing. The orb must not force a transfer
            // to (0,0) when the random placement attempts are exhausted.
            for (int y = 0; y < field.Height; y++) {
                for (int x = 0; x < field.Width; x++) {
                    field.GetTile(x, y).Foreground = PlaceID.pid_DungeonWall;
                }
            }
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, orb.UID);
            host.AnswerCreatureTarget(fume);
            Assert.AreSame(fume, Check(game, false));
            Assert.AreEqual(origin, fume.Location);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreSame(orb, hero.FindItem(Orb));

            var opening = field.GetTile(0, 0);
            Assert.IsNull(field.FindCreature(0, 0));
            opening.Foreground = PlaceID.pid_Undefined;
            opening.Background = PlaceID.pid_Grass;
            game.DoPlayerAction(CreatureAction.caItemUse, orb.UID);
            host.AnswerCreatureTarget(fume);
            Assert.AreSame(fume, Check(game, true));
            Assert.AreSame(fume, field.FindCreature(0, 0));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 2, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void ImprisoningOrb_RemovesLivingHostileAndUnlocksDemonBaneUnlikeDisplacement()
        {
            using var seed = new SeededEngine(66);
            Prepare();
            TargetFume(imprison: false);
            TargetFume(imprison: true);
            using (var game = TravelTests.Load()) {
                Check(game, true);
                var elder = game.FindCreature(GlobalVars.cid_Oldman);
                Assert.IsTrue(game.Player.IsNear(elder.Location));
                var reward = DialogScenarios.OldmanReward(Root);
                Assert.IsTrue(DialogScript.Check(elder, game.Player, DialogScenarios.RequiredText(reward, "Action")));
                Check(game, true, claimed: true);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                Check(game, true, claimed: true);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
