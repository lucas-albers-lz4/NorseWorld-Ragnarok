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
            Assert.IsNotNull(boss.Items.FindByCLSID(GlobalVars.iid_Gungnir));
            Assert.IsNull(temple.Items.FindByCLSID(GlobalVars.iid_Gungnir));
            return boss;
        }

        private static NWCreature Release(NWGameSpace game, int prisonerId)
        {
            NWCreature prisoner = game.FindCreature(prisonerId);
            Assert.IsNotNull(prisoner);
            Assert.AreEqual(GlobalVars.Land_Temple, prisoner.CurrentField.LandID);
            StandBeside(game.Player, prisoner);
            var brain = (VictimBrain)prisoner.Brain;
            var root = brain.GetTopic(game.Player, 0, null, "");
            var release = brain.GetTopic(game.Player, 0, root, BaseLocale.GetStr(RS.rs_SetHimFree));
            Assert.IsNotNull(release);
            Assert.IsTrue(DialogScript.Check(prisoner, game.Player, release.Action));
            Assert.AreEqual(GlobalVars.cid_Norseman, prisoner.CLSID);
            Assert.IsTrue(prisoner.Mercenary);
            Assert.IsNull(game.FindCreature(prisonerId));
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
                var freedAt = Release(game, GlobalVars.cid_Agnar).Location;
                RequireOneVidur(game);
                game = Reload(game);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Agnar));
                var ally = (NWCreature)game.Player.CurrentField.FindCreature(freedAt.X, freedAt.Y);
                Assert.IsNotNull(ally);
                Assert.AreEqual(GlobalVars.cid_Norseman, ally.CLSID);
                Assert.IsTrue(ally.Mercenary, "Agnar should still be recruited after reload");
                NWCreature vidur = RequireOneVidur(game);
                Release(game, GlobalVars.cid_Haddingr);
                Assert.AreSame(vidur, RequireOneVidur(game));
                Release(game, GlobalVars.cid_Ketill);
                Assert.AreSame(vidur, RequireOneVidur(game));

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
                int direction = Directions.GetDirByCoords(player.PosX, player.PosY, vidur.PosX, vidur.PosY);
                for (int i = 0; i < 40 && vidur.State != CreatureState.Dead; i++) {
                    Assert.AreSame(vidur, temple.FindCreature(player.PosX + Directions.Data[direction].DX,
                        player.PosY + Directions.Data[direction].DY));
                    game.DoPlayerAction(CreatureAction.caAttackMelee, direction);
                    game.ProcessGameStep();
                }
                Assert.AreEqual(CreatureState.Dead, vidur.State);
                Assert.AreEqual(CreatureState.Alive, player.State);
                Assert.AreSame(spear, temple.Items.FindByCLSID(id));
                game.DoPlayerAction(CreatureAction.caMove, direction);
                game.ProcessGameStep();
                Assert.AreEqual(spear.Location, player.Location);
                game.DoPlayerAction(CreatureAction.caItemPickup, spear.UID);
                game.ProcessGameStep();
                Assert.AreSame(spear, player.Items.FindByCLSID(id));
                Assert.IsNull(temple.Items.FindByCLSID(id));

                game = Reload(game);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Odin));
                spear = (Item)game.Player.Items.FindByCLSID(id);
                NWCreature odin = game.FindCreature(GlobalVars.cid_Odin);
                Assert.IsNotNull(odin);
                StandBeside(game.Player, odin);
                TestWorld.RunTurns(game, 1);
                Assert.AreEqual(CreatureState.Alive, game.Player.State);
                Assert.AreSame(spear, odin.Items.FindByCLSID(id));
                Assert.AreSame(odin, spear.Owner);
                Assert.IsNull(game.Player.Items.FindByCLSID(id));
                game = Reload(game);
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(id, GlobalVars.cid_Odin));
            }
        }
    }
}
