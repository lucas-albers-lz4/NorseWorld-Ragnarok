using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class StairRecoveryTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static void CheckParty(Player hero, int charges = 2)
        {
            var party = ((LeaderBrain)hero.Brain).Members;
            Assert.AreEqual(2, party.Count);
            var guard = party[1];
            Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
            Assert.AreSame(hero.CurrentField, guard.CurrentField);
            Assert.AreSame(guard, hero.CurrentField.FindCreature(guard.PosX, guard.PosY));
            Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            Assert.IsTrue(hero.FindItem("Mace").InUse);
            Assert.IsNotNull(hero.FindItem("PickAxe"));
            Assert.AreEqual(charges, hero.FindItem("Wand_Tunneling").Bonus);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void Aim(NWGameSpace game, Item tool, int direction)
        {
            int turn = game.Player.Turn;
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, tool.UID);
            Assert.AreSame(tool, host.PendingTarget.Source);
            host.AnswerDirection(direction);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, game.Player.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void RemoveStair(NWGameSpace game)
        {
            var hero = game.Player;
            var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
            hero.RecruitMercenary(guard, guard, false);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            Gate stair = null;
            for (int i = 0; i < forest.Features.Count; i++) {
                var gate = forest.Features[i] as Gate;
                if (gate != null && gate.CLSID == PlaceID.pid_StairsDown) stair = gate;
            }
            Assert.IsNotNull(stair);
            Assert.IsNull(forest.FindCreature(stair.PosX, stair.PosY));
            hero.TransferTo(forest.Layer.EntryID, 4, 4, stair.PosX, stair.PosY, StaticData.MapArea, true, true);
            var tile = forest.GetTile(stair.PosX, stair.PosY);
            Assert.AreEqual(PlaceID.pid_StairsDown, tile.ForeBase);
            var pick = TestWorld.SpawnItem(hero, "PickAxe", 1, true);
            var wand = TestWorld.SpawnItem(hero, "Wand_Tunneling", 1, true);
            wand.State = pick.State = ItemState.is_Normal;
            wand.Bonus = 3;
            Console.WriteLine("Stair {0} to {1} {2}", hero.Location, stair.TargetField, stair.TargetPos);
            Aim(game, pick, Directions.DtPlace);
            Assert.AreEqual(PlaceID.pid_Undefined, tile.ForeBase);
            TryVerticalTools(game, Directions.DtNadir);
            CheckParty(hero);
        }

        // The map prompt supplies only planar directions. Inject the vertical
        // direction to check the effect handlers on each side of the crossing.
        private static void TryVerticalTools(NWGameSpace game, int direction)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            var tile = field.GetTile(hero.PosX, hero.PosY);
            var wand = hero.FindItem("Wand_Tunneling");
            int charges = wand.Bonus;
            Aim(game, hero.FindItem("PickAxe"), direction);
            Assert.AreEqual(PlaceID.pid_Undefined, tile.ForeBase);
            Aim(game, wand, direction);
            Assert.AreEqual(charges - 1, wand.Bonus);
            Assert.AreEqual(PlaceID.pid_Undefined, tile.ForeBase);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, direction);
            Assert.AreSame(field, hero.CurrentField);
        }

        private static void PrepareLanding(NWGameSpace game)
        {
            var hero = game.Player;
            // Reserve an unoccupied landing and space for the guard. On the
            // original rock the fallback can pick an occupied landing.
            var caves = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
            for (int x = hero.PosX - 1; x <= hero.PosX + 1; x++) {
                for (int y = hero.PosY - 1; y <= hero.PosY + 1; y++) {
                    Assert.IsNull(caves.FindCreature(x, y));
                    Assert.IsNull(caves.FindGate(x, y));
                    caves.GetTile(x, y).Background = PlaceID.pid_Floor;
                    caves.GetTile(x, y).Foreground = PlaceID.pid_Undefined;
                }
            }
            hero.SetSkill(SkillID.Sk_Terraforming, 1);
        }

        private static void MakeHole(NWGameSpace game, int kind)
        {
            var hero = game.Player;
            Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Terraforming));
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Terraforming);
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.AreEqual(EffectID.eid_Geology, host.PendingTarget.EffID);
            host.PendingTarget.Ext.SetParam(EffectParams.ep_TileID, kind);
            host.AnswerPlace(hero.Location);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(kind, hero.CurrentField.GetTile(hero.PosX, hero.PosY).ForeBase);
        }

        private static void CheckEnd(Player hero, ExtPoint square, bool above)
        {
            CheckParty(hero);
            Assert.AreEqual(above ? GlobalVars.Layer_Midgard : GlobalVars.Layer_Svartalfheim1, hero.LayerID);
            Assert.AreEqual(above ? new ExtPoint(4, 4) : new ExtPoint(1, 0), hero.Field);
            Assert.AreEqual(square, hero.Location);
            var field = hero.CurrentField;
            var gate = field.FindGate(square.X, square.Y);
            int kind = above ? PlaceID.pid_HoleDown : PlaceID.pid_HoleUp;
            Assert.AreEqual(kind, field.GetTile(square.X, square.Y).ForeBase);
            Assert.AreEqual(kind, gate.CLSID);
            Assert.AreEqual(above ? GlobalVars.Layer_Svartalfheim1 : GlobalVars.Layer_Midgard, gate.TargetLayer);
            Assert.AreEqual(above ? new ExtPoint(1, 0) : new ExtPoint(4, 4), gate.TargetField);
            Assert.AreEqual(square, gate.TargetPos);
        }

        // TRAP-08. The original stairs lead to (1,2). The new hole should
        // lead to the field directly beneath the forest, (1,0).
        private static ExtPoint Descend()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            ExtPoint square;
            using (var game = TravelTests.Load()) {
                RemoveStair(game);
                var hero = game.Player;
                square = hero.Location;
                int features = hero.CurrentField.Features.Count;
                PrepareLanding(game);
                MakeHole(game, PlaceID.pid_HoleDown);
                CheckEnd(hero, square, true);
                Assert.AreEqual(features, hero.CurrentField.Features.Count);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                CheckEnd(game.Player, square, true);
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
                CheckEnd(game.Player, square, false);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            return square;
        }

        [Test]
        public void Terraforming_ReplacesDestroyedStairAndLevitationAllowsReturn()
        {
            using (new SeededEngine(58)) {
                ExtPoint square = Descend();
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    CheckEnd(hero, square, false);
                    Assert.IsNull(hero.FindItem("LazlulRope"));
                    hero.SetAbility(AbilityID.Ab_Levitation, 1);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    CheckEnd(hero, square, true);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    CheckEnd(game.Player, square, true);
                    Assert.AreEqual(1, game.Player.GetAbility(AbilityID.Ab_Levitation));
                }
            }
        }

        private static void CannotClimb(NWGameSpace game, ExtPoint square)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            host.Messages.Clear();
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
            CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NoRope));
            CheckEnd(game.Player, square, false);
        }

        // TRAP-09. The Temple route gets the original rope. Supply one here
        // so the same Viking can attempt the return with and without a bag.
        [Test]
        public void NewHole_RequiresLooseRopeForGroundedReturnAfterReload()
        {
            using (new SeededEngine(58)) {
                ExtPoint square = Descend();
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    CannotClimb(game, square);
                    var rope = TestWorld.SpawnItem(hero, "LazlulRope", 1, true);
                    var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    Assert.IsTrue(hero.PutInBag(bag, rope));
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var bag = hero.FindItem("RedBag");
                    Assert.AreEqual(1, bag.Contents.Count);
                    var rope = (Item)bag.Contents[0];
                    Assert.AreEqual("LazlulRope", rope.Entry.Sign);
                    Assert.AreSame(bag, rope.Owner);
                    CannotClimb(game, square);
                    Assert.IsTrue(hero.TakeFromBag(bag, rope));
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    CheckEnd(hero, square, true);
                    Assert.AreSame(hero, rope.Owner);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    CheckEnd(game.Player, square, true);
                    Assert.AreEqual(0, game.Player.FindItem("RedBag").Contents.Count);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(game.Player, "LazlulRope"));
                }
            }
        }

        [Test]
        public void Terraforming_CanReopenTheCeilingFromBelow()
        {
            using (new SeededEngine(58)) {
                var square = Descend();
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    CheckEnd(hero, square, false);
                    Aim(game, hero.FindItem("PickAxe"), Directions.DtPlace);
                    Assert.AreEqual(PlaceID.pid_Undefined, hero.CurrentField.GetTile(square.X, square.Y).ForeBase);
                    TryVerticalTools(game, Directions.DtZenith);
                    MakeHole(game, PlaceID.pid_HoleUp);
                    Assert.AreEqual(1, hero.FindItem("Wand_Tunneling").Bonus);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(1, hero.FindItem("Wand_Tunneling").Bonus);
                    hero.SetAbility(AbilityID.Ab_Levitation, 1);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
                    Assert.AreEqual(square, hero.Location);
                    CheckParty(hero, 1);
                }
            }
        }

        [Test]
        public void LegacyOverlappingGates_UseLastSavedDestination()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (var game = TravelTests.Load()) {
                var field = game.Player.CurrentField;
                var square = game.Player.Location;
                field.AddGate(PlaceID.pid_HoleDown, square.X, square.Y,
                    GlobalVars.Layer_Svartalfheim1, new ExtPoint(1, 2), new ExtPoint(15, 13));
                // Mimic the old AddGate appending a second exit of the same type.
                var latest = new Gate(game, field) {
                    CLSID = PlaceID.pid_HoleDown, TargetLayer = GlobalVars.Layer_Svartalfheim1,
                    TargetField = new ExtPoint(1, 0), TargetPos = new ExtPoint(11, 10)
                };
                latest.SetPos(square.X, square.Y);
                field.Features.Add(latest);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var gate = hero.CurrentField.FindGate(hero.PosX, hero.PosY);
                Assert.AreEqual(new ExtPoint(1, 0), gate.TargetField);
                Assert.AreEqual(new ExtPoint(11, 10), gate.TargetPos);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
