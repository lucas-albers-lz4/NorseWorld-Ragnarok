using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class MimerWellTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        // The guide's Gjall route (p. 58) starts by diving into Mimer's well.
        private static NWGameSpace AtWell(out Gate entrance)
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            var realm = game.GetField(GlobalVars.Layer_Midgard, 5, 2);
            entrance = null;
            for (int i = 0; i < realm.Features.Count; i++) {
                var gate = realm.Features[i] as Gate;
                if (gate != null && gate.TargetLayer == GlobalVars.Layer_MimerWell) {
                    entrance = gate;
                    break;
                }
            }
            Assert.IsNotNull(entrance);
            Assert.AreEqual(PlaceID.pid_Well, entrance.CLSID);
            game.Player.SetAbility(AbilityID.Ab_Swimming, 1);
            game.Player.TransferTo(GlobalVars.Layer_Midgard, 5, 2, entrance.PosX, entrance.PosY,
                StaticData.MapArea, true, false);
            game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Layer_MimerWell, game.Player.LayerID);
            return game;
        }

        [Test]
        public void DiveDoesNotReplaceAspenthOnHisTile()
        {
            Gate entrance;
            var game = AtWell(out entrance);
            var player = game.Player;
            var well = player.CurrentField;
            var aspenth = game.FindCreature(GlobalVars.cid_Aspenth);
            Assert.IsNotNull(aspenth);
            Assert.AreEqual(entrance.TargetPos, aspenth.Location);
            Assert.AreNotEqual(aspenth.Location, player.Location);
            Assert.AreSame(aspenth, well.FindCreature(aspenth.PosX, aspenth.PosY));
            Assert.AreSame(player, well.FindCreature(player.PosX, player.PosY));
            Assert.IsTrue(player.CanMove(well, player.PosX, player.PosY));
        }

        [Test]
        public void SurfaceAfterReloadReturnsToActualWell()
        {
            Gate entrance;
            var game = AtWell(out entrance);
            var origin = entrance.Location;
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            Assert.AreEqual(GlobalVars.Layer_MimerWell, game.Player.LayerID);
            game.DoPlayerAction(CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 5, 2), game.Player.CurrentField);
            Assert.AreEqual(origin, game.Player.Location);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
