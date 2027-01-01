using NWR.Game.Types;
using NWR.Creatures;
using NWR.Game;
using NWR.Harness;
using NWR.Items;
using NWR.Effects;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Mobile;

public enum Command
{
    Heroes, Create, Spells, Aim, Cast, Shoot, Fire, Talk, Speaker, Topic,
    Inventory, Actions, Character, Menu, Ground, Item, Journal, Help,
    ConfirmRestart, ConfirmLoad, ConfirmSave, Save, Load, Diagnostics, ExportReport, ConfirmExport, ExportSave, Inspect, InspectMap,
    PickUp, Drop, Equip, Remove, Use, Wait, LandingRow, Land, AimOrb, ConfirmOrb, ConfirmBackfire, UseOrb, DrinkGround, Stairs, Read, ScrollUnavailable, AimGem, UseGem, HoleWarning, Dig, AimPick, Buy, Sell, Pay, AimShip, LaunchShip, AimItemScroll, ApplyItemScroll, EnterWish, Wish, AimOcarina, PlayOcarina, Melee, ConfirmMelee, Attack, ConfirmGjall, SoundGjall, AimWand, FireWand,
    EatBody, RestoreGround, Step, DirectionsPanel, AimedShot
}

public record Choice(string Label, Command Command, int Id = 0, int Target = -1)
{
    public bool OpensPanel => Command is Command.DirectionsPanel or Command.HoleWarning or Command.LandingRow or Command.Inventory or Command.Actions or Command.Character or
        Command.Menu or Command.Ground or Command.Item or Command.Journal or Command.Help or Command.Diagnostics or Command.ConfirmExport or Command.Inspect or Command.InspectMap or
        Command.ConfirmLoad or Command.ConfirmRestart or Command.ConfirmSave or
        Command.Heroes or Command.Spells or Command.Aim or Command.AimShip or Command.AimPick or Command.AimWand or Command.AimGem or Command.AimOrb or Command.ConfirmOrb or Command.ConfirmBackfire or Command.Shoot or
        Command.Talk or Command.Speaker or Command.Topic or Command.ScrollUnavailable or Command.AimItemScroll or Command.EnterWish or Command.AimOcarina or Command.Melee or Command.ConfirmMelee or Command.ConfirmGjall;
}
public record Panel(string Title, string Text, params Choice[] Choices);

public sealed partial class Midgard
{
    public static readonly Choice[] Toolbar = [
        new("Inventory", Command.Inventory), new("Actions", Command.Actions),
        new("Spells", Command.Spells), new("Character", Command.Character), new("Menu", Command.Menu)
    ];

    IEnumerable<Item> Items(bool ground)
    {
        var p = game.Player;
        // Desktop Inventory treats the whole shop floor as stock. On load
        // the item owner can be the field, so check the building instead.
        if (ground && CurrentShop() != null) yield break;
        var list = ground ? p.CurrentField.Items : p.Items;
        for (int i = 0; i < list.Count; i++) {
            var item = list[i];
            if (!ground || (item.PosX == p.PosX && item.PosY == p.PosY)) yield return item;
        }
    }

    static bool HeldRestoration(Item item) => item.InUse && item.Entry.Sign == "Wand_Restoration";

    bool CanDrinkGround(Item item) => game.Player.RestrictedForm && item.Owner == game.Player.CurrentField &&
        item.Entry.Sign == "Potion_Transformation" && item.Location.Equals(game.Player.Location);

    sealed record Meal(Item Body, int Turn, string? GroundName = null)
        : Choice(GroundName == null ? L("Eat", "Съесть") : L("Eat · ", "Съесть · ") + GroundName, Command.EatBody, Body.UID);

    sealed record GroundWand(Item Wand, int Turn, int Charges, string Name)
        : Choice(L("Use wand · ", "Применить жезл · ") + Name, Command.RestoreGround, Wand.UID);

    sealed record Shot(Item Weapon, Item Projectile, int Turn, int Direction)
        : Choice(Labels[Direction] + "  " + L(Actions[Direction], RussianActions[Direction]), Command.Fire, Weapon.UID, Direction);

    sealed record GemRay(Item Gem, int Turn, int Direction)
        : Choice(Labels[Direction] + "  " + L(Actions[Direction], RussianActions[Direction]), Command.UseGem, Gem.UID, Direction);

