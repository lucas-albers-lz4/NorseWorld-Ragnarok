using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Tests.Integration;
using ZRLib.Core;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    public string HeroName => game.Player.Name;

    public void CreateHero(int id, string name)
    {
        if (id < (int)SysCreature.sc_First || id > (int)SysCreature.sc_Last)
            throw new ArgumentOutOfRangeException(nameof(id));
        name = name.Trim();
        if (name.Length > 20 || name.Any(char.IsControl)) throw new ArgumentException("Use up to 20 characters.");
        // A new engine prevents inventory, effects and quest state from carrying over.
        speaker = null;
        replies.Clear();
        ClearLanding();
        game.Dispose();
        game = HarnessBootstrap.Init(root, Language);
        ConfigureHost();
        MovementFeedback = "";
        GlobalVars.nwrHost.GameState = GameState.gsWorldGen;
        try {
            game.InitBegin();
            game.SelectHero(StaticData.dbSysCreatures[id].Sign, name);
            if (name.Length == 0) game.Player.RandomName();
        } finally {
            GlobalVars.nwrHost.GameState = GameState.gsDefault;
        }
        game.InitEnd();
        if (!Ready || game.Player.CurrentField == null || Turn != 0)
            throw new InvalidOperationException("Could not create a starting village.");
    }

    bool CanCast(int id)
    {
        if (!Ready || id < (int)EffectID.eid_First || id > (int)EffectID.eid_Last) return false;
        var rec = EffectsData.dbEffects[id];
        return game.Player.GetSkill(SkillID.Sk_Spellcasting) >= rec.LevReq && game.Player.MPCur >= rec.MPReq;
    }

    Panel Spellbook()
    {
        var spells = new List<Choice>();
        for (int id = (int)EffectID.eid_First; id <= (int)EffectID.eid_Last; id++) {
            if (!CanCast(id)) continue;
            var rec = EffectsData.dbEffects[id];
            spells.Add(new($"{BaseLocale.GetStr(rec.NameRS)} · {rec.MPReq} MP", Command.Aim, id));
        }
        var p = game.Player;
        var text = $"Spellcasting {p.GetSkill(SkillID.Sk_Spellcasting)} · MP {p.MPCur}/{p.MPMax}";
        if (spells.Count == 0) text += "\nNo spells available at your current skill and magic.";
        return new("Spells", text, spells.ToArray());
    }

    static Panel Compass(string title, Command action, int id) =>
        new(title, "Choose a direction", Enumerable.Range(0, 9).Where(i => i != 4)
            .Select(i => new Choice(Labels[i] + "  " + Actions[i], action, id, i)).ToArray());

    IEnumerable<NWCreature> Visible(bool adjacent, bool includeUndead = false)
    {
        var p = game.Player;
        var field = p.CurrentField;
        for (int i = 0; i < field.Creatures.Count; i++) {
            var c = field.Creatures[i];
            if (c == p || !field.IsValid(c.PosX, c.PosY)) continue;
            if (c.State != CreatureState.Alive && !(includeUndead && c.State == CreatureState.Undead)) continue;
            if (adjacent && !p.IsNear(c.Location)) continue;
            if (game.IsCreatureVisible(c, field.GetTile(c.PosX, c.PosY))) yield return c;
        }
    }

    string LocationLabel(NWCreature c)
    {
        int dx = c.PosX - game.Player.PosX, dy = c.PosY - game.Player.PosY;
        return $"{Labels[(Math.Sign(dy)+1)*3 + Math.Sign(dx)+1]}  {c.Name} · {c.PosX}, {c.PosY}";
    }

    EffectExt Parameters(int id)
    {
        var ext = new EffectExt();
        Effect.InitParams((EffectID)id, game.Player, null, InvokeMode.im_ItSelf, ref ext);
        return ext;
    }

    Panel Aim(int id)
    {
        if (!CanCast(id)) return Spellbook();
        var rec = EffectsData.dbEffects[id];
        string title = BaseLocale.GetStr(rec.NameRS);
        var ext = Parameters(id);
        if (ext.Valid) return new(title, $"Cost · {rec.MPReq} MP", new Choice("Cast", Command.Cast, id));
        if (ext.IsRequire(EffectParams.ep_Direction)) return Compass(title, Command.Cast, id);
        if (ext.IsRequire(EffectParams.ep_Creature)) {
            var targets = Visible(false, includeUndead: true).Select(c => new Choice(LocationLabel(c), Command.Cast, id, c.UID)).ToArray();
            return new(title, targets.Length == 0 ? "No visible targets." : "Choose a creature", targets);
        }
        if (ext.IsRequire(EffectParams.ep_Item))
            return new(title, "Choose an item", Items(false).Select(i => new Choice(ItemName(i), Command.Cast, id, i.UID)).ToArray());
        return new(title, "This target type is not available yet.");
    }

    bool Cast(Choice choice)
    {
        if (!CanCast(choice.Id)) return false;
        var ext = Parameters(choice.Id);
        int target = choice.Target;
        if (ext.IsRequire(EffectParams.ep_Direction)) {
            if ((uint)target >= Moves.Length || target == 4) return false;
            ext.SetParam(EffectParams.ep_Direction, Moves[target]);
        } else if (ext.IsRequire(EffectParams.ep_Creature)) {
            var c = Visible(false, includeUndead: true).FirstOrDefault(c => c.UID == target);
            if (c == null) return false;
            ext.SetParam(EffectParams.ep_Creature, c);
        } else if (ext.IsRequire(EffectParams.ep_Item)) {
            var item = Items(false).FirstOrDefault(i => i.UID == target);
            if (item == null) return false;
            ext.SetParam(EffectParams.ep_Item, item);
        }
        if (!ext.Valid) return false;
        // Commit mana and a turn only after the player finishes targeting.
        game.DoPlayerAction(CreatureAction.caSpellUse, choice.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }

    Panel Neighbors()
    {
        replies.Clear();
        var list = Visible(true).Where(c => c.Brain is SentientBrain)
            .Select(c => new Choice(LocationLabel(c), Command.Speaker, c.UID)).ToArray();
        return new("Talk", list.Length == 0 ? "Stand beside someone to talk." : "Choose a neighbor", list);
    }

    // A delayed tap on a previous topic must not invoke the new reply
    // occupying the same row (e.g. accepting Eitri's trade).
    readonly Dictionary<int, TopicEntry> replies = [];
    int nextReplyId;
    NWCreature? speaker;

    Panel Conversations(int id)
    {
        speaker = Visible(true).FirstOrDefault(c => c.UID == id);
        if (speaker?.Brain is not SentientBrain brain) return Neighbors();
        var options = new List<Choice>();
        var dialog = brain.Dialog;
        for (int i = 0; i < (dialog?.ConversationsCount ?? 0); i++) {
            var conversation = dialog!.GetConversation(i);
            AddTopic(options, conversation.GetTopic(0), conversation.Name);
        }
        return new(speaker.Name, options.Count == 0 ? "Nothing to say." : "Choose a topic", options.ToArray());
    }

    void AddTopic(List<Choice> options, TopicEntry? topic, string label)
    {
        if (topic == null || speaker == null || !DialogScript.Check(speaker, game.Player, topic.Condition)) return;
        int id = nextReplyId++;
        options.Add(new(Expand(label), Command.Topic, speaker.UID, id));
        replies.Add(id, topic);
    }

    string Expand(string text) => (text ?? "").Replace("#player#", game.Player.Name)
        .Replace("#self#", speaker!.Name).Replace("@", "");

    Panel Reply(Choice choice)
    {
        if (speaker == null || choice.Id != speaker.UID || !Visible(true).Contains(speaker) ||
            !replies.TryGetValue(choice.Target, out var topic)) return Neighbors();
        replies.Clear();
        var brain = speaker.Brain;
        if (!DialogScript.Check(speaker, game.Player, topic.Condition) ||
            !DialogScript.Check(speaker, game.Player, topic.Action)) return new(speaker.Name, "Nothing to say.");
        var answer = Expand(topic.Answer);
        ((HeadlessHost)GlobalVars.nwrHost).Messages.Add(speaker.Name + " · " + answer);
        var options = new List<Choice>();
        if (speaker.State == CreatureState.Alive && speaker.Brain == brain) {
            for (int i = 0; i < topic.TopicsCount; i++) {
                var next = topic.GetTopic(i);
                AddTopic(options, next, next.Phrase);
            }
            options.Add(new("Other topics", Command.Speaker, speaker.UID));
        }
        return new(speaker.Name, answer, options.ToArray());
    }
}
