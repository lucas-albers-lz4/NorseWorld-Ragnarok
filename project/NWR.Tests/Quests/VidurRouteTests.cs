using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class VidurRouteTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Vidur));
            return game;
        }

        private static void StandBeside(Player player, NWCreature target)
        {
            NWField field = target.CurrentField;
            var pos = field.GetNearestPlace(target.PosX, target.PosY, 1, true, player.Movements);
            Assert.IsFalse(pos.IsEmpty, target.Name);
            player.TransferTo(target.LayerID, field.Coords.X, field.Coords.Y, pos.X, pos.Y,
                StaticData.MapArea, true, false);
            Assert.AreSame(field, player.CurrentField);
        }

        private static NWGameSpace Reload(NWGameSpace game)
        {
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
        }

        private static NWCreature RequireOneVidur(NWGameSpace game)
        {
            NWField temple = game.Player.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Temple, temple.LandID);
            NWCreature boss = null;
            for (int i = 0; i < temple.Creatures.Count; i++) {
                NWCreature creature = temple.Creatures[i];
                if (creature.CLSID == GlobalVars.cid_Vidur) {
                    Assert.IsNull(boss, "a later release created another Vidur");
                    boss = creature;
                }
            }
            Assert.IsNotNull(boss);
            Assert.AreEqual(CreatureState.Alive, boss.State);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(boss, "Gungnir"));
            Assert.IsNull(temple.Items.FindByCLSID(GlobalVars.iid_Gungnir));
            return boss;
        }

        private static NWCreature Release(NWGameSpace game, int prisonerId, bool walk = false)
        {
            NWCreature prisoner = game.FindCreature(prisonerId);
            Assert.IsNotNull(prisoner);
            Assert.AreEqual(GlobalVars.Land_Temple, prisoner.CurrentField.LandID);
            if (walk)
                FieldPlay.Approach(game, prisoner, 150, allowOccupied: true);
            else
                StandBeside(game.Player, prisoner);
            int turn = game.Player.Turn;
            Console.WriteLine("Reached {0} on turn {1}", prisoner.Entry.Sign, turn);
            var brain = (VictimBrain)prisoner.Brain;
            var root = brain.GetTopic(game.Player, 0, null, "");
            var release = brain.GetTopic(game.Player, 0, root, BaseLocale.GetStr(RS.rs_SetHimFree));
            Assert.IsNotNull(release);
            Assert.IsTrue(DialogScript.Check(prisoner, game.Player, release.Action));
            Assert.AreEqual(GlobalVars.cid_Norseman, prisoner.CLSID);
            Assert.IsTrue(prisoner.Mercenary);
            Assert.IsNull(game.FindCreature(prisonerId));
            Assert.AreEqual(turn, game.Player.Turn);
            return prisoner;
        }

        [Test]
        public void FreedPrisonerCannotBeReleasedOrSacrificedAgain()
        {
            NWGameSpace game = Start();
            NWCreature freed = Release(game, GlobalVars.cid_Agnar);
            Assert.IsFalse(DialogScript.Check(freed, game.Player, "NPC.freeVictim();"));
            Assert.IsFalse(DialogScript.Check(freed, game.Player, "NPC.sacrificeVictim();"));
            Assert.AreEqual(CreatureState.Alive, freed.State);
            Assert.IsTrue(freed.Mercenary);
        }

        // Guide p. 57, release branch. The fork summons Vidur on the first
        // release. Later decisions must not create another boss or a free spear.
        [Test]
        public void ReleaseAllThree_OneVidurDropsGungnir_DeliverToOdin()
        {
            using (new SeededEngine(57)) {
                NWGameSpace game = Start();
                game = FreeAgnarAndReload(game, walk: false);
                NWCreature vidur = RequireOneVidur(game);
                Release(game, GlobalVars.cid_Haddingr);
                Assert.AreSame(vidur, RequireOneVidur(game));
                Release(game, GlobalVars.cid_Ketill);
                Assert.AreSame(vidur, RequireOneVidur(game));

                DefeatAndLoot(game, vidur);
                DeliverOnce(Reload(game));
            }
        }

        private static NWGameSpace FreeAgnarAndReload(NWGameSpace game, bool walk)
        {
            var freedAt = Release(game, GlobalVars.cid_Agnar, walk).Location;
            RequireOneVidur(game);
            game = Reload(game);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Agnar));
            var ally = (NWCreature)game.Player.CurrentField.FindCreature(freedAt.X, freedAt.Y);
            Assert.IsNotNull(ally);
            Assert.AreEqual(GlobalVars.cid_Norseman, ally.CLSID);
            Assert.IsTrue(ally.Mercenary, "Agnar should still be recruited after reload");
            return game;
        }

        private static void DefeatAndLoot(NWGameSpace game, NWCreature vidur)
        {
            AssertSpearQuest(game, QuestItemState.None);
            int id = GlobalVars.iid_Gungnir;
            Item spear = (Item)vidur.Items.FindByCLSID(id);
            Player player = game.Player;
            NWField temple = player.CurrentField;
            // Stage a protected hero capable of piercing Vidur's high armor.
            player.Strength = 80;
            player.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 60, "");
            player.RemoveItem(player.PrimaryWeapon);
            Item sword = TestWorld.SpawnItem(player, "Runesword", 1, true);
            Assert.IsNotNull(sword);
            player.WearItem(sword);
            Assert.AreSame(sword, player.PrimaryWeapon);
            StandBeside(player, vidur);
            for (int i = 0; i < 40 && vidur.State != CreatureState.Dead; i++) {
                FieldPlay.Approach(game, vidur, 30, allowOccupied: true);
                int direction = Directions.GetDirByCoords(player.PosX, player.PosY, vidur.PosX, vidur.PosY);
                Assert.AreSame(vidur, temple.FindCreature(player.PosX + Directions.Data[direction].DX,
                    player.PosY + Directions.Data[direction].DY));
                QuestAcquisitionTests.Act(game, CreatureAction.caAttackMelee, direction);
            }
            Assert.AreEqual(CreatureState.Dead, vidur.State);
            Assert.AreEqual(CreatureState.Alive, player.State);
            Assert.AreSame(spear, temple.Items.FindByCLSID(id));
            QuestAcquisitionTests.WalkTo(player, spear.PosX, spear.PosY);
            Assert.AreEqual(spear.Location, player.Location);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, spear.UID);
            Assert.AreSame(spear, player.Items.FindByCLSID(id));
            Assert.IsNull(temple.Items.FindByCLSID(id));

            AssertSpearQuest(game, QuestItemState.Founded);
            Console.WriteLine("Picked up Vidur's spear on turn {0}", player.Turn);
        }

        private static void AssertSpearQuest(NWGameSpace game, QuestItemState expected)
        {
            int id = GlobalVars.iid_Gungnir;
            var quest = QuestValidationTests.RequireQuest(game, id);
            var odin = game.FindCreature(GlobalVars.cid_Odin);
            Assert.IsNotNull(odin);
            Assert.AreEqual(expected, game.CheckQuestItem(id, GlobalVars.cid_Odin));
            Assert.AreEqual(expected, quest.Stage);
            Assert.AreEqual(expected == QuestItemState.Completed, quest.IsComplete);
            Assert.AreEqual(expected == QuestItemState.Founded ? 1 : 0,
                QuestAcquisitionTests.CountItems(game.Player, "Gungnir"));
            Assert.AreEqual(expected == QuestItemState.Completed ? 1 : 0,
                QuestAcquisitionTests.CountItems(odin, "Gungnir"));
        }

        private static void DeliverOnce(NWGameSpace game)
        {
            AssertSpearQuest(game, QuestItemState.Founded);
            Assert.IsNull(game.Player.CurrentField.Items.FindByCLSID(GlobalVars.iid_Gungnir));
            var spear = game.Player.FindItem("Gungnir");
            var odin = game.FindCreature(GlobalVars.cid_Odin);
            StandBeside(game.Player, odin);
            string receipt = BaseLocale.Format(RS.rs_ItemTaked, new object[] { odin.Name, spear.Name });
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            Assert.AreEqual(1, messages.FindAll(text => text == receipt).Count, receipt);
            Assert.AreSame(spear, odin.Items.FindByCLSID(GlobalVars.iid_Gungnir));
            Assert.AreSame(odin, spear.Owner);
            AssertSpearQuest(game, QuestItemState.Completed);
            Console.WriteLine("Odin received Gungnir on turn {0}", game.Player.Turn);

            game = Reload(game);
            AssertSpearQuest(game, QuestItemState.Completed);
            messages = ((TestHost)GlobalVars.nwrHost).Messages;
            QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            CollectionAssert.DoesNotContain(messages, receipt);
            AssertSpearQuest(game, QuestItemState.Completed);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static NWGameSpace SacrificeTwo(NWGameSpace game)
        {
            SacrificeRouteTests.Resolve(game, GlobalVars.cid_Ketill, RS.rs_Ketill_DrownHim, false);
            game = Reload(game);
            Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(GlobalVars.cid_Ketill));
            SacrificeRouteTests.Resolve(game, GlobalVars.cid_Haddingr, RS.rs_Haddingr_TwistSpear, false);
            return game;
        }

        // Guide pp. 57 and 59. Vidur arrives as soon as Agnar is freed,
        // even with two unresolved captives. Never supply a quest item.
        private static void MixedChoices(bool releaseFirst)
        {
            using (new SeededEngine(57)) {
                var game = Start();
                if (!releaseFirst) {
                    StandBeside(game.Player, game.FindCreature(GlobalVars.cid_Ketill));
                    game = SacrificeTwo(game);
                    AssertSpearQuest(game, QuestItemState.None);
                }

                game = FreeAgnarAndReload(game, walk: !releaseFirst);
                DefeatAndLoot(game, RequireOneVidur(game));
                if (releaseFirst) game = SacrificeTwo(game);

                game = Reload(game);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Agnar));
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(GlobalVars.cid_Ketill));
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(GlobalVars.cid_Haddingr));
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(GlobalVars.cid_Vidur));
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Vidur));
                DeliverOnce(game);
            }
        }

        [Test]
        public void FreeAgnarThenSacrificeTwo_OnlyVidursSpearReachesOdin()
        {
            MixedChoices(true);
        }

        [Test]
        public void SacrificeTwoThenFreeAgnar_OnlyVidursSpearReachesOdin()
        {
            MixedChoices(false);
        }
    }
}
