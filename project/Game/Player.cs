/*
 *  "NorseWorld: Ragnarok", a roguelike game for PCs.
 *  Copyright (C) 2002-2008, 2014, 2020 by Serg V. Zhdanovskih.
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
using System.IO;
using System.Collections.Generic;
using BSLib;
using NWR.Creatures;
using NWR.Database;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game.Ghosts;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Core.Body;
using ZRLib.Map;

namespace NWR.Game
{
    public sealed class Player : NWCreature
    {
        public const int SatietyMax = 3000;

        private readonly Craft fCraft;
        private readonly Faith fFaith;
        private readonly Memory fMemory;

        private short fSatiety;
        private bool fLaunchingShip;
        private int? fSavedFacing;
        private bool fBlindAtLastView;

        public Craft Craft
        {
            get {
                return fCraft;
            }
        }

        public Faith Faith
        {
            get {
                return fFaith;
            }
        }

        public override bool IsPlayer
        {
            get {
                return true;
            }
        }

        public Memory Memory
        {
            get {
                return fMemory;
            }
        }

        public override bool Mercenary
        {
            get {
                return false;
            }
        }

        public override Movements Movements
        {
            get {
                Movements result = base.Movements;
    
                if (GlobalVars.Debug_Fly) {
                    result.Include(Movements.mkFly);
                }
                if (GlobalVars.Debug_Swim || fLaunchingShip) {
                    result.Include(Movements.mkSwim);
                }
    
                return result;
            }
        }

        public short Satiety
        {
            get {
                return fSatiety;
            }
            set {
                if (fSatiety != value) {
                    if (value > SatietyMax) {
                        fSatiety = SatietyMax;
                    } else {
                        fSatiety = value;
                    }
                }
            }
        }

        public override byte SerializeKind
        {
            get {
                return 0;
            }
        }

        public override byte Survey
        {
            get {
                DayTime dayTime = Space.DayTime;
                int bonus;
                if (dayTime < DayTime.dt_DayFH || dayTime >= DayTime.dt_Dusk) {
                    bonus = LightRadius;
                } else {
                    bonus = 0;
                }
    
                NWField fld = CurrentField;
                float f;
                if (fld != null) {
                    if (fld.Dark) {
                        f = 0.33f;
                    } else {
                        var dt = GameTime.DayTimes[(int)Space.DayTime];
                        f = dt.RadMod;
                    }
                } else {
                    f = 1f;
                }
    
                return (byte)((Math.Round(base.Survey * f)) + bonus);
            }
        }

        public string DeathReason;
        public int DivinePatron;
        public NWField HalMap;
        public int LandID;
        public sbyte Morality;


        public Player(NWGameSpace space, object owner)
            : base(space, owner)
        {
            CLSID = GlobalVars.cid_Viking;
            Name = BaseLocale.GetStr(RS.rs_Unknown);
            Sex = CreatureSex.csMale;

            fMemory = new Memory(null);
            HalMap = new NWField(null, null, ExtPoint.Empty);
            fFaith = new Faith(this);
            fCraft = new Craft(this);

            InitBrain();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                fMemory.Dispose();
            }
            base.Dispose(disposing);
        }

        private void ApplyLightEffect()
        {
            int rad = LightRadius;
            if (rad > 0) {
                CreaturesList crList = CurrentField.Creatures;
                int num = crList.Count;
                for (int i = 0; i < num; i++) {
                    NWCreature cr = crList[i];
                    if (MathHelper.Distance(Location, cr.Location) <= rad && cr.Entry.Sign.Equals("Phausq")) {
                        cr.Death(BaseLocale.GetStr(RS.rs_MonsterDestroyedByLight), null);
                    }
                }

                // TODO: message for player: \"The light burns you!\"
            }
        }

        /// <summary>
        /// Attack the enemy using chosen weapon. </summary>
        /// <param name="attackKind"> Kind of attack, internal. </param>
        /// <param name="enemy"> </param>
        /// <param name="weapon"> </param>
        /// <param name="projectile"> </param>
        /// <returns> Result of attack: true - for successful attack, false - for miss. </returns>
        public override bool AttackTo(AttackKind attackKind, NWCreature enemy, Item weapon, Item projectile)
        {
            try {
                bool result = base.AttackTo(attackKind, enemy, weapon, projectile);

                /*if (result) {
                }*/

                return result;
            } catch (Exception ex) {
                Logger.Write("Player.attackTo(): " + ex.Message);
                return false;
            }
        }

        protected override void InitBody()
        {
            base.InitBody();
        }

        protected override void InitBrain()
        {
            if (Prowling) {
                fBrain = new BeastBrain(this);
                return;
            }

            Brain = new LeaderBrain(this);
        }

        public void ClearMercenaries()
        {
            if (fBrain is LeaderBrain leader) {
                for (int i = leader.Members.Count - 1; i >= 1; i--) {
                    CreatureEntity member = leader.Members[i];
                    ((NWCreature)member).IsMercenary = false;
                }
            }
        }

        public void DiagnosisBody(StringList aList)
        {
            int eyes = 0;
            int fingers = 0;

            int num = Body.Parts.Count;
            for (int i = 0; i < num; i++) {
                Bodypart entry = Body.Parts[i];

                if (entry.Type == (int)BodypartType.bp_Eye && entry.State == Bodypart.STATE_NORMAL) {
                    eyes++;
                }

                if (entry.Type == (int)BodypartType.bp_Finger && entry.State == Bodypart.STATE_NORMAL) {
                    fingers++;
                }
            }

            if (eyes != 2) {
                aList.Add(BaseLocale.GetStr(RS.rs_Eyes) + " " + Convert.ToString(eyes));
            }

            if (fingers != 10) {
                aList.Add(BaseLocale.GetStr(RS.rs_Fingers) + " " + Convert.ToString(fingers));
            }

            if (aList.Count == 0) {
                aList.Add(BaseLocale.GetStr(RS.rs_PerfectHealth));
            }
        }

        private void PrepareHallucinations()
        {
            NWField field = CurrentField;
            HalMap = new NWField(null, field.Layer, field.Coords.Clone());

            for (int y = 0; y < StaticData.FieldHeight; y++) {
                for (int x = 0; x < StaticData.FieldWidth; x++) {
                    NWTile tile = (NWTile)field.GetTile(x, y);
                    NWTile halTile = (NWTile)HalMap.GetTile(x, y);
                    halTile.Assign(tile);

                    halTile.Background = Hallucination.GetPlaceID(tile.BackBase);
                    halTile.Foreground = Hallucination.GetPlaceID(tile.ForeBase);
                }
            }

            HalMap.Normalize();
        }

        public override void DoTurn()
        {
            try {
                if (State == CreatureState.Dead) return;
                base.DoTurn();
                if (State == CreatureState.Dead) return;
                GetItemByEquipmentKind(BodypartType.bp_Neck)?.TickQuickening(this);

                fSatiety -= 1;

                NWField map = CurrentField;
                if (Hallucinations) {
                    PrepareHallucinations();
                }

                // processing Skidbladnir
                Effect ef = Effects.FindEffectByID(EffectID.eid_Sail);
                if (ef != null) {
                    Item ship = FindItem("Skidbladnir");
                    var members = ship.Contents;

                    for (int i = members.Count - 1; i >= 0; i--) {
                        NWCreature cr = (NWCreature)members[i];
                        cr.ResetStamina();
                    }

                    int rest;
                    do {
                        rest = 0;
                        for (int i = members.Count - 1; i >= 0; i--) {
                            NWCreature cr = (NWCreature)members[i];
                            if (cr.State != CreatureState.Dead) {

                                Effect ef1 = cr.Effects.FindEffectByID(EffectID.eid_Sail);
                                if (ef1 == null) {
                                    throw new Exception("gluk!");
                                }

                                cr.DoTurn();
                                if (cr.Stamina >= Speed) {
                                    rest++;
                                }
                            }
                        }
                    } while (rest != 0);
                }

                if (!Prowling) {
                    ApplyLightEffect();

                    if (!GlobalVars.Debug_Divinity) {
                        if (fSatiety == 200) {
                            GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_YouHungry));
                        } else {
                            if (fSatiety <= 150 && fSatiety % 50 == 0) {
                                UseEffect(EffectID.eid_Swoon, null, InvokeMode.im_ItSelf, null);
                            } else {
                                if (fSatiety <= 0) {
                                    Death(BaseLocale.GetStr(RS.rs_Starved), null);
                                    return;
                                }
                            }
                        }

                        /*if (super.LayerID == GlobalVars.Layer_Muspelheim) {
                            // TODO: requires additional processing
                        }*/

                        if (LayerID == GlobalVars.Layer_Niflheim && GetAbility(AbilityID.Resist_Cold) == 0) {
                            int num3 = RandomHelper.GetRandom(2);
                            if (num3 != 0) {
                                if (num3 == 1) {
                                    GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_YouNumbedByColdOfNiflheim));
                                    Death(BaseLocale.GetStr(RS.rs_FrozeToDeath), null);
                                }
                            } else {
                                GlobalVars.nwrHost.ShowText(this, BaseLocale.Format(RS.rs_NiflheimFrostDeath, new object[] { Name }));
                                Death(BaseLocale.GetStr(RS.rs_TurnedToIce), null);
                            }
                            return;
                        }

                        if (LayerID == GlobalVars.Layer_Midgard && Field.X == 1 && Field.Y == 6 && GetAbility(AbilityID.Resist_Heat) == 0) {
                            int num4 = RandomHelper.GetRandom(2);
                            if (num4 != 0) {
                                if (num4 == 1) {
                                    GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_YouBurntByFlamesOfBifrost));
                                }
                            } else {
                                GlobalVars.nwrHost.ShowText(this, BaseLocale.Format(RS.rs_BifrostFlameDeath, new object[] { Name }));
                            }
                            Death(BaseLocale.GetStr(RS.rs_ConsumedByFire), null);
                            return;
                        }
                    }

                    if (!GlobalVars.Debug_DevMode && LayerID == GlobalVars.Layer_Vanaheim) {
                        TryLeaveVanaheim(map);
                    }

                    if (Morality <= -100 && LayerID != GlobalVars.Layer_Niflheim) {
                        TransferTo(GlobalVars.Layer_Niflheim, 1, 1, -1, -1, StaticData.MapArea, true, false);
                        GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_PlayerIsUnworthy), new LogFeatures(LogFeatures.lfDialog));
                    }
                }
            } catch (Exception ex) {
                Logger.Write("Player.doTurn(): " + ex.Message);
            }
        }

        internal void LowerMorality(byte penalty)
        {
            Morality = (sbyte)Math.Max(sbyte.MinValue, Morality - penalty);
        }

        public string GetMoralityName()
        {
            if (Morality >= 50) return BaseLocale.GetStr(RS.rs_MoralityHigh);
            if (Morality <= -50) return BaseLocale.GetStr(RS.rs_MoralityAbsent);
            if (Morality <= 0) return BaseLocale.GetStr(RS.rs_MoralityLow);
            return BaseLocale.GetStr(RS.rs_MoralityAverage);
        }

        public int GetScrollsCount()
        {
            int result = 0;
    
            int num = Items.Count;
            for (int i = 0; i < num; i++) {
                if (Items[i].Kind == ItemKind.ik_Scroll) {
                    result++;
                }
            }

            return result;
        }

        public override void Init(int creatureID, bool total, bool setName)
        {
            try {
                if (!Prowling) fOriginalForm = -1;
                base.Init(creatureID, total, setName);

                DeathReason = "";
                fSatiety = 2250;
                Morality = 100;

                if (CLSID == GlobalVars.cid_Conjurer) {
                    MPMax = 5;
                    MPCur = 5;
                    SetSkill(SkillID.Sk_Spellcasting, 1);
                } else if (CLSID == GlobalVars.cid_Woodsman) {
                    SetAbility(AbilityID.Ab_LongBow, 50);
                    SetAbility(AbilityID.Ab_CrossBow, 30);
                }

                int num = GlobalVars.dbKnowledges.Count;
                for (int i = 0; i < num; i++) {
                    KnowIt(GlobalVars.dbKnowledges[i]);
                }

                KnowIt(GlobalVars.cid_Balder);
                KnowIt(GlobalVars.cid_Thor);
                KnowIt(GlobalVars.cid_Freyr);
                KnowIt(GlobalVars.cid_Heimdall);
                KnowIt(GlobalVars.cid_Odin);
                KnowIt(GlobalVars.cid_Tyr);
                KnowIt(GlobalVars.cid_Fenrir);
                KnowIt(GlobalVars.cid_Loki);
                KnowIt(GlobalVars.cid_Surtr);
                KnowIt(GlobalVars.cid_Jormungand);
                KnowIt(GlobalVars.cid_Garm);
                KnowIt(GlobalVars.cid_Thokk);

                KnowIt(GlobalVars.Land_Bifrost);
                KnowIt(GlobalVars.Layer_Asgard);
                KnowIt(GlobalVars.Layer_Midgard);
                KnowIt(GlobalVars.Layer_Svartalfheim1);
                KnowIt(GlobalVars.Layer_Svartalfheim2);
                KnowIt(GlobalVars.Layer_Svartalfheim3);

                KnowIt(GlobalVars.iid_Mimming);
                KnowIt(GlobalVars.iid_Mjollnir);
                KnowIt(GlobalVars.iid_Gungnir);
                KnowIt(GlobalVars.iid_DwarvenArm);
                KnowIt(GlobalVars.iid_Gjall);
                KnowIt(GlobalVars.iid_SoulTrapping_Ring);

                KnowIt(GlobalVars.iid_Skidbladnir);
                KnowIt(GlobalVars.iid_Wand_Fire);

                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Potion_Speed").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Potion_Strength").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Potion_Curing").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Scroll_DispelHex").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Scroll_Identification").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Scroll_Blessing").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Wand_Light").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Wand_Ice").GUID);
                KnowIt(GlobalVars.nwrDB.FindEntryBySign("Ring_Agility").GUID);

                if (GlobalVars.Debug_DevMode) {
                    for (int pd = PlaceID.pid_First; pd <= PlaceID.pid_Last; pd++) {
                        if ((StaticData.dbPlaces[pd].Signs.Contains(PlaceFlags.psIsTrap))) {
                            StaticData.dbPlaces[pd].Signs.Include(PlaceFlags.psCanCreate);
                        }
                    }

                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Potion_Curing").GUID, 5, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("FlintKnife").GUID, 15, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Scroll_Extinction").GUID, 3, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Potion_Mystery").GUID, 5, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("WhiteMushroom").GUID, 1, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Potion_Hallucination").GUID, 1, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("SpeckledGrowth").GUID, 3, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Wand_Wishing").GUID, 1, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Potion_Lycanthropy").GUID, 5, true);

                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Anvil").GUID, 1, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Tongs").GUID, 1, true);
                    Item.GenItem(this, GlobalVars.nwrDB.FindEntryBySign("Wand_Fire").GUID, 5, true);

                    SetSkill(SkillID.Sk_Spellcasting, 250);
                    MPMax = 250;
                    MPCur = 250;

                    SetSkill(SkillID.Sk_Cartography, 1);
                    SetSkill(SkillID.Sk_DimensionTravel, 1);
                    SetSkill(SkillID.Sk_Alchemy, 1);
                    SetSkill(SkillID.Sk_Diagnosis, 1);
                    SetSkill(SkillID.Sk_Relocation, 1);
                    SetSkill(SkillID.Sk_Writing, 1);
                    SetSkill(SkillID.Sk_Dig, 1);
                    SetSkill(SkillID.Sk_Animation, 1);
                    SetSkill(SkillID.Sk_Ironworking, 1);
                    SetSkill(SkillID.Sk_ArrowMake, 1);
                    SetSkill(SkillID.Sk_Embalming, 1);
                    SetSkill(SkillID.Sk_GolemCreation, 1);
                    SetSkill(SkillID.Sk_Terraforming, 1);
                    SetSkill(SkillID.Sk_Husbandry, 1);
                    SetSkill(SkillID.Sk_Fennling, 1);
                    SetSkill(SkillID.Sk_SlaveUse, 1);
                    SetSkill(SkillID.Sk_Ventriloquism, 1);
                    SetSkill(SkillID.Sk_Taming, 1);
                    SetSkill(SkillID.Sk_MindControl, 1);
                    SetSkill(SkillID.Sk_PsiBlast, 1);
                    SetSkill(SkillID.Sk_HeatRadiation, 1);
                    SetSkill(SkillID.Sk_Prayer, 1);
                    SetSkill(SkillID.Sk_Sacrifice, 1);
                    SetSkill(SkillID.Sk_Divination, 1);
                    SetAbility(AbilityID.Ab_MusicalAcuity, 1);
                }
            } catch (Exception ex) {
                Logger.Write("Player.init(): " + ex.Message);
                throw;
            }
        }

        public bool PutInBag(Item bag, Item item)
        {
            // A pickup may have failed or merged the item into a stack.
            if (bag.Entry.Sign != "RedBag" || bag == item || bag.Owner is Item ||
                Items.IndexOf(item) < 0 || IsActiveShip(item) || RestrictedForm) return false;
            item.InUse = false;
            if (item.InUse) return false;
            Items.Extract(item);
            item.Owner = bag;
            bag.Contents.Add(item);
            return true;
        }

        public bool TakeFromBag(Item bag, Item item)
        {
            if (RestrictedForm || bag.Entry.Sign != "RedBag" || bag.Contents.IndexOf(item) < 0) return false;
            bag.Contents.Extract(item);
            item.Owner = this;
            // Keep this exact item available for an immediate drop or sale.
            Items.Add(item);
            return true;
        }

        public override void RemoveItem(Item aItem)
        {
            if (RestrictedForm && aItem == HeldRestoration) return;
            base.RemoveItem(aItem);
        }

        public override void WearItem(Item aItem)
        {
            base.WearItem(aItem);
        }

        public override void KnowIt(int entityID)
        {
            base.KnowIt(entityID);

            string sign = GlobalVars.nwrDB.GetEntry(entityID).Sign;
            if (sign.StartsWith("Rune_")) {
                return;
            }

            Knowledge knw = (Knowledge)fMemory.Find(sign);

            if (knw != null) {
                knw.RefsCount++;
                return;
            }

            knw = new Knowledge(this);
            knw.ID = entityID;
            knw.RefsCount++;
            fMemory.Add(sign, knw);
        }

        // Allow the water step, but keep everyone ashore if MoveTo is blocked
        // by terrain, a creature, a trap or the player's carrying limit.
        internal void LaunchShip(int x, int y)
        {
            fLaunchingShip = true;
            try {
                MoveTo(x, y);
            } finally {
                fLaunchingShip = false;
            }
        }

        public override void MoveTo(int newX, int newY)
        {
            if (Effects.FindEffectByID(EffectID.eid_LegsMissing) != null && !HasMovement(Movements.mkFly)) {
                GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_YouHaveNoLegs));
            } else {
                // A restricted form can have zero or negative carrying capacity.
                bool unburdened = RestrictedForm && (Items.Count == 0 || (Items.Count == 1 && HeldRestoration != null));
                if (!unburdened && TotalWeight > MaxItemsWeight) {
                    GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_YouOverburdened));
                } else {
                    base.MoveTo(newX, newY);
                    if (GlobalVars.nwrHost.AutoPickup) {
                        PickupAll();
                    }
                    Space.ShowPlaceInfo(PosX, PosY, false);
                }
            }
        }

        public override bool CanMove(IMap map, int aX, int aY)
        {
            bool result = base.CanMove(map, aX, aY);

            NWField fld = (NWField)map;
            int bg = fld.GetTile(aX, aY).BackBase;
            result = result || (bg == PlaceID.pid_Space) || (GlobalVars.Debug_Divinity);

            return result;
        }

        public override void EnterPlace(NWField field, NWTile tile)
        {
            try {
                base.EnterPlace(field, tile);

                if (field.LandID == GlobalVars.Land_Crossroads) {
                    // Waiting or loading can check the same pressed disk again.
                    if (tile.ForeBase == PlaceID.pid_cr_Disk || tile.ForeBase == PlaceID.pid_cr_Disk_Pressed) {
                        tile.Foreground = PlaceID.pid_cr_Disk_Pressed;
                    } else {
                        int lid = -1;
                        int fx = 0;
                        int fy = 0;
                        switch ((sbyte)tile.Background) {
                            case 31:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_Niflheim, GlobalVars.Land_GiollRiver);
                                    if (f != null) {
                                        lid = f.Layer.EntryID;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                            case 32:
                            case 33:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_SlaeterSea, GlobalVars.Land_VidRiver);
                                    if (f != null) {
                                        lid = f.Layer.EntryID;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                            case 34:
                            case 35:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_Caves, GlobalVars.Land_DeepCaves, GlobalVars.Land_GreatCaves, GlobalVars.Land_Crypt, GlobalVars.Land_Bazaar);
                                    if (f != null) {
                                        lid = f.Layer.EntryID;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                            case 36:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_Nidavellir);
                                    if (f != null) {
                                        lid = GlobalVars.Layer_Midgard;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                            case 37:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_Forest, GlobalVars.Land_Village, GlobalVars.Land_Jotenheim);
                                    if (f != null) {
                                        lid = f.Layer.EntryID;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                            case 38:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_Wasteland, GlobalVars.Land_Muspelheim);
                                    if (f != null) {
                                        lid = f.Layer.EntryID;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                            case 39:
                            case 40:
                                {
                                    lid = GlobalVars.Layer_GrynrHalls;
                                    fx = 0;
                                    fy = 0;
                                    break;
                                }
                            case 41:
                            case 42:
                                {
                                    NWField f = Space.GetRndFieldByLands(GlobalVars.Land_Alfheim, GlobalVars.Land_MimerRealm);
                                    if (f != null) {
                                        lid = f.Layer.EntryID;
                                        fx = f.Coords.X;
                                        fy = f.Coords.Y;
                                    }
                                    break;
                                }
                        }

                        if (lid != -1) {
                            TransferTo(lid, fx, fy, -1, -1, StaticData.MapArea, true, true);
                        }
                    }
                } else {
                    tile.ScentAge = 100;
                    tile.ScentTrail = this;
                }
            } catch (Exception ex) {
                Logger.Write("Player.enterPlace(): " + ex.Message);
                throw;
            }
        }

        public override void LeavePlace(NWField field, NWTile tile)
        {
            try {
                base.LeavePlace(field, tile);

                // LoadGame places the player on a restored tile with no occupant.
                if (field.LandID == GlobalVars.Land_Crossroads && tile.CreaturePtr == this) {
                    int fg = tile.ForeBase;
                    if (fg == PlaceID.pid_cr_Disk || fg == PlaceID.pid_cr_Disk_Pressed) {
                        tile.Foreground = PlaceID.pid_Undefined;
                        GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_DiskFalls));
                    }
                }
            } catch (Exception ex) {
                Logger.Write("Player.leavePlace(): " + ex.Message);
                throw;
            }
        }

        public void RecruitMercenary(NWCreature collocutor, NWCreature mercenary, bool byMoney)
        {
            bool res = true;
            if (byMoney) {
                int hPrice = mercenary.HirePrice;
                if (Money < hPrice) {
                    res = false;
                    GlobalVars.nwrHost.ShowText(GlobalVars.nwrHost, BaseLocale.GetStr(RS.rs_NoMoney));
                } else {
                    SubMoney(hPrice);
                    collocutor.AddMoney(hPrice);
                }
            }

            if (res) {
                mercenary.IsMercenary = true;

                int dist = MathHelper.Distance(Location, mercenary.Location);
                ExtPoint pt = GetNearestPlace(3, true);
                if ((dist > Survey) && (!pt.IsEmpty)) {
                    mercenary.CheckTile(false);
                    mercenary.SetPos(pt.X, pt.Y);
                    mercenary.CheckTile(true);
                }
            }
        }

        public void RandomName()
        {
            Name = Space.GenerateName(this, NamesLib.NameGen_NorseDic); //NameGen_RndSlabs
        }

        public override void LoadFromStream(BinaryReader stream, FileVersion version)
        {
            try {
                base.LoadFromStream(stream, version);

                fSatiety = (short)StreamUtils.ReadWord(stream);
                fMemory.LoadFromStream(stream, version);
                Morality = (sbyte)StreamUtils.ReadByte(stream);
                ((LeaderBrain)fBrain).Formation = (PartyFormation)(StreamUtils.ReadByte(stream));
            } catch (Exception ex) {
                Logger.Write("Player.loadFromStream(): " + ex.Message);
                throw;
            }
        }

        public override void SaveToStream(BinaryWriter stream, FileVersion version)
        {
            base.SaveToStream(stream, version);

            StreamUtils.WriteWord(stream, (ushort)fSatiety);
            fMemory.SaveToStream(stream, version);
            StreamUtils.WriteByte(stream, (byte)Morality);
            StreamUtils.WriteByte(stream, (byte)((LeaderBrain)fBrain).Formation);
        }

        public Ghost CreateGhost()
        {
            int landID = CurrentField.LandID;
            if (landID != GlobalVars.Land_Forest && landID != GlobalVars.Land_Caves && landID != GlobalVars.Land_DeepCaves && landID != GlobalVars.Land_GrynrHalls) {
                return null;
            }

            Ghost result = new Ghost(null, null);
            result.Assign(this, false);
            result.HPCur = result.HPMax_Renamed;
            result.Alignment = Alignment.am_Chaotic_Evil;

            result.CopyTotalLocation(this);

            result.LastDir = Directions.DtNone;
            result.GhostId = Guid.NewGuid();

            return result;
        }

        public PartyFormation PartyFormation
        {
            set {
                ((LeaderBrain)fBrain).Formation = value;
            }
        }

        internal NWTile RestoringTile { get; private set; }

        internal void RestorePosition()
        {
            if (LastDir == Directions.DtNone || (LastDir >= Directions.DtFlatFirst && LastDir <= Directions.DtFlatLast)) {
                fSavedFacing = LastDir;
            }
            try {
                RestoringTile = (NWTile)CurrentField.GetTile(PosX, PosY);
                TransferTo(LayerID, Field.X, Field.Y, PosX, PosY, StaticData.MapArea, true, false);
            } finally {
                RestoringTile = null;
                fSavedFacing = null;
            }
        }

        public override void SetPos(int posX, int posY)
        {
            try {
                if (!Location.Equals(posX, posY)) Space.PauseDigging();
                base.SetPos(posX, posY);
                if (!Prowling) {
                    ((LeaderBrain)fBrain).Dir = LastDir;
                }

                // A reload restores sight without issuing a movement order to the party.
                // Consume the facing before tile effects can cause another transfer.
                if (fSavedFacing.HasValue) {
                    if (LastDir == Directions.DtPlace) LastDir = fSavedFacing.Value;
                    fSavedFacing = null;
                }

                RefreshSight();

                // this is need for work of the brain goals, also isAvailable and etc
                Effect ef = Effects.FindEffectByID(EffectID.eid_Sail);
                if (ef != null) {
                    Item ship = FindItem("Skidbladnir");
                    var members = ship.Contents;

                    // The ship owns and advances passengers until they disembark.
                    // SetGlobalPos would also register them in the field's turn list.
                    for (int i = members.Count - 1; i >= 0; i--) {
                        ((NWCreature)members[i]).CopyTotalLocation(this);
                    }
                }
            } catch (Exception ex) {
                Logger.Write("Player.setPos(): " + ex.Message);
                throw;
            }
        }

        // Sailing needs the ship in the pack for movement, turns and saving.
        internal bool IsActiveShip(Item item)
        {
            return item.CLSID == GlobalVars.iid_Skidbladnir && Sail && item == FindItem("Skidbladnir");
        }

        internal void RestorePassengers()
        {
            if (!Sail) return;

            var members = FindItem("Skidbladnir").Contents;
            var creatures = CurrentField.Creatures;
            for (int i = 0; i < members.Count; i++) {
                var passenger = (NWCreature)members[i];
                passenger.JoinParty();

                // Older saves wrote each passenger twice, in the ship and on
                // the captain's tile. Keep the ship's copy for disembarking.
                for (int j = creatures.Count - 1; j >= 0; j--) {
                    var other = creatures[j];
                    if (other.Mercenary && other.CLSID == passenger.CLSID &&
                            other.Name == passenger.Name && other.Location.Equals(Location) &&
                            other.Effects.FindEffectByID(EffectID.eid_Sail) != null) {
                        creatures.Delete(j);
                        break;
                    }
                }
            }
        }

        public int GetDebt(string aLender)
        {
            Debt debt = (Debt)fMemory.Find("Debt_" + aLender);
            int result;
            if (debt == null) {
                result = 0;
            } else {
                result = debt.Value;
            }
            return result;
        }

        internal bool TryOrbLanding(NWField field, out int x, out int y, int reservedX = -1, int reservedY = -1)
        {
            // The victim's tile is reserved until both transfers can succeed.
            bool Available(int px, int py) => (px != reservedX || py != reservedY) &&
                SafeHoleLanding(field, px, py, this);

            for (int i = 0; i < 150; i++) {
                x = RandomHelper.GetRandom(field.Width);
                y = RandomHelper.GetRandom(field.Height);
                if (Available(x, y)) return true;
            }
            // A sparse prison may have just one opening, including (0,0).
            for (y = 0; y < field.Height; y++)
            for (x = 0; x < field.Width; x++)
                if (Available(x, y)) return true;
            x = y = -1;
            return false;
        }

        public void EnterOrbPrison(int x, int y)
        {
            if (LayerID != GlobalVars.Layer_Vanaheim) {
                fMemory.Add(RecallPos.OrbDeparture, new RecallPos(this, orbDeparture: true) {
                    Layer = LayerID, Field = Field, Pos = Location
                });
            }
            TransferTo(GlobalVars.Layer_Vanaheim, 0, 0, x, y, StaticData.MapArea, true, false);
        }

        private void TryLeaveVanaheim(NWField prison)
        {
            var origin = fMemory.Find(RecallPos.OrbDeparture) as RecallPos;
            if (origin == null) {
                // Legacy saves and other routes have no recorded departure.
                if (prison.Creatures.Count != 1) return;
                TransferTo(GlobalVars.Layer_Midgard, 2, 2, -1, -1, StaticData.MapArea, true, false);
            } else {
                for (int i = 0; i < prison.Creatures.Count; i++) {
                    var other = prison.Creatures[i];
                    if (other == this) continue;
                    // Let PrepareFieldTurn collect the dead here before switching
                    // fields. Leaving now would strand them in the active list.
                    if (other.State == CreatureState.Dead) return;
                    if (other.Mercenary) continue;
                    // As for digging, chaotic reactions are unsafe and would reroll every turn.
                    if (other.Alignment.GetLC() == AlignmentEx.am_Mask_Chaotic || other.IsEnemy(this)) return;
                }
                var field = Space.GetField(origin.Layer, origin.Field.X, origin.Field.Y);
                if (!TryOrbReturn(field, origin.Pos)) {
                    var village = Space.GetField(GlobalVars.Layer_Midgard, 2, 2);
                    TryOrbReturn(village, new ExtPoint(village.Width / 2, village.Height / 2));
                }
            }
            // If neither field was safe, keep the marker and retry next turn.
            if (LayerID != GlobalVars.Layer_Vanaheim)
                GlobalVars.nwrHost.ShowText(this, BaseLocale.GetStr(RS.rs_VanaheimIsEmpty), new LogFeatures(LogFeatures.lfDialog));
        }

        private bool TryOrbReturn(NWField field, ExtPoint origin)
        {
            if (field == null || field.Layer.EntryID == GlobalVars.Layer_Vanaheim || !field.IsValid(origin.X, origin.Y))
                return false;
            int nearest = int.MaxValue;
            ExtPoint landing = ExtPoint.Empty;
            for (int y = 0; y < field.Height; y++)
            for (int x = 0; x < field.Width; x++) {
                int distance = Math.Max(Math.Abs(origin.X - x), Math.Abs(origin.Y - y));
                if (distance >= nearest || !SafeHoleLanding(field, x, y, this)) continue;
                if (field.LandID == GlobalVars.Land_Crossroads && !CanLand(field, x, y)) continue;
                nearest = distance;
                landing = new ExtPoint(x, y);
            }
            if (nearest == int.MaxValue) return false;
            TransferTo(field.Layer.EntryID, field.Coords.X, field.Coords.Y, landing.X, landing.Y, StaticData.MapArea, true, false);
            return LayerID != GlobalVars.Layer_Vanaheim;
        }

        public void SetRecallPos()
        {
            fMemory.Delete("RecallPos");
            RecallPos rp = new RecallPos(this);
            rp.Layer = LayerID;
            rp.Field = Field;
            rp.Pos = Location;
            fMemory.Add("RecallPos", rp);
        }

        // A potion changes the physical baseline only. The live leader,
        // inventory, original finger slots and earned skill lists stay intact.
        private int fOriginalForm = -1;
        private int fOriginalHealth;
        private int fFormHealth;

        internal bool HasPotionForm { get { return fOriginalForm >= 0 && !Prowling; } }
        public bool RestrictedForm { get { return HasPotionForm && !Entry.Flags.Contains(CreatureFlags.esUseItems); } }

        internal Item HeldRestoration
        {
            get {
                var item = GetItemByEquipmentKind(BodypartType.bp_LHand);
                return item != null && item.IsRestorationWand ? item : null;
            }
        }

        // Giants can use the hero's equipment. The dragon cannot pick up a
        // way back, so offer it only with a ready wand and no active ship.
        private static readonly string[] PotionForms = { "HillGiant", "FireGiant", "IceDragon" };

        public bool CanEatBody(Item item)
        {
            if (RestrictedForm || item == null || item.Kind != ItemKind.ik_DeadBody ||
                item.Contents.Count == 0 || !(item.Contents[0] is NWCreature dead)) return false;
            return dead.Entry.Sign != "Faleryn" || (!Sail && !InWater && !Prowling &&
                (HasPotionForm || CanRestorePotionOrigin(CLSID)));
        }

        public bool CanRestoreFromGround(Item item)
        {
            return RestrictedForm && Entry.Sign == "Faleryn" && !InWater &&
                item != null && item.IsRestorationWand && item.Bonus > 0 &&
                item.Owner == CurrentField && item.Location.Equals(Location) && CurrentField.Items.IndexOf(item) >= 0;
        }

        internal void DrinkTransformation()
        {
            if (Prowling) return;
            var choices = new List<CreatureEntry>();
            var wand = HeldRestoration;
            foreach (string sign in PotionForms) {
                var entry = (CreatureEntry)Space.FindDataEntry(sign);
                if (entry.GUID == CLSID || entry.RuntimeState == VolatileState.Extincted) continue;
                if (!entry.Flags.Contains(CreatureFlags.esUseItems) &&
                        (wand == null || wand.Bonus <= 0 || Sail || InWater)) continue;
                choices.Add(entry);
            }
            if (choices.Count == 0) {
                Space.ShowText(this, BaseLocale.GetStr(RS.rs_NoHappens));
                return;
            }
            EnterForm(RandomHelper.GetRandomItem(choices));
        }

        internal void EnterForm(CreatureEntry next)
        {
            if (!HasPotionForm) {
                fOriginalForm = CLSID;
                fOriginalHealth = HPMax;
                fFormHealth = HPMax;
            }
            int earned = HPMax - fFormHealth;
            fFormHealth = RandomHelper.GetBoundedRnd(next.MinHP, next.MaxHP);
            ChangePhysique(next, Math.Max(1, fFormHealth + earned));
            Space.ShowText(this, BaseLocale.Format(RS.rs_YouShallNowBeKnownAsXX, new object[] { Name, Race }));
        }

        internal void RestorePotionForm()
        {
            var original = (CreatureEntry)GlobalVars.nwrDB.GetEntry(fOriginalForm);
            ChangePhysique(original, Math.Max(1, fOriginalHealth + HPMax - fFormHealth));
            fOriginalForm = -1;
            Space.ShowText(this, BaseLocale.GetStr(RS.rs_OldSelfAgain));
        }

        internal void SavePotionForm(BinaryWriter writer)
        {
            writer.Write(fOriginalForm);
            writer.Write(fOriginalHealth);
            writer.Write(fFormHealth);
        }

        internal void ValidatePotionForm()
        {
            if (!HasPotionForm) return;
            ValidatePotionForm(fOriginalForm, fOriginalHealth, fFormHealth);
        }

        internal bool CanRestorePotionOrigin(int id)
        {
            var original = GlobalVars.nwrDB.GetEntry(id) as CreatureEntry;
            var source = Memory.Find("SourceForm") as SourceForm;
            if (original == null || (source != null && source.SfID != id)) return false;
            for (var i = SysCreature.sc_First; i <= SysCreature.sc_Last; i++) {
                if (StaticData.dbSysCreatures[(int)i].Sign == original.Sign) return true;
            }
            return false;
        }

        private void ValidatePotionForm(int id, int originalHealth, int formHealth)
        {
            bool faleryn = Entry.Sign == "Faleryn";
            if (!CanRestorePotionOrigin(id) || (!faleryn && Array.IndexOf(PotionForms, Entry.Sign) < 0) ||
                    originalHealth < 1 || formHealth < Entry.MinHP || formHealth > Entry.MaxHP ||
                    HPMax < 1 || (long)originalHealth + HPMax - formHealth > int.MaxValue ||
                    (!faleryn && !Entry.Flags.Contains(CreatureFlags.esUseItems) &&
                     (HeldRestoration == null || HeldRestoration.Bonus <= 0 ||
                      Body.GetOccupiedPart(HeldRestoration) == null))) {
                throw new InvalidDataException("Invalid player transformation");
            }
        }

        internal void LoadPotionForm(BinaryReader reader)
        {
            fOriginalForm = -1;
            if (reader == null) return;
            int id = reader.ReadInt32();
            int originalHealth = reader.ReadInt32();
            int formHealth = reader.ReadInt32();
            ValidatePotionForm(id, originalHealth, formHealth);
            fOriginalForm = id;
            fOriginalHealth = originalHealth;
            fFormHealth = formHealth;
        }

        public void SetSourceForm()
        {
            SourceForm sf = new SourceForm(this);
            sf.SfID = CLSID;
            fMemory.Add("SourceForm", sf);
        }

        public void AddDebt(string lender, int value)
        {
            Debt debt = (Debt)Memory.Find("Debt_" + lender);
            if (debt == null) {
                debt = new Debt(this);
                debt.Lender = lender;
                fMemory.Add("Debt_" + lender, debt);
            }
            debt.Value += value;
        }

        public void PayDebt(NWCreature lender)
        {
            if (lender == null) return;
            int payment = Math.Min(Money, GetDebt(lender.Name));
            if (payment <= 0) return;
            SubMoney(payment);
            SubDebt(lender.Name, payment);
            lender.AddMoney(payment);
        }

        public void SubDebt(string lender, int value)
        {
            Debt debt = (Debt)Memory.Find("Debt_" + lender);
            if (debt != null) {
                if (debt.Value > value) {
                    debt.Value -= value;
                } else {
                    fMemory.Delete("Debt_" + lender);
                }
            }
        }

        public void TeachDiscipline(NWCreature teacher, int teachableIndex, int curLev)
        {
            LeaderBrain party = (LeaderBrain)fBrain;
            int id = StaticData.dbTeachable[teachableIndex].Id;
            TeachableKind kind = StaticData.dbTeachable[teachableIndex].Kind;

            int price = (int)Space.GetTeachablePrice(teachableIndex, curLev);
            SubMoney(price);
            teacher.AddMoney(price);

            switch (kind) {
                case TeachableKind.Ability:
                    {
                        SetAbility((AbilityID)id, curLev + 1);

                        int num2 = party.Members.Count;
                        for (int i = 1; i < num2; i++) {
                            NWCreature j = party.Members[i];
                            j.SetAbility((AbilityID)id, curLev + 1);
                        }
                    }
                    break;

                case TeachableKind.Skill:
                    {
                        SetSkill((SkillID)id, curLev + 1);

                        int num = party.Members.Count;
                        for (int i = 1; i < num; i++) {
                            NWCreature j = party.Members[i];
                            j.SetSkill((SkillID)id, curLev + 1);
                        }
                    }
                    break;
            }
        }

        public bool Sail
        {
            get {
                return (Effects.FindEffectByID(EffectID.eid_Sail) != null);
            }
        }

        private static bool SafeHoleLanding(NWField field, int x, int y, NWCreature actor)
        {
            if (!field.IsValid(x, y) || field.FindCreature(x, y) != null || field.IsTrap(x, y)) return false;
            var tile = (NWTile)field.GetTile(x, y);
            return tile.BackBase != PlaceID.pid_Space && tile.BackBase != PlaceID.pid_Lava &&
                tile.ForeBase != PlaceID.pid_LavaPool && tile.ForeBase != PlaceID.pid_Vortex &&
                tile.ForeBase != PlaceID.pid_VortexStrange && tile.FogID != PlaceID.pid_Fog &&
                field.IsValidMove(x, y, actor.Movements);
        }

        // Only live during the synchronous transfer. EnterPlace can unload
        // passengers before TransferTo returns to the caller.
        internal List<ExtPoint> HoleLandings { get; private set; }

        // Reserve distinct landings before moving anyone. A failed transfer
        // must not leave an escort behind or deploy one onto a trap.
        internal bool TryCrossHole(NWField field, int x, int y)
        {
            if (!field.IsValid(x, y)) return false;
            var members = (fBrain as LeaderBrain)?.Members;
            int partySize = members == null ? 1 : members.Count;
            var places = new List<ExtPoint>();
            for (int radius = 0; radius <= 1; radius++)
            for (int py = y - radius; py <= y + radius; py++)
            for (int px = x - radius; px <= x + radius; px++) {
                if (radius == 1 && px == x && py == y) continue;
                if (!SafeHoleLanding(field, px, py, this)) continue;
                bool stayAboard = Sail && field.GetTile(px, py).BackBase == PlaceID.pid_Water;
                int count = stayAboard ? 1 : partySize;
                int range = Sail ? 2 : 4;
                places.Clear();
                places.Add(new ExtPoint(px, py));
                for (int i = 1; i < count; i++) {
                    var candidates = new List<ExtPoint>();
                    for (int tx = px - range; tx <= px + range; tx++)
                    for (int ty = py - range; ty <= py + range; ty++) {
                        var point = new ExtPoint(tx, ty);
                        // A passenger loses the ship's swimming movement on landing.
                        if (Sail && field.IsValid(tx, ty) && field.GetTile(tx, ty).BackBase == PlaceID.pid_Water) continue;
                        if (!places.Contains(point) && SafeHoleLanding(field, tx, ty, members[i])) {
                            candidates.Add(point);
                        }
                    }
                    if (candidates.Count == 0) break;
                    places.Add(RandomHelper.GetRandomItem(candidates));
                }
                if (places.Count < count) continue;
                HoleLandings = places;
                try {
                    TransferTo(field.Layer.EntryID, field.Coords.X, field.Coords.Y, px, py, field.AreaRect, true, true);
                    return true;
                } finally {
                    HoleLandings = null;
                }
            }
            return false;
        }

        private bool TryEscortLanding(NWField field, NWCreature member, out ExtPoint landing)
        {
            // GetNearestPlace also sees adjacent maps, but TransferTo expects local
            // coordinates. Report success separately because (0,0) is a usable tile.
            var choices = new List<ExtPoint>();
            for (int x = PosX - 4; x <= PosX + 4; x++)
            for (int y = PosY - 4; y <= PosY + 4; y++) {
                if (field.IsValid(x, y) && member.CanLand(field, x, y))
                    choices.Add(new ExtPoint(x, y));
            }
            landing = choices.Count == 0 ? ExtPoint.Empty : RandomHelper.GetRandomItem(choices);
            return choices.Count > 0;
        }

        public override void TransferTo(int layerID, int fX, int fY, int pX, int pY, ExtRect area, bool obligatory, bool controlled)
        {
            try {
                ResolveTransferField(layerID, ref fX, ref fY);
                NWField field = Space.GetField(layerID, fX, fY);
                if (field == null) {
                    throw new Exception("Field not found: " + layerID + " " + fX + "," + fY);
                }
                // MoveTo has accepted the step. Board before changing fields so a
                // gate landing on dry ground can disembark the party normally.
                if (fLaunchingShip && controlled && !obligatory) {
                    fLaunchingShip = false;
                    EffectsFactory.LoadShip(this);
                    AddEffect(EffectID.eid_Sail, ItemState.is_Normal, EffectAction.ea_Persistent, false, "");
                }
                bool withoutParty = (field.LandID == GlobalVars.Land_Crossroads) || Sail;

                bool globalMove = (LayerID != layerID || Field.X != fX || Field.Y != fY);
                if (globalMove) Space.PauseDigging();
                bool partyMove = (globalMove && controlled && !withoutParty);

                // A real step uncovers the last pit after the normal trap effect,
                // even if the trap teleports the hero away. Loading is not a step.
                var landing = controlled && field.LandID == GlobalVars.Land_GrynrHalls && field.IsValid(pX, pY)
                    && (globalMove || !Location.Equals(pX, pY)) ? (NWTile)field.GetTile(pX, pY) : null;
                base.TransferTo(layerID, fX, fY, pX, pY, area, obligatory, controlled);
                if (LayerID != GlobalVars.Layer_Vanaheim) fMemory.Delete(RecallPos.OrbDeparture);
                if (landing != null && landing.CoveredGrynrPit) landing.RevealGrynrPit();

                // A random landing can fail before the player leaves the old field.
                if (partyMove && CurrentField == field) {
                    try {
                        LeaderBrain party = (LeaderBrain)fBrain;
                        int num = party.Members.Count;
                        for (int i = 1; i < num; i++) {
                            NWCreature member = party.Members[i];

                            ExtPoint pt;
                            if (HoleLandings != null) pt = HoleLandings[i];
                            else if (!TryEscortLanding(field, member, out pt)) {
                                Logger.Write("Player.transferTo().transferParty().getNearestPlace() failed");
                                continue;
                            }
                            member.TransferTo(layerID, fX, fY, pt.X, pt.Y, area, obligatory, true);
                        }
                    } catch (Exception ex) {
                        Logger.Write("Player.transferTo().transferParty(): " + ex.Message);
                    }
                }
            } catch (Exception ex) {
                Logger.Write("Player.transferTo(): " + ex.Message);
                throw;
            }
        }

        public override void UseEffect(EffectID effectID, object source, InvokeMode invokeMode, EffectExt ext)
        {
            // A sleeping player wakes up on expiry. Only casting sleep needs
            // a target selection, which would swallow the wake-up callback.
            if (effectID == EffectID.eid_Sleep && invokeMode == InvokeMode.im_FinAction) {
                base.UseEffect(effectID, source, invokeMode, null);
                return;
            }
            bool paramsValid = Effect.InitParams(effectID, this, source, invokeMode, ref ext);

            if (paramsValid && ext.PendingToolUse) {
                ext.PendingToolUse = false;
                UseAimedTool((Item)source, ext);
            } else if (paramsValid) {
                base.UseEffect(effectID, source, invokeMode, ext);
            } else {
                GlobalVars.nwrHost.InitTarget(effectID, source, invokeMode, ext);
            }
        }

        internal bool CanReachTool(Item tool)
        {
            // The inventory also permits use from an open bag or this tile.
            var bag = tool.Owner as Item;
            return !RestrictedForm && (Items.IndexOf(tool) >= 0 ||
                (bag != null && Items.IndexOf(bag) >= 0 && bag.Contents.IndexOf(tool) >= 0) ||
                (tool.Owner == CurrentField && tool.Location.Equals(Location) &&
                    CurrentField.Items.IndexOf(tool) >= 0));
        }

        private void UseAimedTool(Item tool, EffectExt ext)
        {
            bool pick = tool.CLSID == GlobalVars.iid_PickAxe;
            if (Space.TurnState != TurnState.Wait || !CanReachTool(tool) ||
                    (!pick && (InWater || tool.Bonus <= 0))) return;

            int direction = (int)ext.GetParam(EffectParams.ep_Direction);
            if (direction == Directions.DtZenith || direction == Directions.DtNadir) {
                bool up = direction == Directions.DtZenith;
                if (!(pick ? Space.BeginDigging(tool, up) : CurrentField.TryOpenShaft(PosX, PosY, up))) {
                    Space.ShowText(this, BaseLocale.GetStr(RS.rs_NothingHappens));
                    return;
                }
            }

            // Run normal identification, charge and action handling just once.
            Space.BeginPlayerAction();
            UseItem(tool, ext);
            if (Space.TurnState == TurnState.Wait) Space.TurnState = TurnState.Done;
        }

        // Food, cures and effect expiry can change sight without moving.
        // Rebuild only the view, leaving the party order and tile untouched.
        internal void RefreshSightIfBlindnessChanged()
        {
            if (Blindness != fBlindAtLastView) RefreshSight();
        }

        private void RefreshSight(bool lookingAround = false)
        {
            FOV.FOV_Prepare(CurrentField, false);
            fBlindAtLastView = Blindness;
            if (fBlindAtLastView || (!lookingAround && InFog)) return;
            int dir = lookingAround || GlobalVars.nwrHost.CircularFOV ? Directions.DtNone : LastDir;
            FOV.FOV_Start(PosX, PosY, (int)base.Survey, dir);
        }

        public void WaitTurn()
        {
            // Waiting looks in every direction. Remember that view for reload
            // without issuing a new formation order to companions.
            LastDir = Directions.DtNone;
            RefreshSight(lookingAround: true);
            CheckTile(true);
        }

        public string LocationName
        {
            get {
                NWField fld = CurrentField;
                Region region = fld.GetRegion(PosX, PosY);
    
                return (region != null) ? region.Name : fld.LandName;
            }
        }
    }
}
