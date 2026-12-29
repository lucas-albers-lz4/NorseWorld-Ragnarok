using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RecallTests
    {
        // Strategy Guide p. 30. Isolate spell execution from class and menu selection.
        [Test]
        public void SetRecall_InsufficientManaPreservesLastMarker_ScrollUsesItAfterReload()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            NWGameSpace game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            Player player = game.Player;
            player.SetSkill(SkillID.Sk_Spellcasting, 1);
            player.MPMax = 5;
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
            game.SaveGame(slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            game = HarnessBootstrap.Init(root);
            game.LoadGame(slot);
            player = game.Player;
            Assert.AreEqual(x - 1, player.PosX);
            var saved = (RecallPos)player.Memory.Find("RecallPos");
            Assert.IsNotNull(saved);
            Assert.AreEqual(player.LayerID, saved.Layer);
            Assert.AreEqual(player.Field, saved.Field);
            Assert.AreEqual(x, saved.Pos.X);
            Assert.AreEqual(y, saved.Pos.Y);
            Item scroll = TestWorld.SpawnItem(player, "Scroll_Recall", 1, true);
            Assert.IsNotNull(scroll);
            scroll.State = ItemState.is_Normal;
            player.UseItem(scroll, null);
            Assert.AreEqual(-1, player.Items.IndexOf(scroll));
            Assert.AreEqual(x, player.PosX);
            Assert.AreEqual(y, player.PosY);
            Assert.AreEqual(0, player.MPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
