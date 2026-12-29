using System;
using System.IO;
using System.Xml;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Universe;

namespace NWR.Tests.Integration.Scenarios
{
    /// <summary>
    /// Oldman DemonBane dialog scripts (#59) — conditions/actions from ru_dlg_oldman.xml via Jint.
    /// </summary>
    public static class DialogScenarios
    {
        // The English SDL route makes the last choice twice from a common checkpoint.
        public static void PrepareTempleVisit(string repoRoot)
        {
            if (Directory.Exists(Path.Combine(repoRoot, "save"))) {
                throw new InvalidOperationException("Prepare the visit only in a fresh play session");
            }
            const int slot = SaveLoadScenarios.TestSlot;
            var game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", slot);
            game.LoadGame(slot);
            var hero = game.Player;
            var agnar = game.FindCreature(GlobalVars.cid_Agnar);
            var field = agnar.CurrentField;
            // Stand northeast of the original captive so the same tile is clickable.
            int x = agnar.PosX + 1, y = agnar.PosY - 1;
            if (field.FindCreature(x, y) != null || !hero.CanMove(field, x, y)) {
                throw new InvalidOperationException("Expected a free tile beside Agnar");
            }
            hero.TransferTo(agnar.LayerID, field.Coords.X, field.Coords.Y, x, y, StaticData.MapArea, true, false);
            if (!game.FindCreature(GlobalVars.cid_Ketill).SacrificeVictim() ||
                !game.FindCreature(GlobalVars.cid_Haddingr).SacrificeVictim() ||
                field.Items.FindByCLSID(GlobalVars.iid_Gungnir) != null) {
                throw new InvalidOperationException("Expected two sacrifices and no spear");
            }
            game.SaveGame(slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        public static void VerifyTempleChoices(string repoRoot)
        {
            foreach (int slot in new[] { 9, 7 }) {
                var game = HarnessBootstrap.Init(repoRoot);
                game.LoadGame(slot);
                var field = game.Player.CurrentField;
                var vidur = game.FindCreature(GlobalVars.cid_Vidur);
                var spear = (Item)field.Items.FindByCLSID(GlobalVars.iid_Gungnir);
                var agnar = game.FindCreature(GlobalVars.cid_Agnar);
                if (game.Player.State != CreatureState.Alive || field.LandID != GlobalVars.Land_Temple) {
                    throw new InvalidOperationException("Expected a living hero in the temple in slot " + slot);
                }
                if (slot == 9) {
                    if (agnar != null || vidur == null || !vidur.HasItem("Gungnir") || spear != null) {
                        throw new InvalidOperationException("Expected Vidur carrying Gungnir after the release");
                    }
                } else if (game.GetVolatileState(GlobalVars.cid_Agnar) != VolatileState.Destroyed ||
                        (agnar != null && agnar.State != CreatureState.Dead) || vidur != null ||
                        spear == null || !spear.Location.Equals(game.Player.Location)) {
                    throw new InvalidOperationException("Expected Gungnir at the hero's feet after the final sacrifice");
                }
                game.Dispose();
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        public static void PrepareOldmanVisit(string repoRoot)
        {
            if (Directory.Exists(Path.Combine(repoRoot, "save"))) {
                throw new InvalidOperationException("Prepare the visit only in a fresh play session");
            }
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            NWCreature oldman = PlaceOldman(game);
            if (oldman.PosX != game.Player.PosX - 1 || oldman.PosY != game.Player.PosY) {
                throw new InvalidOperationException("Expected Oldman immediately west of the player");
            }
            ClearHostileCreatures(oldman);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static NWCreature PlaceOldman(NWGameSpace game)
        {
            NWCreature oldman = game.FindCreature(GlobalVars.cid_Oldman);
            if (oldman == null || TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Oldman) != oldman) {
                throw new InvalidOperationException("Expected the fixture's Oldman");
            }
            RequireSwords(oldman, game.Player, 1, 0);
            return oldman;
        }

        internal static XmlNode OldmanReward(string repoRoot)
        {
            var dialog = new XmlDocument();
            dialog.Load(Path.Combine(repoRoot, "languages", "ru_dlg_oldman.xml"));
            XmlNode reward = dialog.SelectSingleNode("/Dialog/Conversation/Topic/Topic[contains(Action, 'DemonBane')]");
            if (reward == null) {
                throw new InvalidOperationException("Missing Oldman DemonBane reward topic");
            }
            return reward;
        }

        public static void OldmanDemonBane(string repoRoot)
        {
            XmlNode reward = OldmanReward(repoRoot);
            string offer = RequiredText(reward.ParentNode, "Condition");
            string cleared = RequiredText(reward, "Condition");
            string transfer = RequiredText(reward, "Action");

            const int slot = SaveLoadScenarios.TestSlot;
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", slot);
            game.LoadGame(slot);
            Player player = game.Player;
            // Bring the fixture's forest NPC into dialogue range only during setup.
            NWCreature oldman = PlaceOldman(game);
            int x = oldman.PosX, y = oldman.PosY;
            if (!DialogScript.Check(oldman, player, offer)) {
                throw new InvalidOperationException("Oldman did not offer the quest");
            }
            ClearHostileCreatures(oldman);
            if (!DialogScript.Check(oldman, player, cleared)) {
                throw new InvalidOperationException("Reward unavailable after clearing the field");
            }
            if (!DialogScript.Check(oldman, player, transfer)) {
                throw new InvalidOperationException("DemonBane transfer failed");
            }
            RequireSwords(oldman, player, 0, 1);
            game.SaveGame(slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            game = HarnessBootstrap.Init(repoRoot);
            game.LoadGame(slot);
            player = game.Player;
            oldman = game.FindCreature(GlobalVars.cid_Oldman);
            if (oldman == null || oldman.State == CreatureState.Dead || oldman.CurrentField != player.CurrentField ||
                oldman.PosX != x || oldman.PosY != y) {
                throw new InvalidOperationException("Oldman missing from his saved tile");
            }
            RequireSwords(oldman, player, 0, 1);
            if (DialogScript.Check(oldman, player, offer)) {
                throw new InvalidOperationException("Quest condition still true after reward");
            }
            // Even a stale dialog link must not transfer the reward twice.
            if (DialogScript.Check(oldman, player, transfer)) {
                throw new InvalidOperationException("Repeated DemonBane transfer succeeded");
            }
            RequireSwords(oldman, player, 0, 1);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Console.WriteLine("oldman-demonbane: exactly one reward after reload and replay");
        }

        internal static string RequiredText(XmlNode topic, string element)
        {
            XmlNode node = topic[element];
            if (node == null || string.IsNullOrWhiteSpace(node.InnerText)) {
                throw new InvalidOperationException("Missing Oldman dialog " + element);
            }
            return node.InnerText;
        }

        private static int Swords(NWCreature owner)
        {
            int count = 0;
            for (int i = 0; i < owner.Items.Count; i++) {
                Item item = owner.Items[i];
                if (item.Entry.Sign == "DemonBane") {
                    count += item.Count;
                }
            }
            return count;
        }

        internal static void RequireSwords(NWCreature oldman, Player player, int npcCount, int playerCount)
        {
            int npc = Swords(oldman), pc = Swords(player);
            if (npc != npcCount || pc != playerCount) {
                throw new InvalidOperationException(string.Format(
                    "Expected DemonBane counts Oldman/player {0}/{1}, got {2}/{3}", npcCount, playerCount, npc, pc));
            }
        }

        private static void ClearHostileCreatures(NWCreature oldman)
        {
            NWField fld = oldman.CurrentField;
            if (fld == null) {
                return;
            }
            // Snapshot UIDs — Death mutates creature list
            var toKill = new System.Collections.Generic.List<NWCreature>();
            for (int i = 0; i < fld.Creatures.Count; i++) {
                NWCreature cr = fld.Creatures[i];
                if (cr == null || cr.Equals(oldman) || cr.IsPlayer) {
                    continue;
                }
                if (oldman.IsEnemy(cr)) {
                    toKill.Add(cr);
                }
            }
            for (int i = 0; i < toKill.Count; i++) {
                if (toKill[i].State != CreatureState.Dead) {
                    toKill[i].Death("dialog-scenario clear", oldman);
                }
            }
        }
    }
}