    bool CanAimGem(Item item) => Ready && !ChoosingLanding && !game.Player.RestrictedForm &&
        item.Entry.Sign == "BlackGem" && item.Owner == game.Player && item.Count > 0;

    sealed record ReadScroll(Item Scroll, int Turn) : Choice(L("Read", "Прочитать"), Command.Read, Scroll.UID);

    bool CanRead(Item item) => Ready && !ChoosingLanding && !game.Player.RestrictedForm &&
        item.Kind == ItemKind.ik_Scroll && item.EquipmentKind == BodypartType.bp_None &&
        item.Owner == game.Player && item.Count > 0;

    static bool UntargetedScroll(Item item)
    {
        // Empty parameters alone don't guarantee that an effect won't open a modal.
        if (item.Entry.Effects is not [{ EffID: var id }] ||
            id is not (EffectID.eid_Cartography or EffectID.eid_Knowledge or
                       EffectID.eid_Recall or EffectID.eid_TimeStop or EffectID.eid_Transport or EffectID.eid_Traveling)) return false;
        return EffectsData.dbEffects[(int)id].ReqParams.Empty && EffectsData.dbEffectProcs[(int)id].Check == null;
    }

    string ItemName(Item item) => item.GetName(game.Player.Blindness);
    string LoadLabel => $"{L("Weight", "Вес")} {game.Player.TotalWeight:0.##} / {game.Player.MaxItemsWeight:0.##}";

    // Only the current warning's action may confirm this exact orb and victim.
    sealed record RiskyBanishment(Item Orb, NWCreature Victim, int Turn)
        : Choice(L("Use anyway", "Всё равно применить"), Command.UseOrb, Orb.UID, Victim.UID);
    RiskyBanishment? warning;

    sealed record StairMove(Gate Gate, int Turn, bool Up, bool Hole = false, bool NeedsRope = false)
        : Choice(Up ? L("Go up", "Подняться") : L("Go down", "Спуститься"), NeedsRope ? Command.HoleWarning : Command.Stairs);

    sealed record Descent(StairMove Move) : Choice(L("Descend anyway", "Всё равно спуститься"), Command.Stairs);
    Descent? pendingDescent;

    StairMove? CurrentStairs()
    {
        var p = game.Player;
        var field = p.CurrentField;
        if (!Ready || ChoosingLanding || !p.Movements.HasIntersect(Movements.mkWalk, Movements.mkFly)) return null;
        // The well has one surface entrance and no matching gate below.
        if (p.LayerID == GlobalVars.Layer_MimerWell)
            return game.MimerWellEntrance is Gate entrance ? new(entrance, Turn, true) : null;
        if (field.FindGate(p.PosX, p.PosY) is not Gate gate) return null;
        return field.GetTile(p.PosX, p.PosY).ForeBase switch {
            PlaceID.pid_Well when field.LandID == GlobalVars.Land_MimerRealm &&
                gate.TargetLayer == GlobalVars.Layer_MimerWell => new(gate, Turn, false),
            PlaceID.pid_HoleUp => new(gate, Turn, true, true, !p.CanClimbHole),
            PlaceID.pid_HoleDown => new(gate, Turn, false, true, !p.CanClimbHole),
            PlaceID.pid_StairsUp or PlaceID.pid_GStairsUp => new(gate, Turn, true),
            PlaceID.pid_StairsDown or PlaceID.pid_GStairsDown => new(gate, Turn, false),
            _ => null
        };
    }

    static string ClassLabel(int id)
    {
        var hero = StaticData.dbSysCreatures[id];
        return L(hero.Sign, BaseLocale.GetStr(hero.Name));
    }

