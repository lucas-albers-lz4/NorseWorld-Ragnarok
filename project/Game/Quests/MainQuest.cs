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

using NWR.Creatures;
using NWR.Database;
using NWR.Game.Story;
using NWR.Game.Types;
using NWR.Items;
using ZRLib.Core;
using ZRLib.Grammar;

namespace NWR.Game.Quests
{
    /// <summary>
    /// 
    /// </summary>
    public sealed class MainQuest : Quest
    {
        public readonly int ArtefactID;
        public readonly int DeityID;
        public QuestItemState Stage;

        public MainQuest(NWGameSpace space, int artefactID, int deityID)
            : base(space)
        {
            ArtefactID = artefactID;
            DeityID = deityID;
            Stage = QuestItemState.None;
        }

        public override string Description
        {
            get {
                // A completed hand-in remains in the journal even if the recipient dies.
                if (!IsComplete) {
                    Stage = fSpace.CheckQuestItem(ArtefactID, DeityID);
                }
    
                string item = fSpace.GetDataEntry(ArtefactID).Name;
                switch (Stage) {
                    case QuestItemState.Founded:
                        return BaseLocale.Format(RS.rs_QuestItemFound, item);
                    case QuestItemState.Completed:
                        DataEntry target = fSpace.GetDataEntry(DeityID);
                        return BaseLocale.Format(RS.rs_QuestDelivered, item,
                            target.GetNounDeclension(Number.nSingle, Case.cDative));
                    default:
                        return BaseLocale.Format(RS.rs_QuestReceived, item);
                }
            }
        }

        protected override bool OnPickupItem(Item item)
        {
            if (!IsComplete && item.CLSID == ArtefactID) {
                Stage = QuestItemState.Founded;
            }
            return false; // quest not complete
        }

        protected override bool OnGiveupItem(Item item, NWCreature target)
        {
            bool res = (item.CLSID == ArtefactID && target.CLSID == DeityID);
            if (res) {
                Stage = QuestItemState.Completed;
            }
            return res; // quest completed
        }
    }
}
