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
            wand.Bonus = 2;
            Console.WriteLine("Stair {0} to {1} {2}", hero.Location, stair.TargetField, stair.TargetPos);
            Aim(game, pick, Directions.DtPlace);
            Assert.AreEqual(PlaceID.pid_Undefined, tile.ForeBase);
            CheckParty(hero);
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
                    MakeHole(game, PlaceID.pid_HoleUp);
                    Assert.AreEqual(2, hero.FindItem("Wand_Tunneling").Bonus);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(2, hero.FindItem("Wand_Tunneling").Bonus);
                    hero.SetAbility(AbilityID.Ab_Levitation, 1);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
                    Assert.AreEqual(square, hero.Location);
                    CheckParty(hero);
                }
            }
        }

        private static void Refuse(NWGameSpace game, Item wand, int direction)
        {
            var hero = game.Player;
            int turn = hero.Turn, charges = wand.Bonus;
            var field = hero.CurrentField;
            var square = hero.Location;
            int features = field.Features.Count;
            var tile = field.GetTile(square.X, square.Y);
            int foreground = tile.Foreground;
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
            Assert.AreSame(wand, host.PendingTarget.Source);
            game.ProcessGameStep();
            Assert.AreEqual(turn, hero.Turn, "waiting for direction");
            if (direction == Directions.DtNone) host.CancelTarget();
            else host.AnswerDirection(direction);
            game.ProcessGameStep();
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(charges, wand.Bonus);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreEqual(square, hero.Location);
            Assert.AreEqual(features, field.Features.Count);
            Assert.AreEqual(foreground, tile.Foreground);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CheckLink(NWField from, ExtPoint start, NWField to, ExtPoint end, int kind)
        {
            var gate = from.FindGate(start.X, start.Y);
            Assert.IsNotNull(gate);
            Assert.AreEqual(kind, gate.CLSID);
            Assert.AreEqual(kind, from.GetTile(start.X, start.Y).ForeBase);
            Assert.AreEqual(to.Layer.EntryID, gate.TargetLayer);
            Assert.AreEqual(to.Coords, gate.TargetField);
            Assert.AreEqual(end, gate.TargetPos);
        }

        // TRAP-23. Select each real starter kit in the same saved world.
        // Supply a pick and stage a clear site to isolate the effort roll.
        [Test]
        public void Pick_AllStartingProfessionsKeepTheFullBaseRoll()
        {
            foreach (var role in new[] { "Viking", "Woodsman", "Sage", "Alchemist", "Blacksmith", "Conjurer" }) {
                using (new SeededEngine(58)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    using (var game = TravelTests.Load()) {
                        game.SelectHero(role, "Prospector");
                        var hero = game.Player;
                        Assert.AreEqual(role, hero.Entry.Sign);
                        Assert.Less(hero.Strength, 20);
                        var from = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                        var to = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                        var square = Stand(hero, from, to);
                        to.GetTile(square.X, square.Y).Background = PlaceID.pid_CaveFloor;
                        to.GetTile(square.X, square.Y).Foreground = PlaceID.pid_Undefined;
                        CalmField(hero);
                        var pick = TestWorld.SpawnItem(hero, "PickAxe", 1, true);
                        int start = hero.Turn;
                        StartPickWithRoll(game, pick, 20);
                        Assert.AreEqual(19, game.DiggingTurnsLeft, role);
                        FinishPick(game, 19);
                        CheckLink(from, square, to, square, PlaceID.pid_HoleDown);
                        Assert.AreEqual(start + 20, hero.Turn);
                        Console.WriteLine("{0} Strength {1}, pick turns {2}", role, hero.Strength, hero.Turn - start);
                    }
                }
            }
        }

        private static void StartPickWithRoll(NWGameSpace game, Item pick, int roll)
        {
            // Select a seed for the first inclusive 10..20 draw, without
            // replacing the production RNG or consuming a game draw here.
            int seed = 0;
            while (new Random(seed).Next(10, 21) != roll) seed++;
            using (new SeededEngine(seed)) Aim(game, pick, Directions.DtNadir);
        }

        [Test]
        public void Pick_StrengthThresholdsFloorAndChangedStrengthAfterReload()
        {
            // Strength, base roll, total turns. Use a new job for each roll.
            foreach (var test in new[] {
                new[] { 19, 20, 20 }, new[] { 20, 20, 19 }, new[] { 29, 20, 19 },
                new[] { 30, 20, 18 }, new[] { 67, 20, 18 }, new[] { 20, 10, 10 },
                new[] { 30, 11, 10 }, new[] { 67, 10, 10 }
            }) {
                using (new SeededEngine(58)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    using (var game = TravelTests.Load()) {
                        RemoveStair(game);
                        PrepareLanding(game);
                        var hero = game.Player;
                        CalmField(hero);
                        hero.Strength = test[0];
                        int turn = hero.Turn, hunger = hero.Satiety;
                        StartPickWithRoll(game, hero.FindItem("PickAxe"), test[1]);
                        Assert.AreEqual(test[2] - 1, game.DiggingTurnsLeft, "Strength " + test[0]);
                        if (test[0] == 30 && test[1] == 20) {
                            game.PauseDigging();
                            hero.Strength = 19;
                            game.SaveGame(Slot);
                            game.LoadGame(Slot);
                            hero = game.Player;
                            Assert.AreEqual(19, hero.Strength);
                            Assert.IsFalse(game.IsDigging);
                            StartPickWithRoll(game, hero.FindItem("PickAxe"), 10);
                            Assert.AreEqual(16, game.DiggingTurnsLeft);
                        }
                        FinishPick(game, test[2] - (hero.Turn - turn));
                        Assert.AreEqual(turn + test[2], hero.Turn);
                        Assert.AreEqual(hunger - test[2], hero.Satiety);
                        CheckEnd(hero, hero.Location, true);
                        Console.WriteLine("Strength {0}, roll {1}, charged {2}", test[0], test[1], test[2]);
                    }
                }
            }
        }

        // Keep the timing fixtures independent of the separate threat case.
        private static void CalmField(Player hero)
        {
            var creatures = hero.CurrentField.Creatures;
            for (int i = 0; i < creatures.Count; i++) {
                if (!creatures[i].IsPlayer && !creatures[i].Mercenary)
                    creatures[i].Alignment = Alignment.am_Neutral;
            }
        }

        private static void DigTurn(NWGameSpace game)
        {
            int turn = game.Player.Turn, hunger = game.Player.Satiety;
            Assert.IsTrue(game.IsDigging, "work paused at turn " + turn);
            game.ContinueDigging();
            game.ContinueDigging(); // more than one input tick cannot buy a second step
            game.ProcessGameStep();
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, game.Player.Turn);
            Assert.AreEqual(hunger - 1, game.Player.Satiety);
        }

        private static void FinishPick(NWGameSpace game, int remaining)
        {
            var hero = game.Player;
            var here = hero.Location;
            var field = hero.CurrentField;
            while (remaining > 0) {
                Assert.AreEqual(remaining--, game.DiggingTurnsLeft);
                Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(here.X, here.Y).ForeBase);
                DigTurn(game);
            }
            Assert.IsFalse(game.IsDigging);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreEqual(here, hero.Location);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Pick_ResumesDestroyedStairAfterEscapeDamageAndReload()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                int total, start, satiety;
                ExtPoint square;
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    PrepareLanding(game);
                    var hero = game.Player;
                    CalmField(hero);
                    var pick = hero.FindItem("PickAxe");
                    square = hero.Location;
                    start = hero.Turn;
                    satiety = hero.Satiety;
                    using (new SeededEngine(3)) Aim(game, pick, Directions.DtNadir);
                    total = new Random(3).Next(11) + 10;
                    Assert.AreEqual(total - 1, game.DiggingTurnsLeft);
                    DigTurn(game);
                    game.ContinueDigging();
                    game.PauseDigging();
                    game.ContinueDigging();
                    game.ProcessGameStep();
                    Assert.AreEqual(start + 2, hero.Turn);
                    Aim(game, pick, Directions.DtNadir);
                    Assert.AreEqual(total - 3, game.DiggingTurnsLeft);
                    hero.ApplyDamage(1, DamageKind.Physical, null, "");
                    Assert.IsFalse(game.IsDigging);
                    Aim(game, pick, Directions.DtNadir);
                    Assert.AreEqual(total - 4, game.DiggingTurnsLeft);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.IsFalse(game.IsDigging);
                    Assert.AreEqual(start + 4, hero.Turn);
                    CalmField(hero);
                    var pick = hero.FindItem("PickAxe");
                    Aim(game, pick, Directions.DtNadir);
                    FinishPick(game, total - 5);
                    Assert.AreEqual(start + total, hero.Turn);
                    Assert.AreEqual(satiety - total, hero.Satiety);
                    CheckEnd(hero, square, true);
                    Refuse(game, pick, Directions.DtNadir);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    CheckEnd(game.Player, square, true);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
                    CheckEnd(game.Player, square, false);
                }
            }
        }

        [Test]
        public void Pick_OppositeJobsSurviveTravelAndOnlyOneCanFinish()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var pick = TestWorld.SpawnItem(hero, "PickAxe", 1, true);
                    var first = game.GetField(GlobalVars.Layer_Svartalfheim1, 0, 0);
                    var other = game.GetField(GlobalVars.Layer_Svartalfheim2, 0, 0);
                    var above = game.GetField(GlobalVars.Layer_Midgard, 3, 4);
                    var square = Stand(hero, first, other);
                    CalmField(hero);
                    foreach (var field in new[] { above, other }) {
                        Assert.IsNull(field.FindGate(square.X, square.Y));
                        field.GetTile(square.X, square.Y).Background = PlaceID.pid_Floor;
                        field.GetTile(square.X, square.Y).Foreground = PlaceID.pid_Undefined;
                    }
                    hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 30, "");
                    Aim(game, pick, Directions.DtZenith);
                    int up = game.DiggingTurnsLeft;
                    DigTurn(game);
                    Aim(game, pick, Directions.DtNadir);
                    int down = game.DiggingTurnsLeft;
                    Assert.Greater(down, 0);
                    Stand(hero, other);
                    Assert.IsFalse(game.IsDigging);
                    game.SaveGame(Slot);
                    game.LoadGame(Slot);
                    pick = hero.FindItem("PickAxe");
                    hero.TransferTo(first.Layer.EntryID, 0, 0, square.X, square.Y, StaticData.MapArea, true, true);
                    Aim(game, pick, Directions.DtNadir);
                    Assert.AreEqual(down - 1, game.DiggingTurnsLeft);
                    Aim(game, pick, Directions.DtZenith);
                    FinishPick(game, up - 2);
                    CheckLink(first, square, above, square, PlaceID.pid_HoleUp);
                    CheckLink(above, square, first, square, PlaceID.pid_HoleDown);
                    Refuse(game, pick, Directions.DtNadir);
                    Aim(game, pick, Directions.DtPlace);
                    Aim(game, pick, Directions.DtZenith);
                    Assert.GreaterOrEqual(game.DiggingTurnsLeft, 9, "reopening requires new work");
                }
            }
        }

        [Test]
        public void Pick_DangerControlAndToolLossStopAutomaticTurns()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    PrepareLanding(game);
                    var hero = game.Player;
                    CalmField(hero);
                    var pick = hero.FindItem("PickAxe");
                    hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
                    var guard = ((LeaderBrain)hero.Brain).Members[1];
                    int guardTurn = guard.Turn;
                    Aim(game, pick, Directions.DtNadir);
                    int left = game.DiggingTurnsLeft;
                    DigTurn(game);
                    Assert.AreEqual(guardTurn, guard.Turn);
                    Assert.AreEqual(3, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                    hero.Items.Extract(pick);
                    int turn = hero.Turn;
                    game.ContinueDigging();
                    game.ProcessGameStep();
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.IsFalse(game.IsDigging);
                    hero.Items.Add(pick, false);
                    Aim(game, pick, Directions.DtNadir);
                    Assert.AreEqual(left - 2, game.DiggingTurnsLeft);
                    hero.AddEffect(EffectID.eid_CaughtInNet, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
                    game.ContinueDigging();
                    Assert.IsFalse(game.IsDigging);
                    Refuse(game, pick, Directions.DtNadir);
                    hero.Effects.Remove(hero.Effects.FindEffectByID(EffectID.eid_CaughtInNet));
                    Aim(game, pick, Directions.DtNadir);
                    Assert.AreEqual(left - 3, game.DiggingTurnsLeft);
                    int x = hero.PosX + 1, y = hero.PosY;
                    if (hero.CurrentField.FindCreature(x, y) != null) x -= 2;
                    Assert.IsNull(hero.CurrentField.FindCreature(x, y));
                    var foe = hero.CurrentField.AddCreature(x, y, game.FindDataEntry("Rat").GUID);
                    foe.Alignment = AlignmentEx.GenAlignment(AlignmentEx.am_Mask_Lawful, AlignmentEx.am_Mask_Evil);
                    Assert.IsTrue(foe.IsEnemy(hero));
                    game.ContinueDigging();
                    game.ProcessGameStep();
                    Assert.IsFalse(game.IsDigging);
                    Assert.AreEqual(turn + 2, hero.Turn);
                }
            }
        }

        [Test]
        public void Pick_ChangedTerrainInvalidatesWorkBeforeCompletion()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    PrepareLanding(game);
                    var hero = game.Player;
                    CalmField(hero);
                    var pick = hero.FindItem("PickAxe");
                    var floor = hero.CurrentField.GetTile(hero.PosX, hero.PosY);
                    var other = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                    var below = other.GetTile(hero.PosX, hero.PosY);
                    Aim(game, pick, Directions.DtNadir);
                    while (game.DiggingTurnsLeft > 1) DigTurn(game);
                    Assert.AreEqual(1, game.DiggingTurnsLeft);
                    int turn = hero.Turn;
                    game.ContinueDigging();
                    Assert.AreEqual(TurnState.Done, game.TurnState);
                    below.Foreground = PlaceID.pid_StairsDown;
                    game.ProcessGameStep();
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.IsFalse(game.IsDigging);
                    Assert.AreEqual(PlaceID.pid_Undefined, floor.ForeBase);
                    Assert.AreEqual(PlaceID.pid_StairsDown, below.ForeBase);
                    Assert.IsNull(other.FindGate(hero.PosX, hero.PosY));
                    below.Foreground = PlaceID.pid_Undefined;
                    Aim(game, pick, Directions.DtNadir);
                    Assert.GreaterOrEqual(game.DiggingTurnsLeft, 9);
                    game.PauseDigging();
                    floor.Background = PlaceID.pid_DungeonFloor;
                    Aim(game, pick, Directions.DtNadir);
                    Assert.GreaterOrEqual(game.DiggingTurnsLeft, 9);
                }
            }
        }

        [Test]
        public void Pick_FloodOnTheNextTurnMatchesOrdinaryWaiting()
        {
            // Stage a single occupied interior tile to exercise the actual
            // room flood effect without depending on empty-cell handling.
            foreach (bool dig in new[] { false, true }) {
                using (new SeededEngine(58)) {
                    SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                    using (var game = TravelTests.Load()) {
                        RemoveStair(game);
                        PrepareLanding(game);
                        var hero = game.Player;
                        CalmField(hero);
                        var field = hero.CurrentField;
                        int x = hero.PosX, y = hero.PosY;
                        Aim(game, hero.FindItem("PickAxe"), Directions.DtNadir);
                        Assert.IsTrue(game.IsDigging);
                        using (var room = new DungeonRoom(game, field)) {
                            room.SetArea(x - 1, y - 1, x + 1, y + 1);
                            var flood = new MapEffect(game, field, EffectID.eid_Flood, null, EffectAction.ea_EachTurn, 1, 0);
                            flood.Ext = new EffectExt();
                            flood.Ext.SetParam(EffectParams.ep_DunRoom, room);
                            field.Effects.Add(flood);
                            int hunger = hero.Satiety;
                            if (dig) game.ContinueDigging();
                            else game.DoPlayerAction(CreatureAction.caWait, 0);
                            game.ProcessGameStep();
                            Assert.AreEqual(hunger - 1, hero.Satiety);
                            Assert.AreEqual(PlaceID.pid_Water, field.GetTile(x, y).BackBase);
                            Assert.AreEqual(CreatureState.Dead, hero.State);
                            Assert.IsFalse(game.IsDigging);
                            int dead = hero.Turn;
                            game.ContinueDigging();
                            game.ProcessGameStep();
                            Assert.AreEqual(dead, hero.Turn);
                            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                        }
                    }
                }
            }
        }

        [Test]
        public void Pick_StopsWhenRemoteBattleOutcomeArrives()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    PrepareLanding(game);
                    var hero = game.Player;
                    CalmField(hero);
                    Aim(game, hero.FindItem("PickAxe"), Directions.DtNadir);
                    var outcomes = ((TestHost)GlobalVars.nwrHost).RagnarokOutcomes;
                    Assert.IsEmpty(outcomes);
                    // Stage the defeated defenders independently of combat RNG.
                    game.IsRagnarok = true;
                    foreach (int id in new[] { GlobalVars.cid_Heimdall, GlobalVars.cid_Thor, GlobalVars.cid_Tyr,
                            GlobalVars.cid_Freyr, GlobalVars.cid_Odin }) game.SetVolatileState(id, VolatileState.Destroyed);
                    DigTurn(game);
                    Assert.IsFalse(game.IsDigging);
                    CollectionAssert.AreEqual(new[] { EventID.event_Defeat }, outcomes);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void Pick_LoadingAnOlderWorldAtTheSameSiteClearsUnfinishedWork()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    PrepareLanding(game);
                    var hero = game.Player;
                    CalmField(hero);
                    game.SaveGame(Slot);
                    using (var reader = new System.IO.BinaryReader(System.IO.File.OpenRead(
                            NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, Slot)))) {
                        var header = new FileHeader();
                        header.Read(reader);
                        Assert.Less(header.Version.Revision, 26);
                    }
                    using (new SeededEngine(3)) Aim(game, hero.FindItem("PickAxe"), Directions.DtNadir);
                    int first = game.DiggingTurnsLeft;
                    DigTurn(game);
                    Assert.AreEqual(first - 1, game.DiggingTurnsLeft);
                    game.LoadGame(Slot);
                    Assert.IsFalse(game.IsDigging);
                    using (new SeededEngine(3)) Aim(game, hero.FindItem("PickAxe"), Directions.DtNadir);
                    Assert.AreEqual(first, game.DiggingTurnsLeft);
                }
            }
        }

        [Test]
        public void Pick_CancelAndInvalidDirectionsTakeNoTurn()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    var pick = game.Player.FindItem("PickAxe");
                    Refuse(game, pick, Directions.DtNone);
                    Refuse(game, pick, Directions.DtZenith);
                    Stand(game.Player, game.GetField(GlobalVars.Layer_Svartalfheim3, 0, 0));
                    Refuse(game, pick, Directions.DtNadir);
                }
            }
        }

        [Test]
        public void Pick_DoesNotEraseAnActiveStairWhenAimedDown()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    var hero = game.Player;
                    var pick = hero.FindItem("PickAxe");
                    hero.CurrentField.GetTile(hero.PosX, hero.PosY).Foreground = PlaceID.pid_StairsDown;
                    Refuse(game, pick, Directions.DtNadir);
                }
            }
        }

        [Test]
        public void Tunneling_ReplacesDestroyedStairOnceAndSavesBothEnds()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                ExtPoint square;
                using (var game = TravelTests.Load()) {
                    RemoveStair(game);
                    PrepareLanding(game);
                    var hero = game.Player;
                    var forest = hero.CurrentField;
                    square = hero.Location;
                    int count = forest.Features.Count;
                    var wand = hero.FindItem("Wand_Tunneling");
                    Refuse(game, wand, Directions.DtNone);
                    var below = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                    var occupant = below.AddCreature(square.X, square.Y, game.FindDataEntry("Rat").GUID);
                    Aim(game, wand, Directions.DtNadir);
                    Assert.AreSame(occupant, below.FindCreature(square.X, square.Y));
                    Assert.AreSame(forest, hero.CurrentField);
                    Assert.AreEqual(square, hero.Location);
                    Assert.AreEqual(count, forest.Features.Count);
                    CheckParty(hero, 1);
                    Refuse(game, wand, Directions.DtNadir);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    CheckParty(hero, 1);
                    Assert.AreEqual(square, hero.Location);
                    var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var caves = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                    Assert.AreSame(forest, hero.CurrentField);
                    CheckLink(forest, square, caves, square, PlaceID.pid_HoleDown);
                    CheckLink(caves, square, forest, square, PlaceID.pid_HoleUp);
                }
            }
        }

        private static ExtPoint Stand(Player hero, NWField from, NWField to = null)
        {
            for (int x = 8; x < from.Width - 1; x++) {
                const int y = 10;
                if (from.FindCreature(x, y) != null || from.FindGate(x, y) != null ||
                    (to != null && to.FindGate(x, y) != null)) continue;
                from.GetTile(x, y).Background = PlaceID.pid_Floor;
                from.GetTile(x, y).Foreground = PlaceID.pid_Undefined;
                hero.TransferTo(from.Layer.EntryID, from.Coords.X, from.Coords.Y, x, y, StaticData.MapArea, true, true);
                Assert.AreSame(from, hero.CurrentField);
                Assert.AreEqual(new ExtPoint(x, y), hero.Location);
                return hero.Location;
            }
            throw new InvalidOperationException("No free shaft site");
        }

        private static void Open(NWGameSpace game, NWField from, NWField to, bool up)
        {
            var hero = game.Player;
            var square = Stand(hero, from, to);
            var target = to.GetTile(square.X, square.Y);
            target.Background = PlaceID.pid_CaveFloor;
            target.Foreground = PlaceID.pid_Undefined;
            var wand = hero.FindItem("Wand_Tunneling");
            int charges = wand.Bonus;
            Aim(game, wand, up ? Directions.DtZenith : Directions.DtNadir);
            Assert.AreEqual(charges - 1, wand.Bonus);
            Assert.AreSame(from, hero.CurrentField);
            Assert.AreEqual(square, hero.Location);
            CheckLink(from, square, to, square, up ? PlaceID.pid_HoleUp : PlaceID.pid_HoleDown);
            CheckLink(to, square, from, square, up ? PlaceID.pid_HoleDown : PlaceID.pid_HoleUp);
        }

        [Test]
        public void Tunneling_MapsBothDirectionsIncludingTempleAndCrypt()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var wand = TestWorld.SpawnItem(game.Player, "Wand_Tunneling", 1, true);
                    wand.Bonus = 6;
                    int surface = GlobalVars.Layer_Midgard, first = GlobalVars.Layer_Svartalfheim1;
                    int second = GlobalVars.Layer_Svartalfheim2, third = GlobalVars.Layer_Svartalfheim3;
                    Open(game, game.GetField(surface, 3, 4), game.GetField(first, 0, 0), false);
                    Open(game, game.GetField(first, 2, 2), game.GetField(surface, 5, 6), true);
                    Open(game, game.GetField(first, 0, 1), game.GetField(second, 0, 1), false);
                    Open(game, game.GetField(second, 1, 1), game.GetField(first, 1, 1), true);
                    Open(game, game.GetField(second, 1, 2), game.GetField(third, 1, 2), false);
                    Open(game, game.GetField(third, 0, 0), game.GetField(second, 0, 0), true);
                    Assert.AreEqual(0, wand.Bonus);
                }
            }
        }

        [Test]
        public void Tunneling_BoundariesAndProtectedEndpointsAreFreeToRefuse()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var wand = TestWorld.SpawnItem(hero, "Wand_Tunneling", 1, true);
                wand.Bonus = 3;
                foreach (var field in new[] {
                    game.GetField(GlobalVars.Layer_Midgard, 2, 4),
                    game.GetField(GlobalVars.Layer_Midgard, 1, 6),
                    game.GetField(GlobalVars.Layer_Asgard, 0, 0),
                    game.GetField(GlobalVars.Layer_Asgard, 1, 0),
                    game.GetField(GlobalVars.Layer_GodsFortress, 0, 0),
                    game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2)
                }) {
                    Stand(hero, field);
                    Refuse(game, wand, Directions.DtZenith);
                    Refuse(game, wand, Directions.DtNadir);
                }
                Stand(hero, game.GetField(GlobalVars.Layer_Svartalfheim2, 2, 2));
                Refuse(game, wand, Directions.DtNadir);
                Stand(hero, game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 1));
                Refuse(game, wand, Directions.DtNadir);
                var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                var caves = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                var p = Stand(hero, forest, caves);
                Refuse(game, wand, Directions.DtZenith);
                var other = caves.GetTile(p.X, p.Y);
                other.Background = PlaceID.pid_Floor;
                foreach (ushort kind in new ushort[] { PlaceID.pid_StairsUp, PlaceID.pid_Vortex,
                        PlaceID.pid_GStairsUp, PlaceID.pid_Well, PlaceID.pid_PitTrap }) {
                    other.Foreground = kind;
                    Refuse(game, wand, Directions.DtNadir);
                    Assert.AreEqual(kind, other.ForeBase);
                    Assert.IsNull(caves.FindGate(p.X, p.Y));
                    other.Foreground = PlaceID.pid_Undefined;
                    forest.GetTile(p.X, p.Y).Foreground = kind;
                    Refuse(game, wand, Directions.DtNadir);
                    forest.GetTile(p.X, p.Y).Foreground = PlaceID.pid_Undefined;
                }
                other.Background = PlaceID.pid_Space;
                Refuse(game, wand, Directions.DtNadir);

                // A broken hole below is reserved for its own surviving return.
                var deeper = game.GetField(GlobalVars.Layer_Svartalfheim2, 1, 0);
                other.Background = PlaceID.pid_CaveFloor;
                caves.AddGate(PlaceID.pid_HoleDown, p.X, p.Y, deeper.Layer.EntryID, deeper.Coords, p);
                deeper.AddGate(PlaceID.pid_HoleUp, p.X, p.Y, caves.Layer.EntryID, caves.Coords, p);
                other.Foreground = PlaceID.pid_Undefined;
                Refuse(game, wand, Directions.DtNadir);
                CheckLink(deeper, p, caves, p, PlaceID.pid_HoleUp);
                Assert.AreEqual(PlaceID.pid_Undefined, other.ForeBase);
            }
        }

        [Test]
        public void Tunneling_PlanarRayAndEmptyWandKeepNormalCosts()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var wand = TestWorld.SpawnItem(hero, "Wand_Tunneling", 1, true);
                wand.Bonus = 1;
                var wall = hero.CurrentField.GetTile(hero.PosX - 1, hero.PosY);
                wall.Foreground = PlaceID.pid_CaveWall;
                Aim(game, wand, Directions.DtWest);
                Assert.AreEqual(PlaceID.pid_Undefined, wall.ForeBase);
                Assert.AreEqual(0, wand.Bonus);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, wand.UID);
                Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
                Assert.IsNull(hero.FindItem("Wand_Tunneling"));
            }
        }

        [Test]
        public void Tunneling_ReopensOnlyTheMissingEndAndPreservesTheReturn()
        {
            using (new SeededEngine(58)) {
                var p = Descend();
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var caves = hero.CurrentField;
                    var back = forest.FindGate(p.X, p.Y);
                    int count = caves.Features.Count;
                    Aim(game, hero.FindItem("PickAxe"), Directions.DtPlace);
                    var wand = hero.FindItem("Wand_Tunneling");
                    // Digging onward would strand the still-active forest end.
                    var below = game.GetField(GlobalVars.Layer_Svartalfheim2, 1, 0);
                    below.GetTile(p.X, p.Y).Background = PlaceID.pid_CaveFloor;
                    below.GetTile(p.X, p.Y).Foreground = PlaceID.pid_Undefined;
                    Refuse(game, wand, Directions.DtNadir);
                    var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    Assert.IsTrue(hero.PutInBag(bag, wand));
                    Aim(game, wand, Directions.DtZenith);
                    Assert.AreEqual(1, wand.Bonus);
                    Assert.AreSame(bag, wand.Owner);
                    Assert.AreSame(caves, hero.CurrentField);
                    Assert.AreEqual(count, caves.Features.Count);
                    Assert.AreSame(back, forest.FindGate(p.X, p.Y));
                    CheckLink(caves, p, forest, p, PlaceID.pid_HoleUp);
                    CheckLink(forest, p, caves, p, PlaceID.pid_HoleDown);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var bag = hero.FindItem("RedBag");
                    Assert.IsTrue(hero.TakeFromBag(bag, (Item)bag.Contents[0]));
                    hero.SetAbility(AbilityID.Ab_Levitation, 1);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
                    Assert.AreEqual(p, hero.Location);
                    CheckParty(hero, 1);
                }
            }
        }

        [Test]
        public void Tunneling_RockNeedsAnOpenLandingAndKeepsTheOriginalReturnStair()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (new SeededEngine(58))
            using (var game = TravelTests.Load()) {
                RemoveStair(game);
                var hero = game.Player;
                var wand = hero.FindItem("Wand_Tunneling");
                var forest = hero.CurrentField;
                var p = hero.Location;
                var old = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2);
                var oldEnd = forest.FindGate(p.X, p.Y).TargetPos;
                var caves = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                var rock = caves.GetTile(p.X, p.Y);
                Console.WriteLine("Unmodified cave tile {0}/{1}", rock.BackBase, rock.ForeBase);
                int bg = rock.Background, fg = rock.Foreground;
                hero.DropItem(wand);
                Aim(game, wand, Directions.DtNadir);
                Assert.AreSame(forest, wand.Owner);
                var end = forest.FindGate(p.X, p.Y).TargetPos;
                Assert.AreNotEqual(p, end);
                Assert.AreEqual(bg, rock.Background);
                Assert.AreEqual(fg, rock.Foreground);
                CheckLink(forest, p, caves, end, PlaceID.pid_HoleDown);
                CheckLink(caves, end, forest, p, PlaceID.pid_HoleUp);
                CheckLink(old, oldEnd, forest, p, PlaceID.pid_StairsUp);
                hero.PickupItem(wand);
                Aim(game, hero.FindItem("PickAxe"), Directions.DtPlace);
                ((NWTile)caves.GetTile(end.X, end.Y)).FogID = PlaceID.pid_Fog;
                Refuse(game, wand, Directions.DtNadir);
                CheckLink(caves, end, forest, p, PlaceID.pid_HoleUp);
                var sealedField = game.GetField(GlobalVars.Layer_Svartalfheim2, 0, 1);
                Stand(hero, game.GetField(GlobalVars.Layer_Svartalfheim1, 0, 1), sealedField);
                sealedField.FillBackground(PlaceID.pid_Rock);
                int count = sealedField.Features.Count;
                Refuse(game, wand, Directions.DtNadir);
                Assert.AreEqual(count, sealedField.Features.Count);
            }
        }

        [Test]
        public void IceDragon_CanFlyBackThroughTempleHoleWithoutRope()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var upper = game.GetField(GlobalVars.Layer_Svartalfheim2, 1, 2);
                    var lower = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                    Gate hole = null;
                    for (int i = 0; i < upper.Features.Count; i++) {
                        var gate = upper.Features[i] as Gate;
                        if (gate != null && gate.CLSID == PlaceID.pid_HoleDown) hole = gate;
                    }
                    Assert.IsNotNull(hole);
                    var wand = TestWorld.SpawnItem(hero, "Wand_Restoration", 1, true);
                    wand.Bonus = 3;
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, wand.UID);
                    var potion = TestWorld.SpawnItem(hero, "Potion_Transformation", 1, true);
                    potion.State = ItemState.is_Normal;
                    using (new SeededEngine(2)) QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
                    Assert.AreEqual("IceDragon", hero.Entry.Sign);
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Levitation));
                    Assert.IsTrue(hero.HasMovement(Movements.mkFly));
                    Assert.IsNull(hero.FindItem("LazlulRope"));
                    hero.TransferTo(upper.Layer.EntryID, 1, 2, hole.PosX, hole.PosY, StaticData.MapArea, true, false);
                    int turn = hero.Turn;
                    game.RequestVerticalMove(Directions.DtNadir, (q, yes) => Assert.Fail(q));
                    game.ProcessGameStep();
                    Assert.AreSame(lower, hero.CurrentField);
                    Assert.AreEqual(hole.TargetPos, hero.Location);
                    game.RequestVerticalMove(Directions.DtZenith, (q, yes) => Assert.Fail(q));
                    game.ProcessGameStep();
                    Assert.AreSame(upper, hero.CurrentField);
                    Assert.AreEqual(hole.Location, hero.Location);
                    Assert.AreEqual(turn + 2, hero.Turn);
                    Console.WriteLine("Native Temple flying return {0} to {1} and back", hole.Location, hole.TargetPos);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void FloodedShaft_RequiresRoomForDisembarkingGuard()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var square = StageShaft(game);
                    var upper = hero.CurrentField;
                    int x = square.X, y = square.Y;
                    var caves = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                    for (int tx = x - 5; tx <= x + 5; tx++)
                    for (int ty = 0; ty <= y + 5; ty++) {
                        if (tx == x && ty == y) continue;
                        caves.GetTile(tx, ty).Foreground = PlaceID.pid_Tree;
                    }
                    var ship = TestWorld.SpawnItem(hero, "Skidbladnir", 1, true);
                    Assert.IsNull(upper.FindCreature(x - 1, y));
                    upper.GetTile(x - 1, y).Foreground = PlaceID.pid_Undefined;
                    upper.GetTile(x - 1, y).Background = PlaceID.pid_Floor;
                    hero.TransferTo(upper.Layer.EntryID, 4, 4, x - 1, y, StaticData.MapArea, true, false);
                    upper.GetTile(x, y).Background = PlaceID.pid_Water;
                    Aim(game, ship, Directions.DtEast);
                    Assert.IsTrue(hero.Sail);
                    Assert.AreEqual(square, hero.Location);
                    Assert.AreEqual(1, ship.Contents.Count);
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
                    var guard = ((LeaderBrain)hero.Brain).Members[1];
                    Assert.AreSame(upper, hero.CurrentField);
                    Assert.IsTrue(hero.Sail);
                    Assert.AreSame(guard, ship.Contents[0]);
                    game.ProcessGameStep();
                    caves.GetTile(x + 1, y).Background = PlaceID.pid_Floor;
                    caves.GetTile(x + 1, y).Foreground = PlaceID.pid_Undefined;
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
                    Assert.AreSame(caves, hero.CurrentField);
                    Assert.IsFalse(hero.Sail);
                    Assert.AreEqual(0, ship.Contents.Count);
                    Assert.AreSame(guard, caves.FindCreature(x + 1, y));
                    game.ProcessGameStep();
                    CheckParty(hero);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    CheckParty(game.Player);
                    Assert.IsFalse(game.Player.Sail);
                    Assert.AreEqual(0, game.Player.FindItem("Skidbladnir").Contents.Count);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static ExtPoint StageShaft(NWGameSpace game)
        {
            RemoveStair(game);
            PrepareLanding(game);
            MakeHole(game, PlaceID.pid_HoleDown);
            return game.Player.Location;
        }

        [Test]
        public void Descent_WarnsBeforeCommittingUnlessAbleToClimb()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var square = StageShaft(game);
                    var rope = TestWorld.SpawnItem(hero, "LazlulRope", 1, true);
                    var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    Assert.IsTrue(hero.PutInBag(bag, rope));
                    int turn = hero.Turn;
                    // Dismiss the warning once, then confirm a second request.
                    Action accept = null;
                    Action<string, Action> prompt = (question, yes) => {
                        StringAssert.Contains("cannot climb back", question);
                        accept = yes;
                    };
                    for (int i = 0; i < 2; i++) {
                        accept = null;
                        game.RequestVerticalMove(Directions.DtNadir, prompt);
                        game.ProcessGameStep();
                        Assert.IsNotNull(accept);
                        Assert.AreEqual(turn, hero.Turn);
                        CheckEnd(hero, square, true);
                    }
                    accept();
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    CheckEnd(hero, square, false);
                    CannotClimb(game, square);
                    Assert.IsTrue(hero.TakeFromBag(bag, rope));
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    game.RequestVerticalMove(Directions.DtNadir, (q, yes) => Assert.Fail(q));
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 4, hero.Turn);
                    Assert.AreSame(hero, rope.Owner);
                    CheckEnd(hero, square, false);
                    Assert.IsTrue(hero.PutInBag(bag, rope));
                    hero.SetAbility(AbilityID.Ab_Levitation, 1);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtZenith);
                    game.RequestVerticalMove(Directions.DtNadir, (q, yes) => Assert.Fail(q));
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 6, hero.Turn);
                    CheckEnd(hero, square, false);
                }
            }
        }

        [Test]
        public void OccupiedHole_RefusesTrapsAndSplitPartyThenLandsBesideOccupant()
        {
            using (new SeededEngine(58)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                ExtPoint square;
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    square = StageShaft(game);
                    var caves = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
                    int x = square.X, y = square.Y;
                    var resident = game.AddCreatureEx(caves.Layer.EntryID, 1, 0, x, y, game.FindDataEntry("Rat").GUID);
                    Assert.AreSame(resident, caves.FindCreature(x, y));
                    // No walkable landing for the party in the four-tile escort radius.
                    for (int i = x - 5; i <= x + 5; i++)
                    for (int j = 0; j <= y + 5; j++) {
                        if (i == x && j == y) continue;
                        var tile = caves.GetTile(i, j);
                        tile.Background = PlaceID.pid_Floor;
                        tile.Foreground = PlaceID.pid_Tree;
                    }
                    foreach (var terrain in new[] { PlaceID.pid_Tree, PlaceID.pid_TeleportTrap, PlaceID.pid_Undefined }) {
                        caves.GetTile(x - 1, y).Foreground = (ushort)terrain;
                        QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNadir);
                        Assert.AreSame(resident, caves.FindCreature(x, y));
                        CheckEnd(hero, square, true);
                    }
                    caves.GetTile(x - 1, y).Foreground = PlaceID.pid_TeleportTrap;
                    caves.GetTile(x + 1, y).Foreground = PlaceID.pid_Undefined;
                    caves.GetTile(x + 2, y).Foreground = PlaceID.pid_Undefined;
                    // Keep the occupant on the gate for the reload check.
                    hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
                    Assert.AreSame(caves, hero.CurrentField);
                    Assert.AreEqual(new ExtPoint(x + 1, y), hero.Location);
                    Assert.AreSame(resident, caves.FindCreature(x, y));
                    CheckParty(hero);
                    game.ProcessGameStep();
                    CheckParty(hero);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    CheckParty(hero);
                    Assert.AreEqual(GlobalVars.Layer_Svartalfheim1, hero.LayerID);
                    Assert.AreEqual("Rat", ((NWCreature)hero.CurrentField.FindCreature(square.X, square.Y)).Entry.Sign);
                    Assert.IsTrue(hero.CurrentField.IsTrap(square.X - 1, square.Y));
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
