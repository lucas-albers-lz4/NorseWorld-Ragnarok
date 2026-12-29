using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Database;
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
    public class ArtifactRouteTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static void Act(NWGameSpace game, CreatureAction action, int argument)
        {
            int turn = game.Player.Turn;
            game.DoPlayerAction(action, argument);
            game.ProcessGameStep();
            Assert.AreEqual(CreatureState.Alive, game.Player.State, action.ToString());
            Assert.Greater(game.Player.Turn, turn, action.ToString());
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

        // Ragnarok Strategy Guide, printed p. 58. Stage the hero at the
        // well with late-game strength and temporary protection. Aspenth
        // and Gjall are the actual creature and item from the saved world.
        private static NWGameSpace RetrieveGjall()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            Player player = game.Player;
            int id = GlobalVars.iid_Gjall;
            NWCreature aspenth = game.FindCreature(GlobalVars.cid_Aspenth);
            Assert.IsNotNull(aspenth);
            NWField well = aspenth.CurrentField;
            Assert.AreEqual(GlobalVars.Land_MimerWell, well.LandID);
            Item horn = (Item)aspenth.Items.FindByCLSID(id);
            Assert.IsNotNull(horn);
            Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));

            player.SetAbility(AbilityID.Ab_Swimming, 100);
            player.Strength = 55;
            player.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 40, "");
            Gate entrance = game.MimerWellEntrance;
            Assert.IsNotNull(entrance);
            player.TransferTo(GlobalVars.Layer_Midgard, 5, 2,
                entrance.PosX, entrance.PosY, StaticData.MapArea, true, false);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreSame(well, player.CurrentField);
            int direction = Directions.GetDirByCoords(player.PosX, player.PosY, aspenth.PosX, aspenth.PosY);

            Item mace = player.PrimaryWeapon;
            Assert.IsNotNull(mace);
            Assert.IsFalse(mace.Entry.Flags.Contains(ItemFlags.if_MagicWeapon));
            int hp = aspenth.HPCur;
            Act(game, CreatureAction.caAttackMelee, direction);
            Assert.AreEqual(hp, aspenth.HPCur);
            CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages,
                BaseLocale.GetStr(RS.rs_ThisCreatureCanOnlyBeHitWithMagicalWeapons));

            Item sword = TestWorld.SpawnItem(player, "Runesword", 1, true);
            Assert.IsNotNull(sword);
            Assert.IsTrue(sword.Entry.Flags.Contains(ItemFlags.if_MagicWeapon));
            Act(game, CreatureAction.caItemRemove, mace.UID);
            Act(game, CreatureAction.caItemWear, sword.UID);
            Assert.AreSame(sword, player.PrimaryWeapon);
            for (int i = 0; i < 20 && aspenth.State != CreatureState.Dead; i++) {
                Assert.AreSame(aspenth, well.FindCreature(player.PosX + Directions.Data[direction].DX,
                    player.PosY + Directions.Data[direction].DY));
                Act(game, CreatureAction.caAttackMelee, direction);
            }
            Assert.AreEqual(CreatureState.Dead, aspenth.State);
            Assert.AreSame(horn, well.Items.FindByCLSID(id));
            Act(game, CreatureAction.caMove, direction);
            Assert.AreEqual(horn.PosX, player.PosX);
            Assert.AreEqual(horn.PosY, player.PosY);
            Act(game, CreatureAction.caItemPickup, horn.UID);
            Assert.AreSame(horn, player.Items.FindByCLSID(id));
            Assert.IsNull(well.Items.FindByCLSID(id));

            Assert.IsFalse(game.IsRagnarok);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
            return game;
        }

        [Test]
        public void PlayerSoundsGjall_RagnarokPersistsWithoutHandIn()
        {
            using (new SeededEngine(58)) {
                NWGameSpace game = RetrieveGjall();
                int id = GlobalVars.iid_Gjall;
                Item horn = (Item)game.Player.Items.FindByCLSID(id);
                Act(game, CreatureAction.caItemUse, horn.UID);
                Assert.IsTrue(game.IsRagnarok);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));

                game = Reload(game);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
                Assert.IsTrue(game.IsRagnarok, "the player sounded Gjall without delivering it");
            }
        }

        [Test]
        public void AspenthRequiresMagicWeapon_RetrieveGjallAndDeliverToHeimdall()
        {
            using (new SeededEngine(58)) {
                NWGameSpace game = Reload(RetrieveGjall());
                int id = GlobalVars.iid_Gjall;
                Player player = game.Player;
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
                Item horn = (Item)player.Items.FindByCLSID(id);
                Assert.IsNotNull(horn);
                Act(game, CreatureAction.caMove, Directions.DtZenith);
                Assert.AreEqual(GlobalVars.Land_MimerRealm, player.CurrentField.LandID);
                Assert.AreEqual(game.MimerWellEntrance.Location, player.Location);
                NWCreature heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
                Assert.IsNotNull(heimdall);
                NWField bridge = heimdall.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Bifrost, bridge.LandID);
                player.SetAbility(AbilityID.Resist_Heat, 100);
                player.TransferTo(heimdall.LayerID, bridge.Coords.X, bridge.Coords.Y,
                    heimdall.PosX - 1, heimdall.PosY, StaticData.MapArea, true, false);
                Assert.AreSame(bridge, player.CurrentField);
                Assert.IsFalse(game.IsRagnarok);
                Act(game, CreatureAction.caWait, 0);
                Assert.AreSame(horn, heimdall.Items.FindByCLSID(id));
                Assert.IsNull(player.Items.FindByCLSID(id));
                Assert.IsTrue(game.IsRagnarok);
                game = Reload(game);
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
                Assert.IsTrue(game.IsRagnarok, "sounding Gjall should survive a fresh reload");
            }
        }
    }
}
