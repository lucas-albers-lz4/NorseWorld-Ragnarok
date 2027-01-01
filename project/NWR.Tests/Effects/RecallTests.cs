using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Creatures.Brain.Goals;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RecallTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        // Use the fixture hero to isolate spell execution from class and menu selection.
        private static NWGameSpace Start()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            game.Player.SetSkill(SkillID.Sk_Spellcasting, 1);
            game.Player.MPMax = 5;
            game.Player.MPCur = 5;
            return game;
        }

        private static void Consume(Player player, string sign, ItemState state = ItemState.is_Normal)
        {
            Item item = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            player.UseItem(item, null);
            Assert.AreEqual(-1, player.Items.IndexOf(item), sign + " was not consumed");
        }

        // Characterize #91 in a village world. Waiting and drinking the
        // supplied potion both go through the normal player action loop.
        [Test]
        public void SetRecall_OneHundredWaitsLeaveManaEmpty_RestoreMagicRefillsIt()
        {
            using (new SeededEngine(47))
            using (NWGameSpace game = Start()) {
                Player player = game.Player;
                Assert.IsFalse(GlobalVars.Debug_ManaRegen);
                int start = player.Turn;
                for (int cast = 1; cast <= 5; cast++) {
                    game.DoPlayerAction(CreatureAction.caSpellUse, (int)EffectID.eid_SetRecall);
                    game.ProcessGameStep();
                    Assert.AreEqual(5 - cast, player.MPCur);
                }
                Assert.IsNotNull(player.Memory.Find("RecallPos"));
                Assert.AreEqual(start + 5, player.Turn);
                for (int waited = 1; waited <= 100; waited++) {
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(start + 5 + waited, player.Turn);
                    Assert.AreEqual(0, player.MPCur, "MP after wait " + waited);
                    Assert.AreEqual(5, player.MPMax);
                }

                Item potion = TestWorld.SpawnItem(player, "Potion_RestoreMagic", 1, true);
                Assert.IsNotNull(potion);
                potion.State = ItemState.is_Normal;
                game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
                game.ProcessGameStep();
                Assert.AreEqual(start + 106, player.Turn);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Assert.AreEqual(-1, player.Items.IndexOf(potion));
                Assert.AreEqual(5, player.MPCur);
                Assert.AreEqual(5, player.MPMax);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // Strategy Guide p. 33 distinguishes capacity from recovery. The exact
        // potion deltas and Illusory Self cost come from the C# implementation.
        [Test]
        public void RaiseThenRestoreMagic_EnablesIllusorySelfAtSixMP()
        {
            Player player = Start().Player;
            player.SetSkill(SkillID.Sk_Spellcasting, 3);
            var creatures = player.CurrentField.Creatures;
            int count = creatures.Count;
            Consume(player, "Potion_RaiseMagic");
            Assert.AreEqual(6, player.MPMax);
            Assert.AreEqual(5, player.MPCur);
            player.UseSpell(EffectID.eid_IllusorySelf, null);
            Assert.AreEqual(5, player.MPCur);
            Assert.AreEqual(count, creatures.Count);

            Consume(player, "Potion_RestoreMagic");
            Assert.AreEqual(6, player.MPMax);
            Assert.AreEqual(6, player.MPCur);
            int items = player.Items.Count;
            player.UseSpell(EffectID.eid_IllusorySelf, null);
            Assert.AreEqual(0, player.MPCur);
            Assert.AreEqual(count + 1, creatures.Count);
            NWCreature illusion = creatures[count];
            Assert.IsTrue(illusion.Illusion);
            Assert.AreEqual(player.CLSID, illusion.CLSID);
            Assert.AreEqual(0, illusion.Items.Count);
            Assert.AreEqual(items, player.Items.Count);
            var escort = illusion.Brain.FindGoalByKind(GoalKind.gk_Escort) as EscortGoal;
            Assert.IsNotNull(escort);
            Assert.AreSame(player, escort.Leader);
            Assert.IsTrue(escort.NotParty);

            var location = illusion.Location.Clone();
            using var game = player.Space;
            for (int round = 0; round < 2; round++) {
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                player = game.Player;
                illusion = (NWCreature)player.CurrentField.FindCreature(location.X, location.Y);
                Assert.IsNotNull(illusion);
                Assert.IsTrue(illusion.Illusion, "Reload turned an illusion into an ordinary creature");
                Assert.IsFalse(player.Illusion);
                Assert.AreEqual(player.CLSID, illusion.CLSID);
                Assert.AreEqual(0, illusion.Items.Count);
                escort = illusion.Brain.FindGoalByKind(GoalKind.gk_Escort) as EscortGoal;
                Assert.IsNotNull(escort);
                Assert.AreSame(player, escort.Leader);
                Assert.IsTrue(escort.NotParty);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void IllusorySelf_OnlyTheOrdinaryCloneLeavesACorpseAfterReload()
        {
            using var seed = new SeededEngine(47);
            using var game = Start();
            var hero = game.Player;
            hero.SetSkill(SkillID.Sk_Spellcasting, 3);
            hero.MPMax = 6;
            hero.MPCur = 6;
            var actors = hero.CurrentField.Creatures;
            int index = actors.Count;
            hero.UseSpell(EffectID.eid_IllusorySelf, null);
            Assert.AreEqual(index + 1, actors.Count);
            var illusion = actors[index];
            Assert.IsTrue(illusion.Illusion);
            // Match the cast image by species, name and empty inventory.
            var ordinary = hero.Clone(false);
            Assert.IsNotNull(ordinary);
            ordinary.Items.Clear();
            var imageTile = illusion.Location.Clone();
            var cloneTile = ordinary.Location.Clone();

            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            var field = hero.CurrentField;
            illusion = (NWCreature)field.FindCreature(imageTile.X, imageTile.Y);
            ordinary = (NWCreature)field.FindCreature(cloneTile.X, cloneTile.Y);
            Assert.IsNotNull(illusion);
            Assert.IsNotNull(ordinary);
            int turn = hero.Turn;
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(turn + 1, hero.Turn);
            var escort = illusion.Brain.FindGoalByKind(GoalKind.gk_Escort) as EscortGoal;
            Assert.IsNotNull(escort);
            Assert.AreSame(hero, escort.Leader);
            Assert.IsTrue(escort.NotParty);
            Assert.IsFalse(escort.Position.IsEmpty);
            Assert.LessOrEqual(Math.Abs(hero.PosX - escort.Position.X), 3);
            Assert.LessOrEqual(Math.Abs(hero.PosY - escort.Position.Y), 3);
            Assert.IsTrue(illusion.Illusion);
            Assert.IsFalse(ordinary.Illusion);
            Assert.AreEqual(ordinary.CLSID, illusion.CLSID);
            foreach (var actor in new[] { illusion, ordinary }) {
                Assert.AreEqual(CreatureState.Alive, actor.State);
                Assert.IsFalse(actor.Ghost);
                Assert.IsFalse(actor.Entry.WithoutCorpse);
                Assert.IsFalse(actor.CanSink());
                actor.ApplyDamage(actor.HPCur, DamageKind.Physical, null, "Lethal hit");
                Assert.AreEqual(CreatureState.Dead, actor.State);
            }
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(-1, field.Creatures.IndexOf(illusion));
            Assert.AreEqual(-1, field.Creatures.IndexOf(ordinary));
            int bodies = 0;
            for (int i = 0; i < field.Items.Count; i++) {
                var item = field.Items[i];
                if (item.CLSID != GlobalVars.iid_DeadBody) continue;
                Assert.AreNotSame(illusion, item.Contents[0]);
                if (item.Contents[0] == ordinary) bodies++;
            }
            Assert.AreEqual(1, bodies);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void BlessedAndCursedRaiseMagic_ChangeCapacityWithoutRefillingSpentMP()
        {
            Player player = Start().Player;
            player.UseSpell(EffectID.eid_SetRecall, null);
            Assert.AreEqual(4, player.MPCur);
            Consume(player, "Potion_RaiseMagic", ItemState.is_Blessed);
            Assert.AreEqual(7, player.MPMax);
            Assert.AreEqual(4, player.MPCur);
            Consume(player, "Potion_RaiseMagic", ItemState.is_Cursed);
            Assert.AreEqual(6, player.MPMax);
            Assert.AreEqual(4, player.MPCur);
            Consume(player, "Potion_RestoreMagic");
            Assert.AreEqual(6, player.MPCur);
            Consume(player, "Potion_RestoreMagic");
            Assert.AreEqual(6, player.MPCur);
            Assert.AreEqual(6, player.MPMax);
        }

        [Test]
        public void CursedRaiseMagic_ClampsCurrentMPAsCapacityFalls()
        {
            Player player = Start().Player;
            for (int expected = 4; expected >= 0; expected--) {
                Consume(player, "Potion_RaiseMagic", ItemState.is_Cursed);
                Assert.AreEqual(expected, player.MPMax);
                Assert.AreEqual(expected, player.MPCur);
            }
            player.UseSpell(EffectID.eid_SetRecall, null);
            Assert.IsNull(player.Memory.Find("RecallPos"));
        }

        [Test]
        public void CursedRaiseMagic_AtZeroCapacity_RestoreCannotProduceNegativeMP()
        {
            Player player = Start().Player;
            player.SetSkill(SkillID.Sk_Spellcasting, 0);
            player.MPMax = 0;
            player.MPCur = 0;
            Consume(player, "Potion_RaiseMagic", ItemState.is_Cursed);
            Assert.AreEqual(0, player.MPMax);
            Assert.AreEqual(0, player.MPCur);
            Consume(player, "Potion_RestoreMagic");
            Assert.AreEqual(0, player.MPMax);
            Assert.AreEqual(0, player.MPCur);
        }

        // Strategy Guide p. 30. Use direct travel between casts and scrolls.
        [Test]
        public void Recall_WithoutMarker_ReturnsFromAnotherLayerToVillage()
        {
            using (new SeededEngine(30)) {
                Player player = Start().Player;
                var village = player.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Village, village.LandID);
                player.TransferTo(GlobalVars.Layer_GrynrHalls, 0, 0, -1, -1, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Layer_GrynrHalls, player.LayerID);
                Assert.IsNull(player.Memory.Find("RecallPos"));
                Consume(player, "Scroll_Recall");
                Assert.AreSame(village, player.CurrentField);
                Assert.IsNull(player.Memory.Find("RecallPos"));
                Assert.AreEqual(5, player.MPCur);
            }
        }

        [Test]
        public void Recall_SecondSuccessfulCast_ReplacesVillageMarkerAcrossLayers()
        {
            using (new SeededEngine(30)) {
                Player player = Start().Player;
                var village = player.CurrentField;
                var start = player.Location;
                player.UseSpell(EffectID.eid_SetRecall, null);
                Assert.IsNotNull(player.Memory.Find("RecallPos"));
                player.TransferTo(GlobalVars.Layer_GrynrHalls, 0, 0, -1, -1, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Layer_GrynrHalls, player.LayerID);
                var marked = player.CurrentField;
                var destination = player.Location;
                player.UseSpell(EffectID.eid_SetRecall, null);
                Assert.AreEqual(3, player.MPCur);
                player.TransferTo(GlobalVars.Layer_Midgard, village.Coords.X, village.Coords.Y,
                    start.X, start.Y, StaticData.MapArea, true, false);
                Assert.AreSame(village, player.CurrentField);
                Consume(player, "Scroll_Recall");
                Assert.AreSame(marked, player.CurrentField);
                Assert.AreEqual(destination, player.Location);
                Assert.AreEqual(3, player.MPCur);
            }
        }

        [Test]
        public void SetRecall_InJotenheim_ReportsOnlyTheSuccessfulCast()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            var field = game.GetRndFieldByLands(GlobalVars.Land_Jotenheim);
            Assert.IsNotNull(field);
            player.TransferTo(field.Layer.EntryID, field.Coords.X, field.Coords.Y, -1, -1,
                StaticData.MapArea, true, false);
            Assert.AreSame(field, player.CurrentField);
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            player.UseSpell(EffectID.eid_SetRecall, null);
            var marker = (RecallPos)player.Memory.Find("RecallPos");
            Assert.IsNotNull(marker);
            Assert.AreEqual(player.LayerID, marker.Layer);
            Assert.AreEqual(player.Field, marker.Field);
            Assert.AreEqual(player.Location, marker.Pos);
            Assert.AreEqual(4, player.MPCur);
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_YouveMakeAPointOfReturn));
            CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_SpellFails));
        }

        [Test]
        public void Recall_InBazaar_KillsReaderDespiteValidMarker()
        {
            using (new SeededEngine(30)) {
                Player player = Start().Player;
                player.UseSpell(EffectID.eid_SetRecall, null);
                Assert.IsNotNull(player.Memory.Find("RecallPos"));
                player.TransferTo(GlobalVars.Layer_Svartalfheim3, 2, 2, -1, -1, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Field_Bazaar, player.CurrentField.EntryID);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Consume(player, "Scroll_Recall");
                Assert.AreEqual(CreatureState.Dead, player.State);
            }
        }

        [Test]
        public void SetRecall_InsufficientManaPreservesLastMarker_ScrollUsesItAfterReload()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            player.MPCur = 1;
            Assert.IsNull(player.Memory.Find("RecallPos"));
            int x = player.PosX, y = player.PosY;
            player.UseSpell(EffectID.eid_SetRecall, null);
            Assert.AreEqual(0, player.MPCur);
            var marker = (RecallPos)player.Memory.Find("RecallPos");
            Assert.IsNotNull(marker);
            Assert.AreEqual(x, marker.Pos.X);
            Assert.AreEqual(y, marker.Pos.Y);

            player.MoveTo(x - 1, y);
            Assert.AreEqual(x - 1, player.PosX);
            player.UseSpell(EffectID.eid_SetRecall, null);
            Assert.AreEqual(0, player.MPCur);
            Assert.AreSame(marker, player.Memory.Find("RecallPos"));
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            player = game.Player;
            Assert.AreEqual(x - 1, player.PosX);
            var saved = (RecallPos)player.Memory.Find("RecallPos");
            Assert.IsNotNull(saved);
            Assert.AreEqual(player.LayerID, saved.Layer);
            Assert.AreEqual(player.Field, saved.Field);
            Assert.AreEqual(x, saved.Pos.X);
            Assert.AreEqual(y, saved.Pos.Y);
            Consume(player, "Scroll_Recall");
            Assert.AreEqual(x, player.PosX);
            Assert.AreEqual(y, player.PosY);
            Assert.AreEqual(0, player.MPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
