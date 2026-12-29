using System;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration.Scenarios
{
    public static class GameplayScenarios
    {
        public static void VillageCombat(string repoRoot)
        {
            // This seed gives both combatants a hit and leaves the hero wounded at save time.
            using (new SeededEngine(7)) {
                RunVillageCombat(repoRoot);
            }
        }

        private static void RunVillageCombat(string repoRoot)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", slot);
            game.LoadGame(slot);
            Player player = game.Player;
            NWField field = player.CurrentField;
            int x = player.PosX, y = player.PosY;
            int turn = player.Turn;
            if (field.LandID != GlobalVars.Land_Village) {
                throw new InvalidOperationException("village-combat: fixture is outside the village");
            }

            game.DoPlayerAction(CreatureAction.caMove, Directions.DtWest);
            game.ProcessGameStep();
            if (player.PosX != x - 1 || player.PosY != y || player.Turn <= turn) {
                throw new InvalidOperationException("village-combat: westward step failed");
            }

            // Keep the encounter away from the friendly guardsman east of the start.
            int fx = field.Coords.X, fy = field.Coords.Y;
            int ratX = player.PosX - 1;
            NWCreature rat = game.AddCreatureEx(player.LayerID, fx, fy, ratX, y, game.FindDataEntry("Rat").GUID);
            if (rat == null || !rat.IsEnemy(player) || field.FindCreature(ratX, y) != rat) {
                throw new InvalidOperationException("village-combat: expected a hostile rat to the west");
            }
            int hp = player.HPCur;
            if (!rat.AttackTo(AttackKind.Melee, player, null, null) || player.HPCur >= hp || player.HPCur <= 0) {
                throw new InvalidOperationException("village-combat: rat ambush should wound the player");
            }
            int xp = player.Experience;
            turn = player.Turn;
            game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            game.ProcessGameStep();
            if (rat.State != CreatureState.Dead || player.Experience <= xp || player.Turn <= turn ||
                player.State == CreatureState.Dead || player.HPCur <= 0 || player.HPCur >= hp) {
                throw new InvalidOperationException("village-combat: expected wounded survivor with melee experience");
            }

            PlayerSnapshot before = PlayerSnapshot.Capture(player);
            int weapon = player.PrimaryWeapon.CLSID;
            turn = player.Turn;
            xp = player.Experience;
            game.SaveGame(slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            game = HarnessBootstrap.Init(repoRoot);
            game.LoadGame(slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok", "journalLoad(): ok");
            player = game.Player;
            before.AssertMatches(PlayerSnapshot.Capture(player), "village-combat");
            field = player.CurrentField;
            if (field.LandID != GlobalVars.Land_Village || field.Coords.X != fx || field.Coords.Y != fy ||
                player.Turn != turn || player.Experience != xp || player.PrimaryWeapon == null ||
                player.PrimaryWeapon.CLSID != weapon) {
                throw new InvalidOperationException("village-combat: lost field, turn, experience or weapon on reload");
            }
            TestWorld.RunTurns(game, 1);
            if (player.Turn <= turn || player.State == CreatureState.Dead || player.HPCur <= 0) {
                throw new InvalidOperationException("village-combat: failed to survive a turn after reloading");
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        public static void ContainerRoundtrip(string repoRoot)
        {
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "container", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            int itemsBefore = TestWorld.CountContainerItems(game.Player);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            int itemsAfter = TestWorld.CountContainerItems(game.Player);
            if (itemsBefore != itemsAfter) {
                throw new InvalidOperationException("container-roundtrip mismatch: " + itemsBefore + " vs " + itemsAfter);
            }
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok");
        }

        public static void EffectPersist(string repoRoot)
        {
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "effects", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            int effectsBefore = game.Player.Effects.Count;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            if (game.Player.Effects.Count != effectsBefore) {
                throw new InvalidOperationException("effect-persist mismatch");
            }
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok");
        }

        public static void WaitTurns(string repoRoot)
        {
            DslScenarios.WaitTurns(repoRoot);
        }

        public static void ItemUsePotion(string repoRoot)
        {
            DslScenarios.ItemUsePotion(repoRoot);
        }

        public static void TeleportTrap(string repoRoot)
        {
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);

            Player player = game.Player;
            NWField fld = player.CurrentField;
            player.SetAbility(AbilityID.Resist_Teleport, 0);

            int origX = player.PosX;
            int origY = player.PosY;
            int trapX = -1;
            int trapY = -1;

            for (int dx = -1; dx <= 1; dx++) {
                for (int dy = -1; dy <= 1; dy++) {
                    if (dx == 0 && dy == 0) {
                        continue;
                    }
                    int nx = origX + dx;
                    int ny = origY + dy;
                    if (player.CanMove(fld, nx, ny) && fld.FindCreature(nx, ny) == null) {
                        trapX = nx;
                        trapY = ny;
                        break;
                    }
                }
                if (trapX >= 0) {
                    break;
                }
            }

            if (trapX < 0) {
                throw new InvalidOperationException("teleport-trap: no adjacent walkable tile");
            }

            NWTile trapTile = (NWTile)fld.GetTile(trapX, trapY);
            trapTile.Foreground = PlaceID.pid_TeleportTrap;
            player.MoveTo(trapX, trapY);

            if (player.PosX == origX && player.PosY == origY) {
                throw new InvalidOperationException("teleport-trap: player was not relocated");
            }
        }
    }
}