    public Panel Open(Choice choice, bool hasSave)
    {
        warning = null;
        pendingLaunch = null;
        pendingItemScroll = null;
        pendingWish = null;
        pendingOcarina = null;
        pendingAttack = null;
        pendingHorn = null;
        pendingWand = null;
        pendingDescent = null;
        if (choice.Command != Command.Topic) replies.Clear();
        if (Dead && choice.Command is not (Command.Menu or Command.ConfirmLoad or Command.ConfirmExport
            or Command.Heroes or Command.ConfirmRestart or Command.Help or Command.Diagnostics or Command.Journal))
            return new(L("Game over", "Игра окончена"), Message);
        if (ChoosingLanding && !Dead) return LandingOptions(choice);
        var p = game.Player;
        var options = new List<Choice>();
        switch (choice.Command) {
            case Command.DirectionsPanel:
                return new(L("Move", "Идти"), "", Enumerable.Range(0, 9)
                    .Select(i => new Choice(DirectionNames[i], Command.Step, i)).ToArray());
            case Command.Heroes:
                for (var i = SysCreature.sc_First; i <= SysCreature.sc_Last; i++)
                    options.Add(new(ClassLabel((int)i), Command.ConfirmRestart, (int)i));
                return new(L("Choose a hero", "Выберите героя"), L("Choose a class to generate a new world. Conjurers start with a spell.", "Выберите класс, чтобы создать новый мир. Фокусник уже знает одно заклинание."), options.ToArray());
            case Command.Spells: return Spellbook();
            case Command.Aim: return Aim(choice.Id);
            case Command.Shoot:
                if (!p.TryPrepareShot(out var weapon, out var projectile, out var kind, out var error))
                    return new(L("Shoot", "Стрелять"), BaseLocale.GetStr(error));
                for (int i = 0; i < Moves.Length; i++)
                    if (i != 4) options.Add(new Shot(weapon, projectile, Turn, i));
                return new(kind == AttackKind.Throw ? L("Throw", "Бросить") : L("Shoot", "Стрелять"),
                    L($"Choose a direction for {ItemName(projectile)}.", $"Выберите направление для предмета «{ItemName(projectile)}»."), options.ToArray());
            case Command.ConfirmGjall: return ConfirmGjall(choice);
            case Command.Melee: return Melee();
            case Command.ConfirmMelee: return ConfirmMelee(choice);
            case Command.Talk: return Neighbors();
            case Command.Speaker: return Conversations(choice.Id);
            case Command.Topic: return Reply(choice);
            case Command.Inventory:
                options.Add(new(CurrentShop() != null ? L("Shop", "Лавка") : $"{L("On the ground", "На земле")} · {Items(true).Count()}", Command.Ground));
                foreach (var item in Items(false).OrderByDescending(i => i.Equipment && i.InUse)) {
                    string prefix = item.Equipment && item.InUse ? L("Equipped · ", "Снаряжено · ") : "";
                    options.Add(new(prefix + ItemName(item), Command.Item, item.UID));
                }
                return new(L("Inventory", "Вещи"), LoadLabel, options.ToArray());
            case Command.Item:
                var selected = Items(false).FirstOrDefault(i => i.UID == choice.Id);
                if (selected == null) return new(L("Inventory", "Вещи"), L("This item is no longer in your pack.", "Этого предмета больше нет в рюкзаке."));
                string info = $"{L("Weight", "Вес")} {selected.Weight:0.##}   ·   {LoadLabel}";
                if (RayWandOption(selected) is { } wand) options.Add(wand);
                if (CanAimGem(selected)) options.Add(new(L("Aim ray", "Направить луч"), Command.AimGem, choice.Id));
                if (ActiveShip(selected)) return new(ItemName(selected), info + "\nSailing. Move onto land to disembark.");
                if (ShipOption(selected) is { } ship) options.Add(ship);
                if (WishOption(selected) is { } wish) options.Add(wish);
                if (OcarinaOption(selected) is { } tune) options.Add(tune);
                if (HornOption(selected) is { } horn) options.Add(horn);
                AddDigChoices(selected, options);
                if (selected.Equipment && selected.InUse) {
                    if (HeldRestoration(selected)) options.Add(new(L("Use wand", "Применить жезл"), Command.Use, choice.Id));
                    if (!p.RestrictedForm) options.Add(new(L("Remove", "Снять"), Command.Remove, choice.Id));
                } else {
                    if (selected.Entry.Sign == "ImprisoningOrb") options.Add(new(L("Use orb", "Применить сферу"), Command.AimOrb, choice.Id));
                    if (p.CanEatBody(selected)) options.Add(new Meal(selected, Turn));
                    if (selected.Kind == ItemKind.ik_Food) options.Add(new(L("Eat", "Съесть"), Command.Use, choice.Id));
                    if (selected.Kind == ItemKind.ik_Potion) options.Add(new(L("Drink", "Выпить"), Command.Use, choice.Id));
                    // Keep masked scrolls indistinguishable until the player tries to read one.
                    if (CanRead(selected)) {
                        if (UntargetedScroll(selected)) options.Add(new ReadScroll(selected, Turn));
                        else if (IsItemScroll(selected)) options.Add(new ItemScrollPrompt(selected, Turn, selected.Entry.Effects[0].EffID));
                        else if (p.Blindness || !selected.Identified) options.Add(new(L("Read", "Прочитать"), Command.ScrollUnavailable));
                        else info += "\nReading this scroll isn’t supported here yet.";
                    }
                    if (p.CanBeUsed(selected)) options.Add(new(L("Equip", "Надеть"), Command.Equip, choice.Id));
                    else if (selected.Equipment) info += "\nCannot equip now. Check your occupied slots.";
                    if (CurrentShop() is Building shop) {
                        if (CanOffer(selected)) options.Add(Quote(shop, Command.Sell, selected));
                    } else options.Add(new(L("Drop", "Бросить на землю"), Command.Drop, choice.Id));
                }
                return new(ItemName(selected), info, options.ToArray());
            case Command.ScrollUnavailable:
                return new(L("Cannot read", "Прочитать нельзя"), L("Reading this scroll isn’t supported here yet. You keep the scroll and your turn.", "Этот свиток пока нельзя прочитать. Свиток и ход сохранены."));
            case Command.EnterWish: return EnterWish(choice);
            case Command.AimItemScroll: return AimItemScroll(choice);
            case Command.AimShip: return AimShip(choice);
            case Command.AimOcarina: return AimOcarina(choice);
            case Command.AimPick: return AimPick(choice);
            case Command.AimWand: return AimWand(choice);
            case Command.AimGem:
                var gem = Items(false).FirstOrDefault(i => i.UID == choice.Id && CanAimGem(i));
                if (gem == null) return new(L("Inventory", "Вещи"), L("You cannot aim this item now.", "Сейчас нельзя прицелиться этим предметом."));
                for (int i = 0; i < Moves.Length; i++)
                    if (i != 4) options.Add(new GemRay(gem, Turn, i));
                return new(ItemName(gem), L("Choose a direction to fire the ray and keep the gem.", "Выберите направление луча. Камень останется у вас."), options.ToArray());
            case Command.AimOrb:
                var orb = Items(false).FirstOrDefault(i => i.UID == choice.Id && i.Entry.Sign == "ImprisoningOrb");
                if (orb == null) return new(L("Inventory", "Вещи"), L("This item is no longer in your pack.", "Этого предмета больше нет в рюкзаке."));
                foreach (var c in Visible(false, includeUndead: true))
                    options.Add(new(LocationLabel(c), EffectsFactory.OrbBackfires(p, c)
                        ? Command.ConfirmBackfire : Command.UseOrb, orb.UID, c.UID));
                options.Add(new(L("Yourself", "Себя"), Command.ConfirmOrb, orb.UID));
                return new(ItemName(orb), L("Choose whom to banish", "Выберите, кого изгнать"), options.ToArray());
            case Command.ConfirmBackfire:
                var source = Items(false).FirstOrDefault(i => i.UID == choice.Id && i.Entry.Sign == "ImprisoningOrb");
                var victim = Visible(false, includeUndead: true).FirstOrDefault(c => c.UID == choice.Target);
                if (source == null || victim == null || !EffectsFactory.OrbBackfires(p, victim))
                    return new(L("Imprisoning Orb", "Сфера заточения"), L("Select the orb and target again.", "Выберите сферу и цель заново."));
                warning = new RiskyBanishment(source, victim, Turn);
                return new(L("Risk the Orb?", "Рискнуть и применить сферу?"), BaseLocale.GetStr(RS.rs_OrbBackfireWarning), warning);
            case Command.ConfirmOrb:
                return new(L("Enter Vanaheim?", "Войти в Ванахейм?"), L("You will be sent to the same place as the prisoners.", "Вы попадёте туда же, куда отправились пленники."),
                    new Choice(L("Enter Vanaheim", "Войти в Ванахейм"), Command.UseOrb, choice.Id, p.UID));
            case Command.Ground:
                if (CurrentShop() is Building store) return ShopPanel(store);
                foreach (var item in Items(true)) {
                    if (CanDrinkGround(item)) options.Add(new(L("Drink · ", "Выпить · ") + ItemName(item), Command.DrinkGround, item.UID));
                    else if (!p.RestrictedForm) options.Add(new(L("Pick up · ", "Поднять · ") + ItemName(item), Command.PickUp, item.UID));
                    if (p.CanEatBody(item)) options.Add(new Meal(item, Turn, ItemName(item)));
                    if (p.CanRestoreFromGround(item)) options.Add(new GroundWand(item, Turn, item.Bonus, ItemName(item)));
                }
                if (p.RestrictedForm && options.Count == 0)
                    return new(L("On the ground", "На земле"), p.Entry.Sign == "Faleryn"
                        ? L("This form cannot pick up items. Use a charged restoration wand in hand or on your tile to change back.", "В этом облике нельзя поднимать вещи. Примените заряженный жезл восстановления в руке или на своей клетке.")
                        : L("This form cannot pick up items. Use the wand in Inventory to change back.", "В этом облике нельзя поднимать вещи. Чтобы вернуть прежний облик, примените жезл в разделе «Вещи»."));
                return new(L("On the ground", "На земле"), options.Count == 0 ? L("Nothing here to pick up.", "Здесь нечего поднимать.") : LoadLabel, options.ToArray());
            case Command.HoleWarning:
                if (choice is not StairMove { NeedsRope: true } hole || hole != CurrentStairs())
                    return new(L("Passage", "Проход"), L("This passage has changed.", "Проход изменился."));
                if (hole.Up) return new(L("Go up", "Подняться"), BaseLocale.GetStr(RS.rs_NoRope));
                pendingDescent = new Descent(hole);
                return new(L("Go down?", "Спуститься?"), BaseLocale.GetStr(RS.rs_DescendWithoutRope), pendingDescent);
            case Command.Actions:
                if (CurrentStairs() is { } stairs) options.Add(stairs);
                AddResumeDigChoices(options);
                options.AddRange([new(L("Talk", "Поговорить"), Command.Talk), new(L("Shoot", "Стрелять"), Command.Shoot), new(L("Melee attack", "Удар"), Command.Melee),
                    new(L("Inspect terrain", "Осмотреть местность"), Command.InspectMap), new(CurrentShop() != null ? L("Shop", "Лавка") : L("Pick up", "Поднять"), Command.Ground),
                    new(L("Move", "Идти"), Command.DirectionsPanel), new(L("Wait one turn", "Пропустить ход"), Command.Wait), new(L("Recent messages", "Последние сообщения"), Command.Journal)]);
                return new(L("Actions", "Действия"), $"{L("Turn", "Ход")} {Turn}   ·   {Position}", options.ToArray());
            case Command.Inspect: return Inspect(choice.Id, choice.Target);
            case Command.InspectMap: return InspectMap();
            case Command.Character: return Character();
            case Command.Journal:
                return new(L("Recent messages", "Последние сообщения"), string.Join("\n\n",
                    ((HeadlessHost)GlobalVars.nwrHost).Messages.TakeLast(12).Reverse()));
            case Command.Menu:
                if (Dead) options.Add(new(L("Recent messages", "Последние сообщения"), Command.Journal));
                else options.Add(new(L("Save game", "Сохранить игру"), hasSave ? Command.ConfirmSave : Command.Save));
                if (hasSave) options.Add(new(L("Load game", "Загрузить игру"), Command.ConfirmLoad));
                if (hasSave) options.Add(new(L("Export manual save", "Скачать сохранение"), Command.ConfirmExport));
                options.Add(new(L("New game", "Новая игра"), Command.Heroes));
                options.Add(new(L("Help", "Помощь"), Command.Help));
                options.Add(new(L("Diagnostics", "Диагностика"), Command.Diagnostics));
                return new(L("Game menu", "Меню игры"), (Dead ? L("Game over · ", "Игра окончена · ") : $"{L("Turn", "Ход")} {Turn} · ") + (hasSave ? L("Manual save available", "Есть ручное сохранение") : L("No manual save yet", "Нет ручного сохранения")), options.ToArray());
            case Command.ConfirmExport:
                return new(L("Export manual save?", "Скачать сохранение?"), L("Copy your manual save to a ZIP file. This includes your character, journal and world. Progress since your last manual save is excluded.", "В ZIP-файл войдут герой, журнал и мир на момент последнего ручного сохранения. Более поздние события в него не попадут."),
                    new Choice(L("Export ZIP", "Скачать ZIP"), Command.ExportSave));
            case Command.Diagnostics:
                return new(L("Diagnostics", "Диагностика"), L("Export a text file with the build, location, character status and recent messages. Messages may include your hero name. Review before sharing. No save is included.", "В текстовый отчёт войдут версия игры, местоположение, состояние героя и последние сообщения. Проверьте отчёт перед отправкой. Сообщения могут содержать имя героя. Сохранение в отчёт не входит."),
                    new Choice(L("Export report", "Скачать отчёт"), Command.ExportReport));
            case Command.ConfirmRestart:
                return new(L("Start as ", "Начать игру за класс «") + ClassLabel(choice.Id) + L("?", "»?"),
                    L("Enter a name or leave it blank for a random one. Starting replaces the autosave and keeps your manual save.", "Введите имя или оставьте поле пустым для случайного имени. Новая игра заменит автосохранение. Ручное сохранение останется."),
                    new Choice(L("Start new game", "Начать новую игру"), Command.Create, choice.Id));
            case Command.ConfirmSave:
                return new(L("Replace manual save?", "Заменить ручное сохранение?"), L($"Save turn {Turn} over your previous manual save.", $"Сохранить ход {Turn} вместо предыдущего ручного сохранения."),
                    new Choice(L("Replace save", "Заменить сохранение"), Command.Save));
            case Command.ConfirmLoad:
                return new(L("Load manual save?", "Загрузить ручное сохранение?"), L("This replaces the current autosave with your manual save.", "Ручное сохранение заменит текущее автосохранение."),
                    new Choice(L("Load saved game", "Загрузить сохранение"), Command.Load));
            case Command.Help:
                return new(L("How to play", "Как играть"), L("Gold corners mark your character. Tap to walk, tap again to stop. Hold to inspect. Use Actions → Move for single steps. Tap a highlighted target or path to fire. Use ★ to pin a shortcut for this session. Tap a food warning to open Inventory. Wait passes one turn.\n\nInventory lets you equip, remove or drop gear. Actions lets you pick up items, shoot in a direction or talk to an adjacent neighbor. Spells lists magic you can cast. Close the targeting panel to cancel. Browsing costs no turns.\n\nProgress saves automatically on this device. Use Save game to keep one separate checkpoint before restarting.",
                    "Золотые уголки отмечают героя. Нажмите для движения, ещё раз для остановки. Удерживайте для осмотра. «Действия → Идти» — один шаг. Нажмите на цель или луч для выстрела. ★ закрепляет действие до конца сеанса. Предупреждение о голоде открывает вещи. «Ждать» пропускает ход.\n\nВ разделе «Вещи» можно надеть, снять или выбросить предмет. В разделе «Действия» можно поднять вещи, выстрелить или поговорить с соседом. В разделе «Магия» собраны заклинания. Чтобы отменить прицеливание, закройте панель. Просмотр не тратит ход.\n\nИгра сохраняется на этом устройстве автоматически. Перед началом новой игры можно отдельно сохранить текущую с помощью команды «Сохранить игру»."));
            default: throw new ArgumentOutOfRangeException(nameof(choice));
        }
    }

