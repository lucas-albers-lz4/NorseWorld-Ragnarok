using NWR.Game.Types;
using NWR.Effects;
using ZRLib.Core;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    Choice? pinned;
    public Choice Quick
    {
        get {
            if (pinned is { Command: Command.Aim } spell) {
                if (!CanCast(spell.Id))
                    return new(L("Spells", "Магия"), Command.Spells);
                var rec = EffectsData.dbEffects[spell.Id];
                return spell with { Label = BaseLocale.GetStr(rec.NameRS) };
            }
            var item = Items(false).FirstOrDefault(i => pinned == null
                ? i.Kind == ItemKind.ik_Food : i.UID == pinned.Id);
            return item == null ? new(L("Shortcuts", "Быстрый доступ"), Command.Inventory)
                : new(ItemName(item), Command.Item, item.UID);
        }
    }

    public string QuickLabel => Quick is { Command: Command.Item } q && Items(false).FirstOrDefault(i => i.UID == q.Id) is { } it
        ? it.Kind switch {
            ItemKind.ik_Food => L("Eat", "Еда"),
            ItemKind.ik_Potion => L("Drink", "Пить"),
            ItemKind.ik_Scroll => L("Read", "Читать"),
            ItemKind.ik_Wand => L("Wand", "Жезл"),
            _ => L("Gem", "Луч")
        } : Quick.Command == Command.Aim ? L("Cast", "Чары") : L("Pin", "Выбор");

    public int[] Icon(string name)
    {
        var item = name == "quick" && Quick.Command == Command.Item
            ? Items(false).FirstOrDefault(i => i.UID == Quick.Id) : null;
        return Sprites.Get("items/" + (item?.Entry.ImageName ?? name)) ??
            Sprites.Get("items/Scroll")!;
    }

    public Choice? Shortcut(Choice entry)
    {
        if (ChoosingLanding || !Ready)
            return null;
        if (entry.Command == Command.Aim) {
            if (!CanCast(entry.Id))
                return null;
            // Listing a spell must not invoke its engine parameter check.
            var effect = EffectsData.dbEffects[entry.Id];
            return effect.ReqParams.Empty && EffectsData.dbEffectProcs[entry.Id].Check == null ?
                new(L("Cast", "Применить"), Command.Cast, entry.Id) :
                entry with { Label = L("Aim", "Цель") };
        }
        if (entry.Command != Command.Item)
            return null;
        var item = Items(false).FirstOrDefault(i => i.UID == entry.Id);
        if (item == null || game.Player.Blindness || game.Player.RestrictedForm)
            return null;
        if (RayWandOption(item) is { } wand)
            return wand;
        if (CanAimGem(item))
            return new(L("Aim", "Цель"), Command.AimGem, item.UID);
        if (item.InUse || item.Count <= 0)
            return null;
        if (item.Kind == ItemKind.ik_Food)
            return new(L("Eat", "Съесть"), Command.Use, item.UID);
        if (!item.Identified)
            return null;
        if (item.Kind == ItemKind.ik_Potion)
            return new(L("Drink", "Пить"), Command.Use, item.UID);
        if (CanRead(item) && UntargetedScroll(item))
            return new ReadScroll(item, Turn);
        return null;
    }

    public void Pin(Choice entry)
    {
        if (Shortcut(entry) != null)
            pinned = entry;
    }
}
