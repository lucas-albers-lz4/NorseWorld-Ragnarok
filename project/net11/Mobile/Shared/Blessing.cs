using NWR.Effects;
using NWR.Game.Types;
using NWR.Items;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record BlessingPrompt(Item Scroll, int Turn)
        : Choice("Read", Command.AimBlessing, Scroll.UID);

    sealed record BlessingTarget(BlessingPrompt Prompt, Item Item, int Type, ItemState State, int Count, string Label)
        : Choice(Label, Command.Bless, Prompt.Id, Item.UID);

    BlessingPrompt? pendingBlessing;

    static bool IsBlessing(Item item) =>
        item.Entry.Effects is [{ EffID: EffectID.eid_Blessing }];

    bool CurrentBlessing(BlessingPrompt prompt) => prompt.Turn == Turn && game.Player.Items.IndexOf(prompt.Scroll) >= 0 &&
        prompt.Scroll.UID == prompt.Id && CanRead(prompt.Scroll) && IsBlessing(prompt.Scroll);

    Panel AimBlessing(Choice choice)
    {
        if (choice is not BlessingPrompt read || !CurrentBlessing(read))
            return new("Inventory", "You cannot read this scroll now.");

        // Desktop consumes the source before the target is chosen. Exclude
        // that copy here, but defer reading until the player commits.
        var prompt = new BlessingPrompt(read.Scroll, Turn);
        pendingBlessing = prompt;
        var targets = Items(false).Where(i => i != read.Scroll && i.Owner == game.Player && i.Count > 0)
            .Select(i => new BlessingTarget(prompt, i, i.CLSID, i.State, i.Count,
                (i.Equipment && i.InUse ? "Equipped · " : "") + ItemName(i))).ToArray();
        return new(ItemName(read.Scroll), targets.Length == 0 ? "No other items in your pack." :
            "Choosing an item consumes this scroll and takes one turn. Close to cancel.", targets);
    }

    bool Bless(Choice choice)
    {
        if (choice is not BlessingTarget target || !ReferenceEquals(pendingBlessing, target.Prompt) ||
            !CurrentBlessing(target.Prompt) || target.Id != target.Prompt.Id) return false;
        var item = target.Item;
        if (game.Player.Items.IndexOf(item) < 0 || item.Owner != game.Player || item.Count == 0 ||
            item == target.Prompt.Scroll || item.UID != target.Target || item.CLSID != target.Type ||
            item.State != target.State || item.Count != target.Count) return false;

        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Item, item);
        if (!Effect.InitParams(EffectID.eid_Blessing, game.Player, target.Prompt.Scroll, InvokeMode.im_Use, ref ext))
            return false;
        pendingBlessing = null;
        game.DoPlayerAction(CreatureAction.caItemUse, target.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
