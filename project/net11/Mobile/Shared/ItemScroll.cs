using NWR.Effects;
using NWR.Game.Types;
using NWR.Items;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record ItemScrollPrompt(Item Scroll, int Turn, EffectID Effect)
        : Choice(L("Read", "Прочитать"), Command.AimItemScroll, Scroll.UID);

    sealed record ItemScrollTarget(ItemScrollPrompt Prompt, Item Item, int Type, ItemState State, int Count, int Bonus, string Label)
        : Choice(Label, Command.ApplyItemScroll, Prompt.Id, Item.UID);

    ItemScrollPrompt? pendingItemScroll;

    static bool IsItemScroll(Item item) =>
        item.Entry.Effects is [{ EffID: EffectID.eid_Blessing or EffectID.eid_Enchantment or EffectID.eid_Identify or EffectID.eid_Recharging }];

    bool CurrentItemScroll(ItemScrollPrompt prompt) => prompt.Turn == Turn && game.Player.Items.IndexOf(prompt.Scroll) >= 0 &&
        prompt.Scroll.UID == prompt.Id && CanRead(prompt.Scroll) && IsItemScroll(prompt.Scroll) &&
        prompt.Scroll.Entry.Effects[0].EffID == prompt.Effect;

    Panel AimItemScroll(Choice choice)
    {
        if (choice is not ItemScrollPrompt read || !CurrentItemScroll(read))
            return new(L("Inventory", "Вещи"), L("You cannot read this scroll now.", "Сейчас нельзя прочитать этот свиток."));

        // Desktop consumes the source before the target is chosen. Exclude
        // that copy here, but defer reading until the player commits.
        var prompt = new ItemScrollPrompt(read.Scroll, Turn, read.Effect);
        pendingItemScroll = prompt;
        var targets = Items(false).Where(i => i != read.Scroll && i.Owner == game.Player && i.Count > 0)
            .Select(i => new ItemScrollTarget(prompt, i, i.CLSID, i.State, i.Count, i.Bonus,
                (i.Equipment && i.InUse ? L("Equipped · ", "Снаряжено · ") : "") + ItemName(i))).ToArray();
        return new(ItemName(read.Scroll), targets.Length == 0 ? L("No other items in your pack.", "В рюкзаке нет других предметов.") :
            L("Choosing an item consumes this scroll and takes one turn. Close to cancel.",
                "Выбрав предмет, вы потратите свиток и один ход. Чтобы отменить, закройте окно."), targets);
    }

    bool ApplyItemScroll(Choice choice)
    {
        if (choice is not ItemScrollTarget target || !ReferenceEquals(pendingItemScroll, target.Prompt) ||
            !CurrentItemScroll(target.Prompt) || target.Id != target.Prompt.Id) return false;
        var item = target.Item;
        if (game.Player.Items.IndexOf(item) < 0 || item.Owner != game.Player || item.Count == 0 ||
            item == target.Prompt.Scroll || item.UID != target.Target || item.CLSID != target.Type ||
            item.State != target.State || item.Count != target.Count || item.Bonus != target.Bonus) return false;

        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Item, item);
        if (!Effect.InitParams(target.Prompt.Effect, game.Player, target.Prompt.Scroll, InvokeMode.im_Use, ref ext))
            return false;
        pendingItemScroll = null;
        game.DoPlayerAction(CreatureAction.caItemUse, target.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
