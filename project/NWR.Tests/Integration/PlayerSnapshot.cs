using System;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;

namespace NWR.Tests.Integration
{
    public struct PlayerSnapshot
    {
        public string Name;
        public int HPCur;
        public int HPMax;
        public int ItemCount;
        public int LayerID;
        public int PosX;
        public int PosY;
        public int EffectCount;
        public int ArmorClass;
        public int DBMin;
        public int DBMax;

        public static string Describe(Player player, bool includeMap = false)
        {
            var json = new JsonBuilder();
            json.BeginObject();
            json.Property("class", player.Entry.Sign);
            json.Property("name", player.Name);
            json.Property("x", player.PosX);
            json.Property("y", player.PosY);
            json.Property("layer", player.LayerID);
            json.Property("fieldX", player.Field.X);
            json.Property("fieldY", player.Field.Y);
            json.Property("turn", player.Turn);
            if (includeMap) {
                // The SDL movement check needs an ordinary step in a random village.
                var field = player.CurrentField;
                string traps = "";
                for (int key = 1; key <= 9; key++) {
                    int x = player.PosX + (key - 1) % 3 - 1;
                    int y = player.PosY + 1 - (key - 1) / 3;
                    if (key != 5 && field.IsValid(x, y) && field.IsTrap(x, y))
                        traps += key;
                }
                json.Property("trapKeys", traps);
            }
            json.Property("state", player.State.ToString());
            json.Property("hp", player.HPCur);
            json.Property("hpMax", player.HPMax_Renamed);
            json.Property("mp", player.MPCur);
            json.Property("mpMax", player.MPMax);
            var recall = (RecallPos)player.Memory.Find("RecallPos");
            if (recall != null) {
                json.Key("recall");
                json.BeginObject();
                json.Property("layer", recall.Layer);
                json.Property("fieldX", recall.Field.X);
                json.Property("fieldY", recall.Field.Y);
                json.Property("x", recall.Pos.X);
                json.Property("y", recall.Pos.Y);
                json.EndObject();
            }
            json.Property("armor", player.ArmorClass);
            json.Property("damageMin", player.DBMin);
            json.Property("damageMax", player.DBMax);
            json.Property("strength", player.Strength);
            json.Property("attacks", player.Attacks);
            json.Property("toHit", player.ToHit);
            var speedup = player.Effects.FindEffectByID(EffectID.eid_Speedup);
            json.Property("speed", player.Speed);
            json.Property("speedupMagnitude", speedup == null ? 0 : speedup.Magnitude);
            json.Property("speedupDuration", speedup == null ? 0 : speedup.Duration);
            json.Property("money", player.Money);
            json.Property("xp", player.Experience);
            json.Property("alchemy", player.GetSkill(SkillID.Sk_Alchemy));
            json.Property("ironworking", player.GetSkill(SkillID.Sk_Ironworking));
            json.Property("writing", player.GetSkill(SkillID.Sk_Writing));
            json.Property("spellcasting", player.GetSkill(SkillID.Sk_Spellcasting));
            json.Property("longBow", player.GetAbility(AbilityID.Ab_LongBow));
            json.Property("crossBow", player.GetAbility(AbilityID.Ab_CrossBow));
            json.Key("items");
            json.BeginArray();
            for (int i = 0; i < player.Items.Count; ++i) {
                var item = player.Items[i];
                json.BeginObject();
                json.Property("sign", item.Entry.Sign);
                json.Property("count", (int)item.Count);
                json.Property("equipped", item.InUse);
                json.Property("bonus", item.Bonus);
                json.Property("identified", item.Identified);
                var knowledge = player.Memory.Find(item.Entry.Sign) as Knowledge;
                json.Property("known", knowledge != null && knowledge.ID == item.CLSID);
                json.EndObject();
            }
            json.EndArray();
            json.EndObject();
            return json.ToString();
        }

        public static PlayerSnapshot Capture(Player player)
        {
            return new PlayerSnapshot {
                Name = player.Name,
                HPCur = player.HPCur,
                HPMax = player.HPMax_Renamed,
                ItemCount = player.Items.Count,
                LayerID = player.LayerID,
                PosX = player.PosX,
                PosY = player.PosY,
                EffectCount = player.Effects.Count,
                ArmorClass = player.ArmorClass,
                DBMin = player.DBMin,
                DBMax = player.DBMax
            };
        }

        public void AssertMatches(PlayerSnapshot other, string label)
        {
            if (ArmorClass != other.ArmorClass || DBMin != other.DBMin || DBMax != other.DBMax) {
                throw new InvalidOperationException(string.Format(
                    "{0} equipment stats changed: armor {1} -> {2}, damage {3}-{4} -> {5}-{6}",
                    label, ArmorClass, other.ArmorClass, DBMin, DBMax, other.DBMin, other.DBMax));
            }
            if (Name != other.Name || HPCur != other.HPCur || HPMax != other.HPMax ||
                ItemCount != other.ItemCount || LayerID != other.LayerID ||
                PosX != other.PosX || PosY != other.PosY) {
                throw new InvalidOperationException(
                    label + " snapshot mismatch: " +
                    string.Format("name {0}/{1} hp {2}/{3} items {4}/{5} pos ({6},{7})/({8},{9})",
                        Name, other.Name, HPCur, other.HPCur, ItemCount, other.ItemCount,
                        PosX, PosY, other.PosX, other.PosY));
            }
        }
    }
}