    public bool Perform(Choice choice, string input = "")
    {
        if (ChoosingLanding) return Land(choice);
        if (!Ready) return false;
        if (choice.Command == Command.Land) return false;
        MovementFeedback = "";
        if (choice.Command is Command.Buy or Command.Sell or Command.Pay) return Trade(choice);
        if (choice.Command == Command.ApplyItemScroll) return ApplyItemScroll(choice);
        if (choice.Command == Command.LaunchShip) return LaunchShip(choice);
        if (choice.Command == Command.Wish) return MakeWish(choice, input);
        if (choice.Command == Command.PlayOcarina) return PlayOcarina(choice);
        if (choice.Command == Command.FireWand) return FireWand(choice);
        if (choice.Command == Command.SoundGjall) return SoundGjall(choice);
        if (choice.Command == Command.Attack) return Attack(choice);
        if (choice.Command == Command.Dig) return Dig(choice);
        if (choice.Command == Command.Stairs) {
            var move = CurrentStairs();
            if (move == null) return false;
            if (move.NeedsRope) {
                if (move.Up || pendingDescent?.Move != move || !ReferenceEquals(choice, pendingDescent)) return false;
            } else if (choice is not StairMove direct || direct != move) return false;
            pendingDescent = null;
            game.RequestVerticalMove(move.Up ? Directions.DtZenith : Directions.DtNadir,
                (_, accept) => { if (move.NeedsRope) accept(); });
            game.ProcessGameStep(delayForcedTurn: false);
            return true;
        }
        if (choice.Command == Command.Cast) return Cast(choice);
        if (choice.Command == Command.Fire) {
            if (choice is not Shot shot || shot.Turn != Turn || shot.Direction != choice.Target ||
                !game.Player.TryPrepareShot(out var weapon, out var projectile, out _, out _) ||
                weapon != shot.Weapon || projectile != shot.Projectile || shot.Id != weapon.UID) return false;
            game.DoPlayerAction(CreatureAction.caAttackShoot, Moves[choice.Target]);
            game.ProcessGameStep(delayForcedTurn: false);
            return true;
        }
        if (choice.Command == Command.Step && (uint)choice.Id < 9) { Act(choice.Id); return true; }
        if (choice is TargetShot aimed) return FireAt(aimed);
        if (choice.Command == Command.Wait) { Act(4); return true; }
        bool ground = choice.Command is Command.PickUp or Command.DrinkGround or Command.RestoreGround ||
            choice is Meal { Command: Command.EatBody, GroundName: not null };
        var item = Items(ground).FirstOrDefault(i => i.UID == choice.Id);
        if (item == null) return false;
        var p = game.Player;
        if (choice.Command == Command.UseGem) {
            if (choice is not GemRay ray || ray.Gem != item || ray.Turn != Turn ||
                ray.Direction != choice.Target || !CanAimGem(item)) return false;
            var ext = new EffectExt();
            ext.SetParam(EffectParams.ep_Direction, Moves[ray.Direction]);
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID, ext);
            game.ProcessGameStep(delayForcedTurn: false);
            return true;
        }
        if (choice.Command == Command.UseOrb) {
            if (item.Entry.Sign != "ImprisoningOrb") return false;
            var target = choice.Target == p.UID ? p : Visible(false, includeUndead: true).FirstOrDefault(c => c.UID == choice.Target);
            if (target == null) return false;
            bool risky = EffectsFactory.OrbBackfires(p, target);
            if (choice is RiskyBanishment accepted) {
                if (!ReferenceEquals(accepted, warning) || accepted.Turn != Turn || accepted.Orb != item ||
                    accepted.Victim != target || !risky) return false;
                warning = null;
            } else if (risky) return false;
            var ext = new EffectExt();
            ext.SetParam(EffectParams.ep_Creature, target);
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID, ext);
            game.ProcessGameStep(delayForcedTurn: false);
            return true;
        }
        CreatureAction? action = choice.Command switch {
            Command.Read when choice is ReadScroll read && read.Scroll == item && read.Turn == Turn &&
                CanRead(item) && UntargetedScroll(item) => CreatureAction.caItemUse,
            Command.EatBody when choice is Meal meal && meal.Body == item && meal.Turn == Turn &&
                p.CanEatBody(item) => CreatureAction.caItemUse,
            Command.RestoreGround when choice is GroundWand wand && wand.Wand == item && wand.Turn == Turn &&
                wand.Charges == item.Bonus && p.CanRestoreFromGround(item) => CreatureAction.caItemUse,
            Command.DrinkGround when CanDrinkGround(item) => CreatureAction.caItemUse,
            Command.PickUp when !p.RestrictedForm && p.CanTake(item, false) => CreatureAction.caItemPickup,
            Command.Use when item.Kind is ItemKind.ik_Food or ItemKind.ik_Potion || HeldRestoration(item) => CreatureAction.caItemUse,
            Command.Drop when CurrentShop() == null && !ActiveShip(item) && !(item.Equipment && item.InUse) => CreatureAction.caItemDrop,
            Command.Equip when p.CanBeUsed(item) => CreatureAction.caItemWear,
            Command.Remove when item.Equipment && item.InUse && !p.RestrictedForm => CreatureAction.caItemRemove,
            _ => null
        };
        if (action == null) return false;
        game.DoPlayerAction(action.Value, item.UID);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
