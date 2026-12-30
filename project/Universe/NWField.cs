/*
 *  "NorseWorld: Ragnarok", a roguelike game for PCs.
 *  Copyright (C) 2002-2008, 2014 by Serg V. Zhdanovskih.
 *
 *  This file is part of "NorseWorld: Ragnarok".
 *
 *  This program is free software: you can redistribute it and/or modify
 *  it under the terms of the GNU General Public License as published by
 *  the Free Software Foundation, either version 3 of the License, or
 *  (at your option) any later version.
 *
 *  This program is distributed in the hope that it will be useful,
 *  but WITHOUT ANY WARRANTY; without even the implied warranty of
 *  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 *  GNU General Public License for more details.
 *
 *  You should have received a copy of the GNU General Public License
 *  along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.IO;
using BSLib;
using NWR.Creatures;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using ZRLib.Core;
using ZRLib.Core.Brain;
using ZRLib.Map;

namespace NWR.Universe
{
    public sealed class NWField : CustomMap
    {
        // Wasteland States
        private const int WS_ERUPTION = 0;
        private const int WS_FINISH = 1;
        private const int WS_VULCAN_NOT_EXISTS = 2;

        // other
        public static readonly ushort[] Muspel_bgTiles;
        public static readonly ushort[] Muspel_fgTiles;

        private readonly ExtPoint fCoords;
        private readonly CreaturesList fCreatures;
        private readonly EffectsList fEffects;
        private readonly EmitterList fEmitters;
        private readonly FieldEntry fEntry;
        private readonly ItemsList fItems;
        private readonly LandEntry fLandEntry;
        private readonly NWGameSpace fSpace;
        private readonly NWLayer fLayer;

        public readonly int EntryID;
        public readonly int LandID;
        public readonly List<int> ValidCreatures;
        public bool Visited;

        public NWField(NWGameSpace space, NWLayer layer, ExtPoint coords)
            : base(StaticData.FieldWidth, StaticData.FieldHeight)
        {
            fSpace = space;
            fLayer = layer;
            fCoords = coords;

            fCreatures = new CreaturesList(this, true);
            fItems = new ItemsList(this, true);
            fEffects = new EffectsList(this, true);
            fEmitters = new EmitterList();
            ValidCreatures = new List<int>();

            if (Layer != null) {
                LayerEntry layerEntry = (LayerEntry)GlobalVars.nwrDB.GetEntry(Layer.EntryID);
                fEntry = layerEntry.GetFieldEntry(fCoords.X, fCoords.Y);

                EntryID = fEntry.GUID;

                fLandEntry = (LandEntry)GlobalVars.nwrDB.FindEntryBySign(fEntry.LandSign);
                LandID = fLandEntry.GUID;

                PrepareCreatures();
            } else {
                fEntry = null;
                EntryID = -1;
                fLandEntry = null;
                LandID = -1;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                fEmitters.Dispose();
                fEffects.Dispose();
                fItems.Dispose();
                fCreatures.Dispose();
                //this.ValidCreatures = null;
            }
            base.Dispose(disposing);
        }

        protected override BaseTile CreateTile()
        {
            return new NWTile();
        }

        public override BaseTile GetTile(int x, int y)
        {
            BaseTile result = base.GetTile(x, y);

            if (result == null) {
                int fx = fCoords.X;
                int fy = fCoords.Y;
                int px = x;
                int py = y;

                if (x < 0 || x >= StaticData.FieldWidth) {
                    px = Math.Abs(Math.Abs(x) - StaticData.FieldWidth);
                }
                if (y < 0 || y >= StaticData.FieldHeight) {
                    py = Math.Abs(Math.Abs(y) - StaticData.FieldHeight);
                }
                if (x < 0) {
                    fx--;
                }
                if (x >= StaticData.FieldWidth) {
                    fx++;
                }
                if (y < 0) {
                    fy--;
                }
                if (y >= StaticData.FieldHeight) {
                    fy++;
                }

                NWLayer layer = Layer;

                if (layer != null) {
                    NWField fld = layer.GetField(fx, fy);
                    if (fld != null) {
                        result = fld.GetTile(px, py);
                    }
                }
            }

            return result;
        }

        public NWGameSpace Space
        {
            get {
                return fSpace;
            }
        }

        public NWLayer Layer
        {
            get {
                return fLayer;
            }
        }

        public ExtPoint Coords
        {
            get {
                return fCoords;
            }
        }

        public ExtPoint GetLayerTileCoords(int tx, int ty)
        {
            return new ExtPoint(fCoords.X * StaticData.FieldWidth + tx, fCoords.Y * StaticData.FieldHeight + ty);
        }

        public ExtPoint GetLayerTileCoords(ExtPoint pt)
        {
            return new ExtPoint(fCoords.X * StaticData.FieldWidth + pt.X, fCoords.Y * StaticData.FieldHeight + pt.Y);
        }

        public CreaturesList Creatures
        {
            get {
                return fCreatures;
            }
        }

        public EffectsList Effects
        {
            get {
                return fEffects;
            }
        }

        public EmitterList Emitters
        {
            get {
                return fEmitters;
            }
        }

        public ItemsList Items
        {
            get {
                return fItems;
            }
        }

        public LandEntry LandEntry
        {
            get {
                return fLandEntry;
            }
        }

        private void PrepareCreatures()
        {
            try {
                ValidCreatures.Clear();

                int num2 = GlobalVars.dbCreatures.Count;
                for (int i = 0; i < num2; i++) {
                    CreatureEntry crEntry = (CreatureEntry)GlobalVars.nwrDB.GetEntry(GlobalVars.dbCreatures[i]);
                    if (crEntry.IsInhabitant(fLandEntry.Sign)) {
                        ValidCreatures.Add(GlobalVars.dbCreatures[i]);
                    }
                }
            } catch (Exception ex) {
                Logger.Write("NWField.prepareCreatures(): " + ex.Message);
                throw;
            }
        }

        public string LandName
        {
            get {
                return fLandEntry.Name;
            }
        }

        public override void Normalize()
        {
            UniverseBuilder.NormalizeFieldMasks(this, false);
        }

        public void NormalizeFog()
        {
            UniverseBuilder.NormalizeFieldMasks(this, true);
        }

        private void DoTurn_prepareFogs()
        {
            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    NWTile tile = (NWTile)GetTile(x, y);
                    if (tile.FogID == PlaceID.pid_Fog) {
                        if (tile.FogAge > 0) {
                            tile.FogAge = (sbyte)(tile.FogAge - 1);
                        }
                        if (tile.FogAge == 0) {
                            tile.FogID = (ushort)PlaceID.pid_Undefined;
                        }
                    }
                }
            }

            NormalizeFog();
        }

        private void DoTurn_prepareScentTrails()
        {
            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    NWTile tile = (NWTile)GetTile(x, y);
                    if (tile.ScentAge > 0) {
                        tile.ScentAge = (byte)(tile.ScentAge - 1);
                    }
                    if (tile.ScentAge == 0) {
                        tile.ScentTrail = null;
                    }
                }
            }
        }

        public void SpreadTiles(ushort tileID, float density)
        {
            try {
                int tsz = 0;
                List<ExtPoint> bounds = new List<ExtPoint>();
                for (int y = 0; y < Height; y++) {
                    for (int x = 0; x < Width; x++) {
                        NWTile tile = (NWTile)GetTile(x, y);
                        if (tile.BackBase != tileID) {
                            int cnt = GetBackTilesCount(x, y, (short)tileID);
                            if (cnt > 0) {
                                bounds.Add(new ExtPoint(x, y));
                            }
                        } else {
                            tsz++;
                        }
                    }
                }

                int xcnt = RandomHelper.GetBoundedRnd(1, Math.Max(1, (int)Math.Round(bounds.Count * density)));
                for (int i = 1; i <= xcnt; i++) {
                    int idx = RandomHelper.GetRandom(bounds.Count);
                    ExtPoint pt = bounds[idx];
                    bounds.RemoveAt(idx);

                    ChangeTile(pt.X, pt.Y, tileID, false);
                }
                tsz += xcnt;

                // ALERT: change genBackTiles for compatibility with changeTile()
                float min = AreaRect.Square * 0.1f;
                if ((float)tsz < min) {
                    UniverseBuilder.GenBackTiles(this, (int)(min - tsz), tileID);
                }

                Normalize();
            } catch (Exception ex) {
                Logger.Write("NWField.spreadTiles(): " + ex.Message);
            }
        }

        // FIXME: change total other functions for compatibiliy with this
        private void ChangeTile(int x, int y, ushort tileID, bool fg)
        {
            BaseTile tile = GetTile(x, y);
            if (tile != null) {
                if (!fg) {
                    tile.Background = tileID;
                } else {
                    tile.Foreground = tileID;
                }

                switch (tileID) {
                    case PlaceID.pid_Lava:
                        {
                            if (tile.ForeBase == PlaceID.pid_Tree) {
                                tile.Foreground = PlaceID.pid_DeadTree;
                                GlobalVars.nwrHost.ShowText(GlobalVars.nwrHost, BaseLocale.GetStr(RS.rs_TreeBursts));
                            }

                            // ALERT: fixme, where resistances?!!
                            NWCreature cr = (NWCreature)FindCreature(x, y);
                            if (cr != null) {
                                if (cr.IsPlayer) {
                                    GlobalVars.nwrHost.ShowText(cr, BaseLocale.GetStr(RS.rs_LavaEncasesYou));
                                    cr.Death(BaseLocale.GetStr(RS.rs_EncasedInVolcanicRock), null);
                                } else {
                                    cr.Death(BaseLocale.GetStr(RS.rs_XIsConsumedByLava), null);
                                }
                            }
                            break;
                        }
                }
            }
        }

        private int DoTurn_eruptionWastelandVulcan()
        {
            int state = WS_ERUPTION;

            try {
                bool vulcan_ex = false;

                List<ExtPoint> lava_bounds = new List<ExtPoint>();

                for (int y = 0; y < Height; y++) {
                    for (int x = 0; x < Width; x++) {
                        NWTile tile = (NWTile)GetTile(x, y);
                        int cnt = GetBackTilesCount(x, y, (short)PlaceID.pid_Lava);

                        if (tile.ForeBase == PlaceID.pid_Vulcan) {
                            vulcan_ex = true;
                        }

                        if (tile.BackBase == PlaceID.pid_Grass && cnt > 0) {
                            lava_bounds.Add(new ExtPoint(x, y));
                        }
                    }
                }

                if (lava_bounds.Count == 0) {
                    state = WS_FINISH;
                }
                if (!vulcan_ex) {
                    state = WS_VULCAN_NOT_EXISTS;
                }

                if (state != WS_ERUPTION) {
                    return state;
                }

                if (lava_bounds.Count > 5) {
                    GlobalVars.nwrHost.ShowText(GlobalVars.nwrHost, BaseLocale.GetStr(RS.rs_GroundBeginsToShake));
                }

                int xcnt = RandomHelper.GetBoundedRnd(1, Math.Max(1, (int)Math.Round(lava_bounds.Count * 0.25f)));
                for (int i = 1; i <= xcnt; i++) {
                    int idx = RandomHelper.GetRandom(lava_bounds.Count);
                    ExtPoint pt = lava_bounds[idx];
                    lava_bounds.RemoveAt(idx);

                    ChangeTile(pt.X, pt.Y, PlaceID.pid_Lava, false);
                }

                Normalize();
            } catch (Exception ex) {
                Logger.Write("NWField.doTurn_eruptionWastelandVulcan(): " + ex.Message);
            }

            return state;
        }

        private void ProcessVariants()
        {
            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    NWTile tile = (NWTile)GetTile(x, y);
                    if (tile.ForeBase == PlaceID.pid_Mountain) {
                        tile.Foreground = GetVarTile(PlaceID.pid_Mountain);
                    }
                }
            }
        }

        public void AddSeveralTraps(ushort[] kinds, int f)
        {
            int cnt;
            if (f > 0) {
                cnt = f;
            } else {
                cnt = RandomHelper.GetBoundedRnd(3, -4 * f);
            }

            int fx = fCoords.X;
            int fy = fCoords.Y;

            for (int i = 1; i <= cnt; i++) {
                while (true) {
                    int y = RandomHelper.GetBoundedRnd(0, Height - 1);
                    int x = RandomHelper.GetBoundedRnd(0, Width - 1);
                    NWTile tile = (NWTile)GetTile(x, y);

                    bool ready = (FindBuilding(x, y) == null && tile.ForeBase == PlaceID.pid_Undefined);
                    if (ready) {
                        ushort trapKind;
                        do {
                            trapKind = RandomHelper.GetRandomItem(kinds);
                            bool crt = (trapKind == PlaceID.pid_CrushRoofTrap);

                            int lx = (fx * StaticData.FieldWidth) + x;
                            int ly = (fy * StaticData.FieldHeight) + y;

                            bool hasDunRoom = crt && (FindDungeonRoom(x, y) != null || Layer.FindDungeonRoom(lx, ly) != null);
                            ready = (!crt || (crt & hasDunRoom));
                        } while (!ready);

                        AddTrap(x, y, trapKind, false);
                        break;
                    }
                }
            }
        }

        public void AddTrap(int aX, int aY, ushort trapTileID, bool discovered)
        {
            NWTile tile = (NWTile)GetTile(aX, aY);
            tile.Foreground = trapTileID;
            tile.Trap_Discovered = discovered;
        }

        public override bool IsBlockLOS(int x, int y)
        {
            bool result;

            NWTile tile = (NWTile)GetTile(x, y);
            if (tile == null) {
                result = true;
            } else {
                int bg = tile.BackBase;
                int fg = tile.ForeBase;

                result = ((StaticData.dbPlaces[bg].Signs.Contains(PlaceFlags.psBlockLOS)) || (fg != PlaceID.pid_Undefined && (StaticData.dbPlaces[fg].Signs.Contains(PlaceFlags.psBlockLOS))));
            }

            return result;
        }

        public override bool IsBarrier(int x, int y)
        {
            bool result = true;
            NWTile p = (NWTile)GetTile(x, y);
            if (p != null) {
                int bg = (p.BackBase);
                int fg = (p.ForeBase);

                result = ((StaticData.dbPlaces[bg].Signs.Contains(PlaceFlags.psBarrier)) || (fg != PlaceID.pid_Undefined && (StaticData.dbPlaces[fg].Signs.Contains(PlaceFlags.psBarrier))));
            }
            return result;
        }

        public void Close(bool needFG)
        {
            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    NWTile tile = (NWTile)GetTile(x, y);
                    if (needFG && tile.ForeBase != PlaceID.pid_Undefined) {
                        // dummy
                    } else {
                        tile.ExcludeState(BaseTile.TS_VISITED);
                    }
                }
            }
        }

        public override CreatureEntity FindCreature(int aX, int aY)
        {
            NWTile tile = (NWTile)GetTile(aX, aY);

            CreatureEntity result;

            if (tile != null) {
                result = tile.CreaturePtr;
            } else {
                result = null;
            }

            return result;
        }

        public void SetAmbient()
        {
            SoundEngine.Reverb reverb = SoundEngine.Reverb.Forest;

            if (LandID == GlobalVars.Land_Vanaheim || LandID == GlobalVars.Land_Wasteland || LandID == GlobalVars.Land_Alfheim || LandID == GlobalVars.Land_Crossroads || LandID == GlobalVars.Land_Niflheim || LandID == GlobalVars.Land_Ocean) {
                reverb = SoundEngine.Reverb.Plain;
            }
            if (LandID == GlobalVars.Land_Village || LandID == GlobalVars.Land_Forest) {
                reverb = SoundEngine.Reverb.Forest;
            }
            if (LandID == GlobalVars.Land_MimerRealm || LandID == GlobalVars.Land_Muspelheim || LandID == GlobalVars.Land_Jotenheim) {
                reverb = SoundEngine.Reverb.Mountains;
            }
            if (LandID == GlobalVars.Land_MimerWell) {
                reverb = SoundEngine.Reverb.Underwater;
            }
            if (LandID == GlobalVars.Land_GreatCaves || LandID == GlobalVars.Land_Nidavellir) {
                reverb = SoundEngine.Reverb.Cave;
            }
            if (LandID == GlobalVars.Land_Caves || LandID == GlobalVars.Land_DeepCaves || LandID == GlobalVars.Land_GrynrHalls || LandID == GlobalVars.Land_Temple || LandID == GlobalVars.Land_Armory || LandID == GlobalVars.Land_Bazaar || LandID == GlobalVars.Land_Crypt) {
                reverb = SoundEngine.Reverb.Dungeon;
            }
            if (LandID == GlobalVars.Land_GodsFortress) {
                reverb = SoundEngine.Reverb.Room;
            }
            /*if (this.LandID == GlobalVars.Land_Valhalla || this.LandID == GlobalVars.Land_Vigrid) {
                reverb = SoundEngine.Reverb.Arena;
            }*/
            if (LandID == GlobalVars.Land_Valhalla) {
                reverb = SoundEngine.Reverb.CHall;
            }
            if (LandID == GlobalVars.Land_Vigrid) {
                reverb = SoundEngine.Reverb.Quarry;
            }

            GlobalVars.nwrHost.SoundsReverb = reverb;
        }

        public void DoTurn()
        {
            try {
                fEmitters.UpdateEmitters(1);
                fEffects.Execute();

                DoTurn_prepareFogs();
                DoTurn_prepareScentTrails();

                if (LandID == GlobalVars.Land_Wasteland) {
                    DoTurn_eruptionWastelandVulcan();
                }

                if (LandID == GlobalVars.Land_Muspelheim) {
                    UniverseBuilder.Regen_Muspelheim(this);
                }

                Player player = Space.Player;
                if (LandID == GlobalVars.Land_Village && AuxUtils.Chance(10) && FindBuilding(player.PosX, player.PosY) == null) {
                    int num = Features.Count;
                    for (int i = 0; i < num; i++) {
                        GameEntity entry = Features[i];
                        if (entry is Building) {
                            ((Building)entry).Refresh();
                        }
                    }
                }
            } catch (Exception ex) {
                Logger.Write("NWField.doTurn(): " + ex.Message);
            }
        }

        public Building FindBuilding(int aX, int aY)
        {
            int num = Features.Count;
            for (int i = 0; i < num; i++) {
                GameEntity feat = Features[i];
                if (feat is Building && ((Building)feat).Area.Contains(aX, aY)) {
                    return ((Building)feat);
                }
            }
            return null;
        }

        public DungeonRoom FindDungeonRoom(int aX, int aY)
        {
            int num = Features.Count;
            for (int i = 0; i < num; i++) {
                object feat = Features[i];
                if (feat is DungeonRoom) {
                    DungeonRoom dr = ((DungeonRoom)feat);
                    if (dr.InArea(aX, aY)) {
                        return dr;
                    }
                }
            }

            return null;
        }

        public Village FindVillage()
        {
            int num = Features.Count;
            for (int i = 0; i < num; i++) {
                object feat = Features[i];
                if (feat is Village) {
                    return ((Village)feat);
                }
            }

            return null;
        }

        public string GetPlaceName(int x, int y)
        {
            string result = "";

            NWTile tile = (NWTile)base.GetTile(x, y);
            if (tile != null && !tile.EmptyStates) {
                int bg = tile.BackBase;
                int fg = tile.ForeBase;

                if (bg != PlaceID.pid_Undefined) {
                    result = BaseLocale.GetStr(StaticData.dbPlaces[bg].NameRS);
                    if (bg == PlaceID.pid_Liquid) {
                        result = result + " (" + GlobalVars.nwrDB.GetEntry(tile.Lake_LiquidID).Name + ")";
                    }
                }

                if (fg != PlaceID.pid_Undefined) {
                    if (IsTrap(x, y) && tile.Trap_Discovered) {
                        result = result + ", " + BaseLocale.GetStr(StaticData.dbPlaces[fg].NameRS);
                    } else {
                        Gate gate = FindGate(x, y);
                        if (gate != null) {
                            result = result + ", " + gate.Name;
                        } else {
                            result = result + ", " + BaseLocale.GetStr(StaticData.dbPlaces[fg].NameRS);
                        }
                    }
                }
            }
            return result;
        }

        public override Movements GetTileMovements(ushort tileID)
        {
            int pd = AuxUtils.GetShortLo(tileID);
            return StaticData.dbPlaces[pd].Moves;
        }

        private void Prepare(int defPlace)
        {
            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    BaseTile tile = base.GetTile(x, y);
                    tile.Background = (ushort)defPlace;
                    tile.Foreground = (ushort)PlaceID.pid_Undefined;
                    tile.BackgroundExt = (ushort)PlaceID.pid_Undefined;
                    tile.ForegroundExt = (ushort)PlaceID.pid_Undefined;
                }
            }
        }

        public void InitField()
        {
            try {
                NWLayer layer = Layer;
                if (fEntry != null && fEntry.Source == FieldSource.fsTemplate) {
                    LoadFromEntry(fEntry);
                    ProcessVariants();
                } else {
                    if (LandID == GlobalVars.Land_Armory || LandID == GlobalVars.Land_GrynrHalls) {
                        UniverseBuilder.Build_Dungeon(this, AreaRect);
                    } else {
                        if (layer.EntryID != GlobalVars.Layer_Svartalfheim1 && layer.EntryID != GlobalVars.Layer_Svartalfheim2 && layer.EntryID != GlobalVars.Layer_Svartalfheim3) {
                            Prepare(PlaceID.pid_Grass);
                        }
                    }
                }

                int defTS = 0;
                if (LandID == GlobalVars.Land_Bifrost || LandID == GlobalVars.Land_Crossroads) {
                    defTS = BaseTile.TS_VISITED;
                }

                for (int y = 0; y < StaticData.FieldHeight; y++) {
                    for (int x = 0; x < StaticData.FieldWidth; x++) {
                        NWTile tile = (NWTile)GetTile(x, y);
                        tile.BackgroundExt = 0;
                        tile.ForegroundExt = 0;
                        tile.ScentAge = 0;
                        tile.ScentTrail = null;
                        tile.AddStates(defTS);
                    }
                }

                if (fLandEntry.Flags.Contains(LandFlags.lsHasForest)) {
                    UniverseBuilder.Build_Forest(this);
                }
                if (fLandEntry.Flags.Contains(LandFlags.lsHasMountain)) {
                    UniverseBuilder.Gen_RarelyMountains(this);
                }
                if (fLandEntry.Flags.Contains(LandFlags.lsHasItems)) {
                    UniverseBuilder.Gen_Items(this, -1);
                }
                if (fLandEntry.Flags.Contains(LandFlags.lsIsCave)) {
                    UniverseBuilder.Gen_CaveObjects(this);
                }

                if (LandID == GlobalVars.Land_Ocean) {
                    Prepare(PlaceID.pid_Water);
                }

                if (LandID == GlobalVars.Land_Vanaheim) {
                    UniverseBuilder.Build_Vanaheim(this);
                }
                if (LandID == GlobalVars.Land_Alfheim) {
                    UniverseBuilder.Build_Alfheim(this);
                }
                if (LandID == GlobalVars.Land_Wasteland) {
                    UniverseBuilder.Build_Wasteland(this);
                }
                if (LandID == GlobalVars.Land_Crossroads) {
                    UniverseBuilder.Build_Crossroads(this);
                }
                if (LandID == GlobalVars.Land_Village) {
                    UniverseBuilder.Build_Village(this);
                }
                if (LandID == GlobalVars.Land_MimerRealm) {
                    UniverseBuilder.Build_MimerRealm(this);
                }
                if (LandID == GlobalVars.Land_MimerWell) {
                    UniverseBuilder.Build_MimerWell(this);
                }
                if (LandID == GlobalVars.Land_GrynrHalls) {
                    UniverseBuilder.Build_GrynrHalls(this);
                }
                if (LandID == GlobalVars.Land_Bazaar) {
                    UniverseBuilder.Build_Bazaar(this);
                }
                if (LandID == GlobalVars.Land_Temple) {
                    UniverseBuilder.Build_VidurTemple(this);
                }
                if (LandID == GlobalVars.Land_GodsFortress) {
                    UniverseBuilder.Build_GodsFortress(this);
                }
                if (LandID == GlobalVars.Land_Valhalla) {
                    UniverseBuilder.Build_Valhalla(this);
                }
                if (LandID == GlobalVars.Land_Muspelheim) {
                    UniverseBuilder.Build_Muspelheim(this);
                }

                if (LandID == GlobalVars.Land_Ocean) {
                    UniverseBuilder.Build_Ocean(this);
                } else {
                    UniverseBuilder.Gen_Creatures(this, -1);
                    UniverseBuilder.Gen_Traps(this, -2);
                }
            } catch (Exception ex) {
                Logger.Write("NWField.InitField(" + DebugSign + "): " + ex.Message);
            }
        }

        public bool Dark
        {
            get {
                return fLandEntry.Flags.HasIntersect(LandFlags.lsIsDungeon, LandFlags.lsIsCave);
            }
        }

        public void AddGate(ushort tileID, int posX, int posY, int targetLayer, ExtPoint targetField, ExtPoint targetPos)
        {
            NWTile tile = (NWTile)GetTile(posX, posY);
            tile.Foreground = tileID;

            // Terraforming can replace a destroyed stair on this square.
            // Update the exit together with the visible terrain.
            Gate gate = FindGate(posX, posY);
            if (gate == null) {
                gate = new Gate(fSpace, this);
                Features.Add(gate);
            }
            gate.CLSID = tileID;
            gate.SetPos(posX, posY);
            gate.TargetLayer = targetLayer;
            gate.TargetField = targetField.Clone();
            gate.TargetPos = targetPos.Clone();
        }

        // Follow the geography of Terraforming, never a destroyed stair's
        // destination. Some original stairways connect non-aligned fields.
        private NWField ShaftField(bool up)
        {
            int layer = Layer.EntryID;
            int x = Coords.X, y = Coords.Y;
            if (layer == GlobalVars.Layer_Midgard) {
                if (up || x < 3 || x > 5 || y < 4 || y > 6) return null;
                return Space.GetField(GlobalVars.Layer_Svartalfheim1, x - 3, y - 4);
            }
            if (layer == GlobalVars.Layer_Svartalfheim1) {
                return up ? Space.GetField(GlobalVars.Layer_Midgard, x + 3, y + 4)
                          : Space.GetField(GlobalVars.Layer_Svartalfheim2, x, y);
            }
            if (layer == GlobalVars.Layer_Svartalfheim2) {
                return Space.GetField(up ? GlobalVars.Layer_Svartalfheim1 : GlobalVars.Layer_Svartalfheim3, x, y);
            }
            if (layer == GlobalVars.Layer_Svartalfheim3 && up) {
                return Space.GetField(GlobalVars.Layer_Svartalfheim2, x, y);
            }
            return null;
        }

        private bool ClearShaftSite(int x, int y, int expected = PlaceID.pid_Undefined)
        {
            var tile = (NWTile)GetTile(x, y);
            if (tile.ForeBase != expected || tile.CoveredGrynrPit || tile.FogID == PlaceID.pid_Fog) return false;
            // Erasing a stair or hole leaves a reusable gate record. A
            // hidden portal or scripted entrance must never be repurposed.
            var gate = FindGate(x, y);
            if (gate != null && gate.CLSID != PlaceID.pid_StairsDown && gate.CLSID != PlaceID.pid_StairsUp &&
                gate.CLSID != PlaceID.pid_HoleDown && gate.CLSID != PlaceID.pid_HoleUp) return false;
            int ground = tile.BackBase;
            return ground == PlaceID.pid_Grass || ground == PlaceID.pid_Ground ||
                ground == PlaceID.pid_Floor || ground == PlaceID.pid_CaveFloor ||
                ground == PlaceID.pid_DungeonFloor || ground == PlaceID.pid_RnFloor;
        }

        private bool FindShaftEnd(int x, int y, out ExtPoint end, ExtPoint? reserved)
        {
            end = new ExtPoint(x, y);
            if (ClearShaftSite(x, y)) return !reserved.HasValue || reserved.Value.Equals(end);

            // As with Terraforming, solid rock may require an offset exit.
            // Never redirect around an existing entrance, trap or quest tile.
            var tile = GetTile(x, y);
            if (tile.ForeBase != PlaceID.pid_CaveWall && tile.ForeBase != PlaceID.pid_DungeonWall &&
                !(tile.ForeBase == PlaceID.pid_Undefined && tile.BackBase == PlaceID.pid_Rock)) return false;
            if (reserved.HasValue) {
                end = reserved.Value;
                return IsValid(end.X, end.Y) && ClearShaftSite(end.X, end.Y) && FindGate(end.X, end.Y) == null;
            }
            int best = int.MaxValue;
            for (int tx = 0; tx < Width; tx++) {
                for (int ty = 0; ty < Height; ty++) {
                    int distance = (tx - x) * (tx - x) + (ty - y) * (ty - y);
                    if (distance >= best || !ClearShaftSite(tx, ty) ||
                        FindGate(tx, ty) != null || FindCreature(tx, ty) != null) continue;
                    best = distance;
                    end = new ExtPoint(tx, ty);
                }
            }
            return best != int.MaxValue;
        }

        // A destroyed hole can still have an active return gate, including
        // an offset one. Reserve its square until the same passage is repaired.
        private Gate SurvivingReturn(int x, int y)
        {
            var gate = FindGate(x, y);
            if (gate == null || (gate.CLSID != PlaceID.pid_HoleDown && gate.CLSID != PlaceID.pid_HoleUp)) return null;
            var other = Space.GetField(gate.TargetLayer, gate.TargetField.X, gate.TargetField.Y);
            var pos = gate.TargetPos;
            if (other == null || !other.IsValid(pos.X, pos.Y)) return null;
            var back = other.FindGate(pos.X, pos.Y);
            int inverse = gate.CLSID == PlaceID.pid_HoleUp ? PlaceID.pid_HoleDown : PlaceID.pid_HoleUp;
            if (back == null || back.CLSID != inverse || other.GetTile(pos.X, pos.Y).ForeBase != inverse ||
                back.TargetLayer != Layer.EntryID || !back.TargetField.Equals(Coords) ||
                !back.TargetPos.Equals(x, y)) return null;
            return back;
        }

        // A pick job reserves its intended landing, including an offset
        // through rock. A later occupant must not redirect unfinished work.
        internal sealed class Shaft
        {
            internal readonly NWField From, To;
            internal readonly ExtPoint Start, End;
            internal readonly bool Up;
            private readonly bool repair;
            private readonly byte ground, landing, wall, rock;

            internal Shaft(NWField from, ExtPoint start, bool up, NWField to, ExtPoint end, bool repair)
            {
                From = from;
                Start = start;
                Up = up;
                To = to;
                End = end;
                this.repair = repair;
                ground = from.GetTile(start.X, start.Y).BackBase;
                landing = to.GetTile(end.X, end.Y).BackBase;
                var opposite = to.GetTile(start.X, start.Y);
                wall = opposite.ForeBase;
                rock = opposite.BackBase;
            }

            internal bool Valid()
            {
                var opposite = To.GetTile(Start.X, Start.Y);
                return From.GetTile(Start.X, Start.Y).BackBase == ground &&
                    To.GetTile(End.X, End.Y).BackBase == landing &&
                    opposite.ForeBase == wall && opposite.BackBase == rock &&
                    From.PlanShaft(Start, Up, End, out var other, out _, out bool restore) &&
                    other == To && restore == repair;
            }

            internal void Open()
            {
                ushort kind = (ushort)(Up ? PlaceID.pid_HoleUp : PlaceID.pid_HoleDown);
                ushort inverse = (ushort)(Up ? PlaceID.pid_HoleDown : PlaceID.pid_HoleUp);
                From.AddGate(kind, Start.X, Start.Y, To.Layer.EntryID, To.Coords, End);
                if (!repair) To.AddGate(inverse, End.X, End.Y, From.Layer.EntryID, From.Coords, Start);
            }
        }

        private bool PlanShaft(ExtPoint start, bool up, ExtPoint? reserved, out NWField other,
            out ExtPoint end, out bool repair)
        {
            int x = start.X, y = start.Y;
            other = ShaftField(up);
            end = start;
            repair = false;
            if (LandID == GlobalVars.Land_Bazaar || !IsValid(x, y) || !ClearShaftSite(x, y)) return false;
            if (other == null || other.LandID == GlobalVars.Land_Bazaar || !other.IsValid(x, y)) return false;

            var back = SurvivingReturn(x, y);
            if (back != null) {
                int inverse = up ? PlaceID.pid_HoleDown : PlaceID.pid_HoleUp;
                end = back.Location;
                repair = true;
                return back.Owner == other && back.CLSID == inverse &&
                    (!reserved.HasValue || reserved.Value.Equals(end)) &&
                    other.ClearShaftSite(end.X, end.Y, inverse);
            }

            if (!other.FindShaftEnd(x, y, out end, reserved) || other.SurvivingReturn(end.X, end.Y) != null)
                return false;
            return true;
        }

        internal Shaft PlanShaft(ExtPoint start, bool up, ExtPoint? reserved = null)
        {
            return PlanShaft(start, up, reserved, out var other, out var end, out bool repair)
                ? new Shaft(this, start, up, other, end, repair) : null;
        }

        internal bool TryOpenShaft(int x, int y, bool up)
        {
            var shaft = PlanShaft(new ExtPoint(x, y), up);
            if (shaft == null) return false;
            shaft.Open();
            return true;
        }

        public Gate FindGate(int tx, int ty)
        {
            var features = Features;
            // Older saves appended replacements in creation order.
            for (int i = features.Count - 1; i >= 0; i--) {
                GameEntity feat = features[i];
                if (feat is Gate) {
                    Gate gate = (Gate)feat;
                    if (gate.Location.Equals(tx, ty)) {
                        return gate;
                    }
                }
            }
            return null;
        }

        public bool IsTrap(int tx, int ty)
        {
            bool result = false;
            NWTile tile = (NWTile)GetTile(tx, ty);
            int fg = tile.ForeBase;
            if (fg != PlaceID.pid_Undefined) {
                result = ((StaticData.dbPlaces[fg].Signs.Contains(PlaceFlags.psIsTrap)));
            }
            return result;
        }

        public override LocatedEntity FindItem(int aX, int aY)
        {
            return fItems.SearchItemByPos(aX, aY);
        }

        public void DropItem(NWCreature creature, Item item, int tx, int ty)
        {
            item.Owner = this;
            item.SetPos(tx, ty);
            fItems.Add(item, false);
        }

        public void PickupItem(NWCreature creature, Item item)
        {
            fItems.Extract(item);
        }

        public void RepackItems()
        {
            try {
                int num = fItems.Count;
                if (num < 2) {
                    return;
                }

                for (int i = 0; i < fItems.Count; i++) {
                    Item it1 = fItems[i];

                    for (int k = fItems.Count - 1; k >= i + 1; k--) {
                        Item it2 = fItems[k];
                        if (it1.PosX == it2.PosX && it1.PosY == it2.PosY && it1.Assign(it2)) {
                            fItems.Delete(k);
                        }
                    }
                }
            } catch (Exception ex) {
                Logger.Write("NWField.repackItems(): " + ex.Message);
            }
        }

        public void LoadFromEntry(FieldEntry entry)
        {
            for (int yy = 0; yy < StaticData.FieldHeight; yy++) {
                for (int xx = 0; xx < StaticData.FieldWidth; xx++) {
                    NWTile tile = (NWTile)GetTile(xx, yy);

                    FieldEntry.FDTile fdTile = entry.Data.Tiles[yy, xx];

                    tile.Background = fdTile.BackGround;
                    tile.BackgroundExt = (ushort)PlaceID.pid_Undefined;

                    tile.Foreground = fdTile.ForeGround;
                    tile.ForegroundExt = (ushort)PlaceID.pid_Undefined;

                    tile.CreaturePtr = null;

                    tile.FogID = (ushort)PlaceID.pid_Undefined;
                    tile.FogExtID = (ushort)PlaceID.pid_Undefined;
                    tile.FogAge = 0;
                }
            }
        }

        public void Clear()
        {
            try {
                fEffects.Clear();
                Features.Clear();
                fCreatures.Clear();
                fItems.Clear();

                Visited = false;
            } catch (Exception ex) {
                Logger.Write("NWField.clear(" + DebugSign + "): " + ex.Message);
                throw;
            }
        }

        public void LoadFromStream(BinaryReader stream, FileVersion version)
        {
            try {
                for (int y = 0; y < StaticData.FieldHeight; y++) {
                    for (int x = 0; x < StaticData.FieldWidth; x++) {
                        NWTile tile = (NWTile)GetTile(x, y);
                        tile.LoadFromStream(stream, version);
                    }
                }

                fCreatures.LoadFromStream(stream, version);
                fItems.LoadFromStream(stream, version);

                int num3 = fItems.Count;
                for (int i = 0; i < num3; i++) {
                    fItems[i].Owner = this;
                }

                Features.LoadFromStream(stream, version);

                Visited = StreamUtils.ReadBoolean(stream);
                if (version.Revision >= NWGameSpace.DungeonRevision)
                    DungeonRoom.LoadRooms(stream, this, fSpace, version);
            } catch (Exception ex) {
                Logger.Write("NWField.loadFromStream(): " + ex.Message, ex);
                throw;
            }
        }

        public void SaveToStream(BinaryWriter stream, FileVersion version)
        {
            try {
                for (int y = 0; y < StaticData.FieldHeight; y++) {
                    for (int x = 0; x < StaticData.FieldWidth; x++) {
                        NWTile tile = (NWTile)GetTile(x, y);
                        tile.SaveToStream(stream, version);
                    }
                }

                fCreatures.SaveToStream(stream, version);
                fItems.SaveToStream(stream, version);
                Features.SaveToStream(stream, version);

                StreamUtils.WriteBoolean(stream, Visited);
                if (version.Revision >= NWGameSpace.DungeonRevision)
                    DungeonRoom.SaveRooms(stream, this, fEffects, version);
            } catch (Exception ex) {
                Logger.Write("NWField.saveToStream(): " + ex.Message, ex);
                throw;
            }
        }

        public void Research(bool onlyForeground, int tileStates)
        {
            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    NWTile tile = (NWTile)GetTile(x, y);

                    if (onlyForeground) {
                        if (tile.ForeBase != PlaceID.pid_Undefined) {
                            tile.AddStates(tileStates);
                        }
                    } else {
                        tile.AddStates(tileStates);
                    }
                }
            }
        }

        public bool CanSink(int x, int y)
        {
            NWTile tile = (NWTile)GetTile(x, y);
            int bg = tile.BackBase;
            return bg == PlaceID.pid_Water || bg == PlaceID.pid_Quicksand;
        }

        public override ushort TranslateTile(TileType defTile)
        {
            return UniverseBuilder.TranslateTile(defTile);
        }

        public static ushort GetBuildPlaceKind(int x, int y, ExtRect r, bool isRuins)
        {
            ushort res = PlaceID.pid_Undefined;

            if (x == r.Left && y == r.Top) {
                res = PlaceID.pid_WallNW;
            } else {
                if (x == r.Right && y == r.Top) {
                    res = PlaceID.pid_WallNE;
                } else {
                    if (x == r.Left && y == r.Bottom) {
                        res = PlaceID.pid_WallSW;
                    } else {
                        if (x == r.Right && y == r.Bottom) {
                            res = PlaceID.pid_WallSE;
                        } else {
                            if (x > r.Left && x < r.Right && y == r.Top) {
                                res = PlaceID.pid_WallN;
                            } else {
                                if (x > r.Left && x < r.Right && y == r.Bottom) {
                                    res = PlaceID.pid_WallS;
                                } else {
                                    if (y > r.Top && y < r.Bottom && x == r.Left) {
                                        res = PlaceID.pid_WallW;
                                    } else {
                                        if (y > r.Top && y < r.Bottom && x == r.Right) {
                                            res = PlaceID.pid_WallE;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (isRuins) {
                switch (res) {
                    case PlaceID.pid_WallNW:
                        res = PlaceID.pid_RnWallNW;
                        break;
                    case PlaceID.pid_WallNE:
                        res = PlaceID.pid_RnWallNE;
                        break;
                    case PlaceID.pid_WallSW:
                        res = PlaceID.pid_RnWallSW;
                        break;
                    case PlaceID.pid_WallSE:
                        res = PlaceID.pid_RnWallSE;
                        break;
                    case PlaceID.pid_WallN:
                        res = PlaceID.pid_RnWallN;
                        break;
                    case PlaceID.pid_WallS:
                        res = PlaceID.pid_RnWallS;
                        break;
                    case PlaceID.pid_WallW:
                        res = PlaceID.pid_RnWallW;
                        break;
                    case PlaceID.pid_WallE:
                        res = PlaceID.pid_RnWallE;
                        break;
                }
            }

            return res;
        }

        public static ushort GetVarTile(int tid)
        {
            int @base = tid;
            int @var;

            if ((StaticData.dbPlaces[@base].Signs.Contains(PlaceFlags.psVarDirect)) && StaticData.dbPlaces[@base].SubsLoaded > 0) {
                @var = RandomHelper.GetBoundedRnd(0, StaticData.dbPlaces[@base].SubsLoaded);
            } else {
                @var = 0;
            }

            return BaseTile.GetVarID((byte)@base, (byte)@var);
        }

        public string DebugSign
        {
            get {
                string res = string.Format("{0:D}, {1:D}, {2:D}, {3}", EntryID, fCoords.X, fCoords.Y, fLandEntry.Sign);
                return res;
            }
        }

        public NWCreature AddCreature(int px, int py, int creatureID)
        {
            return Space.AddCreatureEx(Layer.EntryID, fCoords.X, fCoords.Y, px, py, creatureID);
        }

        public Item AddItem(int px, int py, int itemID)
        {
            return Space.AddItemEx(Layer.EntryID, fCoords.X, fCoords.Y, px, py, itemID);
        }

        public Region GetRegion(int ax, int ay)
        {
            int num = Features.Count;
            for (int i = 0; i < num; i++) {
                GameEntity entry = Features[i];
                if (entry is Region) {
                    Region region = ((Region)entry);
                    if (region.InArea(ax, ay)) {
                        return region;
                    }
                }
            }

            return null;
        }

        static NWField()
        {
            Muspel_bgTiles = new ushort[] {
                PlaceID.pid_Grass,
                PlaceID.pid_Water,
                PlaceID.pid_Quicksand,
                PlaceID.pid_Lava,
                PlaceID.pid_Mud,
                PlaceID.pid_Rubble,
                PlaceID.pid_Ground
            };

            Muspel_fgTiles = new ushort[] {
                PlaceID.pid_Undefined,
                PlaceID.pid_Tree,
                PlaceID.pid_Undefined,
                PlaceID.pid_Mountain,
                PlaceID.pid_Undefined,
                PlaceID.pid_DeadTree
            };
        }

        /// ALERT!

        public override void SetMetaTile(int x, int y, TileType tile)
        {
            BaseTile baseTile = GetTile(x, y);
            if (baseTile != null) {
                baseTile.Background = TranslateTile(tile);
            }
        }

        public override void FillMetaBorder(int x1, int y1, int x2, int y2, TileType tile)
        {
            ushort defTile = TranslateTile(tile);
            FillBorder(x1, y1, x2, y2, defTile, false);
        }

        public char GetMetaTile(int x, int y)
        {
            BaseTile baseTile = GetTile(x, y);
            if (baseTile != null) {
                return (char)baseTile.Background;
            } else {
                return ' ';
            }
        }

        // Manual movement may step into space. Only automatic hero steps
        // avoid a fatal fall. Bifrost has its own fall and landing rules.
        internal bool CanStepAutomatically(CreatureEntity creature, int x, int y)
        {
            if (!(creature is Player player)) return creature.CanMove(this, x, y);

            // Evasion at the field edge can step straight into a neighbouring land.
            if (!IsValid(x, y)) {
                var pos = new GlobalPosition(Coords.X, Coords.Y, x, y, false);
                pos.CheckPos();
                var next = Layer.GetField(pos.Fx, pos.Fy);
                return next != null && next.CanStepAutomatically(player, pos.Px, pos.Py);
            }

            if (LandID != GlobalVars.Land_Bifrost && GetTile(x, y).BackBase == PlaceID.pid_Space &&
                !player.HasMovement(Movements.mkFly)) return false;
            return player.CanMove(this, x, y);
        }

        public override float GetPathTileCost(CreatureEntity creature, int tx, int ty, BaseTile tile)
        {
            bool barrier;
            if (creature == null) {
                barrier = IsBarrier(tx, ty);
            } else {
                barrier = !CanStepAutomatically(creature, tx, ty);
                // A chase may end at an occupied tile. Other actors still block the route.
                if (!barrier && tile.PathStatus != PathSearch.tps_Finish && creature.IsSeen(tx, ty, false)) {
                    barrier = (FindCreature(tx, ty) != null);
                }
            }

            return (barrier ? PathSearch.BARRIER_COST : 1.0f);
        }
    }

}