using Path = System.IO.Path;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Views;
using NWR.Harness;
using NWR.Mobile;

namespace NorseWorld;

[Activity(Label = "Midgard", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize)]
public class MainActivity : Activity
{
    Midgard? game;
    GameLanguage language;
    ISharedPreferences Preferences => GetSharedPreferences("midgard", FileCreationMode.Private)!;
    string Local(string english, string russian) => language == GameLanguage.Russian ? russian : english;
    string OtherLanguage => Local("Русский", "English");
    string World => Path.Combine(CacheDir!.AbsolutePath, "world");
    string checkpoint = "";
    string Manual => checkpoint + ".manual";
    TextView title = null!, stats = null!, message = null!, status = null!;
    Village village = null!;
    readonly List<Button> tabs = [];
    TextView food = null!;
    Button shortcut = null!, list = null!, cancel = null!;
    int walkId;
    bool generating, resolving, gameOver;
    const int CreateDocument = 1;
    string? failureReport;
    byte[]? pendingExport;
    static readonly Color Amber = Color.Rgb(255, 208, 132);
    static readonly Color Night = Color.Rgb(16, 29, 32);

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        language = Preferences.GetString("language", "en") == "ru" ? GameLanguage.Russian : GameLanguage.English;
        StartSession();
    }

    async void StartSession(bool recovering = false)
    {
        bool loadingSave = false;
        try {
            checkpoint = Path.Combine(FilesDir!.AbsolutePath, "viking.zip");
            loadingSave = recovering || File.Exists(checkpoint);
            byte[]? bytes = loadingSave ? File.ReadAllBytes(recovering ? Manual : checkpoint) : null;
            game = new Midgard(World, bytes, language);
            failureReport = null;
            BuildLayout(game.Dead);
            bool forced = game.ForcedTurnPending;
            if (!await FinishTurn()) return;
            if (!loadingSave) SelectChoice(new("", Command.Heroes), true);
            Refresh(recovering ? Local("Recovered manual save", "Восстановлено из ручного сохранения") :
                loadingSave ? Local("Resumed on this device", "Игра продолжена на этом устройстве") :
                Local("Viking · Village", "Викинг · Деревня"));
            // Only replace the broken autosave once the manual save loads and renders.
            if (forced) Save(checkpoint);
            else if (recovering) WriteSave(checkpoint, bytes!);
        } catch (Exception e) {
            if (IsDestroyed || IsFinishing) return;
            game?.Dispose();
            game = null;
            failureReport = Midgard.FailureReport("Android", e);
            var error = new LinearLayout(this) { Orientation = Orientation.Vertical };
            string note = recovering ? Local("Recovery failed. Both saves are unchanged.", "Не удалось восстановить игру. Оба сохранения остались без изменений.") :
                loadingSave ? Local("Could not resume the autosave.", "Не удалось загрузить автосохранение.") : Local("Could not start Midgard.", "Не удалось запустить Мидгард.");
            error.AddView(Label(note + "\n" + e.GetBaseException().Message, 18), Weight(false));
            if (loadingSave && File.Exists(Manual)) {
                var recover = new Button(this) { Text = Local("Recover from manual save", "Загрузить ручное сохранение") };
                recover.Click += (_, _) => {
                    var dialog = new AlertDialog.Builder(this);
                    dialog.SetTitle(Local("Replace autosave?", "Заменить автосохранение?"));
                    dialog.SetMessage(Local("Resume from the manual save and replace the autosave. Progress since the manual save will be lost.", "Игра продолжится с момента ручного сохранения. Автосохранение будет заменено, а более поздний прогресс потерян."));
                    dialog.SetPositiveButton(Local("Replace autosave", "Заменить автосохранение"), (_, _) => StartSession(true));
                    dialog.SetNegativeButton(Local("Cancel", "Отмена"), (_, _) => { });
                    dialog.Show();
                };
                error.AddView(recover);
            }
            var export = new Button(this) { Text = Local("Export report", "Экспорт отчёта") };
            export.Click += (_, _) => ExportFile(false);
            error.AddView(export);
            var toggle = new Button(this) { Text = OtherLanguage };
            toggle.Click += (_, _) => SwitchLanguage(false);
            error.AddView(toggle);
            SetContentView(error);
        }
    }

    void SwitchLanguage(bool quick)
    {
        if (generating || resolving || IsDestroyed || IsFinishing || game?.ChoosingLanding == true) return;
        var previous = language;
        var next = previous == GameLanguage.English ? GameLanguage.Russian : GameLanguage.English;
        if (game == null) {
            // Startup failed. Retry the original autosave, never confirm a manual recovery here.
            language = next;
            RememberLanguage();
            StartSession();
            return;
        }
        if (failureReport != null || !(game.Ready || game.Dead)) return;

        if (game.TrySetLanguage(next)) {
            language = next;
            BuildLayout(game.Dead);
            Refresh(Local("Language · English", "Язык · Русский"));
            RememberLanguage();
        } else {
            Toast.MakeText(this, Local("Could not change language", "Не удалось сменить язык"), ToastLength.Long)?.Show();
        }
        if (quick) SelectChoice(new("", Command.Heroes), true);
    }

    void RememberLanguage()
    {
        using var editor = Preferences.Edit()!;
        editor.PutString("language", Local("en", "ru"));
        editor.Apply();
    }

    public override void OnConfigurationChanged(Android.Content.Res.Configuration config)
    {
        base.OnConfigurationChanged(config);
        if (game == null) return;
        if (failureReport != null) return;
        var note = status.Text;
        BuildLayout(gameOver);
        if (generating) status.Text = note;
        else Refresh(note ?? "");
    }

    TextView Label(string text, int size)
    {
        var label = new TextView(this) { Text = text, TextSize = size, Gravity = GravityFlags.Center };
        label.SetTextColor(Color.White);
        label.SetPadding(4, 6, 4, 6);
        return label;
    }

    static LinearLayout.LayoutParams Weight(bool horizontal, float weight = 1) =>
        new(horizontal ? 0 : -1, horizontal ? -1 : 0, weight);

    ProgressBar hpMeter = null!, mpMeter = null!;
    ProgressBar Meter(LinearLayout row, Color color)
    {
        var meter = new ProgressBar(this,null,Android.Resource.Attribute.ProgressBarStyleHorizontal) {
            Max = 100, ProgressTintList = Android.Content.Res.ColorStateList.ValueOf(color)
        };
        row.AddView(meter, Weight(true));
        return meter;
    }

    void SetIcon(Button button, string key)
    {
        var image = Bitmap.CreateBitmap(game!.Icon(key),32,30,Bitmap.Config.Argb8888!);
        var drawable = new Android.Graphics.Drawables.BitmapDrawable(Resources,image);
        drawable.SetFilterBitmap(false);
        int size = (int)(Resources!.DisplayMetrics!.Density*28);
        drawable.SetBounds(0,0,size,size);
        button.SetCompoundDrawables(null, drawable, null, null);
    }

    void BuildLayout(bool dead)
    {
        StopWalk();
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Night);
        int pad = (int)(Resources!.DisplayMetrics!.Density * 12);
        root.SetPadding(pad, pad * 3, pad, pad * 4);

        tabs.Clear();
        gameOver = dead;
        if (gameOver) {
            root.Orientation = Orientation.Vertical;
            root.SetGravity(GravityFlags.Center);
            var heading = Label(Local("Game over", "Игра окончена"), 28);
            heading.SetTextColor(Amber);
            root.AddView(heading);
            root.AddView(message = Label("", 17));
            message.SetPadding(pad, pad, pad, pad * 2);
            var menu = new Button(this) { Text = Local("Menu", "Меню"), TextSize = 17 };
            menu.SetAllCaps(false);
            menu.SetTextColor(Night);
            menu.SetBackgroundColor(Amber);
            menu.Click += (_, _) => SelectChoice(new("", Command.Menu));
            root.AddView(menu, new LinearLayout.LayoutParams(-1, pad * 5));
            root.AddView(status = Label("", 14));
            SetContentView(root);
            return;
        }
        var head = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var toolbar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        Button Control(LinearLayout row, string text, Action action, string? description = null)
        {
            var tab = new Button(this) { Text = text, TextSize = 12, ContentDescription = description };
            tab.SetAllCaps(false);
            tab.SetPadding(0,0,0,0);
            tab.SetTextColor(Amber);
            tab.SetMaxLines(2);
            tab.SetBackgroundColor(Color.Rgb(34, 66, 69));
            tab.Click += (_, _) => action();
            var cell = Weight(true);
            cell.SetMargins(3,3,3,3);
            row.AddView(tab,cell);
            tabs.Add(tab);
            return tab;
        }
        var choices = game!.ToolbarChoices;
        Control(head, Local("Hero","Герой"), () => SelectChoice(choices[3]),choices[3].Label);
        head.AddView(title = Label("", 15), Weight(true,3));
        title.SetTextColor(Amber);
        Control(head, choices[4].Label, () => SelectChoice(choices[4]));
        root.AddView(head, new LinearLayout.LayoutParams(-1,pad*4));
        root.AddView(stats = Label("", 13));
        var meters = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        hpMeter = Meter(meters, Color.Rgb(133,218,161));
        mpMeter = Meter(meters, Color.Rgb(133,202,255));
        root.AddView(meters, new LinearLayout.LayoutParams(-1,pad));
        village = new Village(this) { ContentDescription = Local("Map · Tap to move, hold to inspect", "Карта · Нажмите для движения, удерживайте для осмотра") };
        village.Click += (_, _) => TapTile(village.Selection, village.Held);
        root.AddView(village, Weight(false));
        root.AddView(food = Label("", 14));
        food.SetMinHeight(pad*4);
        food.Click += (_, _) => SelectChoice(choices[0]);
        root.AddView(message = Label("", 14));
        message.SetMaxLines(2);
        Control(toolbar, "◷\n"+game.DirectionLabels[4], () => Execute(null,4),game.DirectionLabels[4]);
        Control(toolbar, "✦\n"+choices[1].Label, () => SelectChoice(choices[1]),choices[1].Label);
        SetIcon(Control(toolbar, Local("Shoot","Стрелять"), () => SelectChoice(new("",Command.Shoot))), "LongBow");
        shortcut = Control(toolbar, "", () => SelectChoice(game.Shortcut(game.Quick) ?? game.Quick));
        Control(toolbar, "ᚱ\n"+choices[2].Label, () => SelectChoice(choices[2]),choices[2].Label);
        SetIcon(Control(toolbar, Local("Bag","Вещи"), () => SelectChoice(choices[0]), choices[0].Label), "RedBag");
        list = Control(toolbar,Local("List","Список"), () => {
            if (game.DirectionList() is not {} panel) return;
            Refresh("");
            var dialog = new AlertDialog.Builder(this);
            dialog.SetTitle(panel.Title);
            dialog.SetItems(panel.Choices.Select(c => c.Label).ToArray(), (_,e) => SelectChoice(panel.Choices[e.Which]));
            dialog.SetNegativeButton(Local("Close","Закрыть"),(_,_)=>{});
            var shown = dialog.Show();
            if (shown != null) shown.DismissEvent += (_,_) => game?.DismissWand(panel);
        });
        cancel = Control(toolbar,"", () => { StopWalk(); Refresh(""); });
        root.AddView(toolbar, new LinearLayout.LayoutParams(-1, pad * 5));
        root.AddView(status = Label("", 12));
        SetContentView(root);
    }

    void StopWalk()
    {
        walkId++;
        game?.CancelTouch();
    }

    protected override void OnPause()
    {
        if (game?.Walking == true && !generating && !resolving) { StopWalk(); Refresh(""); }
        base.OnPause();
    }

    async void TapTile(Choice tile, bool held)
    {
        if (failureReport != null || generating || resolving || game == null) return;
        int id = ++walkId;
        var option = game.Tap(tile.Id,tile.Target,held);
        if (option == null) { Refresh(""); return; }
        if (option.Command != Command.Step) { SelectChoice(option); return; }
        while (option != null) {
            Execute(option);
            if (!game.Walking || generating || resolving || failureReport != null || game.ChoosingLanding) return;
            await Task.Delay(175);
            if (IsDestroyed || IsFinishing || id != walkId) return;
            option = game.NextStep();
        }
        Refresh("");
    }

    async void SelectChoice(Choice choice, bool quick = false)
    {
        if (game == null || generating || resolving) return;
        StopWalk();
        if (!gameOver && failureReport == null && !game.Dead) Refresh("");
        if (choice.Command is Command.ExportReport or Command.ExportSave) {
            ExportFile(choice.Command == Command.ExportSave);
            return;
        }
        if (failureReport != null) {
            if (choice.Command == Command.Menu) ShowFailure();
            return;
        }
        if (choice.OpensPanel) {
            Panel panel;
            try {
                panel = game.Open(choice, File.Exists(Manual));
                if (game.AimOnMap(choice,panel)) { Refresh(""); return; }
                if (choice.Command == Command.Topic) {
                    if (!await FinishTurn()) return;
                    Save(checkpoint);
                    Refresh(Local("Saved on this device", "Игра сохранена на этом устройстве"));
                    if (game.Dead) return;
                }
            } catch (Exception e) {
                if (IsDestroyed || IsFinishing) return;
                if (choice.Command == Command.Topic) StopGame(e);
                else status.Text = e.GetBaseException().Message;
                return;
            }
            var dialog = new AlertDialog.Builder(this);
            AlertDialog? open = null;
            if ((quick || choice.Command == Command.Menu) && !game.ChoosingLanding)
                dialog.SetNeutralButton(OtherLanguage, (_, _) => SwitchLanguage(quick));
            dialog.SetNegativeButton(quick ? Local("Quick start · Viking", "Быстрый старт · Викинг") :
                choice.Command == Command.Menu && !gameOver ? Local("Resume", "Продолжить") :
                Local("Close", "Закрыть"), (_, _) => { });
            if (panel.Choices.Length == 0 || choice.Command is Command.EnterWish or Command.ConfirmRestart or Command.ConfirmSave or Command.ConfirmLoad or Command.ConfirmExport or Command.Diagnostics) {
                dialog.SetTitle(panel.Title);
                dialog.SetMessage(panel.Text);
                if (panel.Choices.Length == 1 && choice.Command is Command.ConfirmRestart or Command.EnterWish) {
                    bool wish = choice.Command == Command.EnterWish;
                    var input = new EditText(this) { Hint = wish ? Local("Item name", "Название предмета") : Local("Hero name", "Имя героя") };
                    input.SetSingleLine(true);
                    if (!wish) input.SetFilters([new Android.Text.InputFilterLengthFilter(20)]);
                    dialog.SetView(input);
                    dialog.SetPositiveButton(panel.Choices[0].Label, (_, _) => Execute(panel.Choices[0], name: input.Text ?? ""));
                } else if (panel.Choices.Length == 1)
                    dialog.SetPositiveButton(panel.Choices[0].Label, (_, _) => SelectChoice(panel.Choices[0]));
            } else {
                var heading = Label(panel.Title + "\n" + panel.Text, 17);
                heading.SetPadding(18, 28, 18, 24);
                heading.SetTextColor(Amber);
                heading.SetBackgroundColor(Night);
                if (choice.Command == Command.Topic) {
                    var scroll = new ScrollView(this);
                    scroll.AddView(heading);
                    heading.SetMaxHeight((int)(Resources!.DisplayMetrics!.HeightPixels * .36));
                    heading.MovementMethod = Android.Text.Method.ScrollingMovementMethod.Instance;
                    dialog.SetCustomTitle(scroll);
                } else dialog.SetCustomTitle(heading);
                if (choice.Command is Command.Inventory or Command.Spells && !game.ChoosingLanding) {
                    var rows = new LinearLayout(this) { Orientation = Orientation.Vertical };
                    var scroll = new ScrollView(this);
                    scroll.AddView(rows);
                    foreach (var entry in panel.Choices) {
                        var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                        rows.AddView(row);
                        void Option(string text, Action action, float weight)
                        {
                            var button = new Button(this) { Text = text, TextSize = 13 };
                            button.SetAllCaps(false);
                            button.SetPadding(2,3,2,3);
                            button.Click += (_,_) => { open?.Dismiss(); action(); };
                            row.AddView(button,new LinearLayout.LayoutParams(0,-2,weight));
                        }
                        Option(entry.Label, () => SelectChoice(entry),4);
                        if (game.Shortcut(entry) is {} use) {
                            Option(use.Label, () => SelectChoice(use),2);
                            Option("★", () => { game.Pin(entry); Refresh(entry.Label); },1);
                        }
                    }
                    dialog.SetView(scroll);
                } else dialog.SetItems(panel.Choices.Select(c => c.Label).ToArray(), (_, e) => SelectChoice(panel.Choices[e.Which]));
            }
            var shown = open = dialog.Show();
            // A direction is performed synchronously by SelectChoice before
            // the list dismisses. Back, Close and outside taps only dismiss.
            if (choice.Command == Command.AimWand && shown != null)
                shown.DismissEvent += (_, _) => game?.DismissWand(panel);
            return;
        }
        Execute(choice);
    }

    void StopGame(Exception error)
    {
        failureReport = Midgard.FailureReport("Android", error);
        status.Text = Local("Stopped · ", "Игра остановлена · ") + error.GetBaseException().Message;
        foreach (var tab in tabs) tab.Enabled = true;
        ShowFailure();
    }

    void ShowFailure()
    {
        var dialog = new AlertDialog.Builder(this);
        dialog.SetTitle(Local("Game stopped", "Игра остановлена"));
        dialog.SetMessage(Local("You can save a text report of the error on this device.", "Вы можете сохранить текстовый отчёт об ошибке на этом устройстве."));
        dialog.SetPositiveButton(Local("Export report", "Экспорт отчёта"), (_, _) => ExportFile(false));
        dialog.SetNegativeButton(Local("Close", "Закрыть"), (_, _) => { });
        dialog.Show();
    }

    void ExportFile(bool manual)
    {
        try {
            // Capture the requested file before the picker backgrounds the game.
            pendingExport = manual ? File.ReadAllBytes(Manual)
                : System.Text.Encoding.UTF8.GetBytes(failureReport ?? game!.DiagnosticReport("Android"));
            using var intent = new Intent(Intent.ActionCreateDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType(manual ? "application/zip" : "text/plain");
            intent.PutExtra(Intent.ExtraLocalOnly, true);
            intent.PutExtra(Intent.ExtraTitle, manual ? "Midgard-manual.zip" : "Midgard-report.txt");
            StartActivityForResult(intent, CreateDocument);
        } catch (Exception) {
            pendingExport = null;
            Toast.MakeText(this, Local("Could not start export", "Не удалось начать экспорт"), ToastLength.Long)?.Show();
        }
    }

    protected override async void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != CreateDocument) return;
        var payload = pendingExport;
        pendingExport = null;
        if (resultCode == Result.Canceled) return;
        if (resultCode != Result.Ok || data?.Data is not { Scheme: "content" } uri || payload == null) {
            Toast.MakeText(this, Local("File unavailable. Try exporting again.", "Файл недоступен. Повторите экспорт."), ToastLength.Long)?.Show();
            return;
        }
        try {
            var resolver = ContentResolver!;
            await Task.Run(() => {
                using var stream = resolver.OpenOutputStream(uri) ?? throw new IOException();
                stream.Write(payload);
            });
            Toast.MakeText(this, Local("File saved", "Файл сохранён"), ToastLength.Short)?.Show();
        } catch (Exception) {
            Toast.MakeText(this, Local("Could not write file. Try another folder.", "Не удалось записать файл. Выберите другую папку."), ToastLength.Long)?.Show();
        }
    }

    void Save(string path) => WriteSave(path, game!.Checkpoint());

    static void WriteSave(string path, byte[] bytes)
    {
        using (var file = File.Create(path + ".tmp")) {
            file.Write(bytes);
            file.Flush(true);
        }
        File.Move(path + ".tmp", path, true);
    }

    // A checkpoint is safe only after automatic turns and any landing choice.
    async Task<bool> FinishTurn()
    {
        if (game!.ForcedTurnPending) {
            StopWalk();
            resolving = true;
            try {
                if (!await game.ResolveForcedTurnsAsync(() => Refresh(Local("Automatic turns", "Автоматические ходы")),
                    () => IsDestroyed || IsFinishing)) return false;
            } finally { resolving = false; }
        }
        if (!game.ChoosingLanding) return true;
        Refresh(Local("Choose a landing to finish this turn", "Выберите место приземления, чтобы завершить ход"));
        return false;
    }

    async void Execute(Choice? choice, int index = -1, string name = "")
    {
        var command = choice?.Command;
        if (generating || resolving || failureReport != null || game == null) return;
        if (game.ChoosingLanding ? command != Command.Land :
            !game.Ready && command is not (Command.Create or Command.Load)) return;
        try {
            if (choice == null) game.Act(index);
            else if (command == Command.Create) {
                generating = true;
                status.Text = Local("Creating your world…", "Создаём мир…");
                await Task.Run(() => game.CreateHero(choice.Id, name));
                if (IsDestroyed) { game.Dispose(); return; }
            }
            else if (command == Command.Load) game.Restore(File.ReadAllBytes(Manual));
            else if (command != Command.Save && !game.Perform(choice, name)) {
                Refresh(Local("Action unavailable", "Действие недоступно"));
                return;
            }
            if (!await FinishTurn()) return;
            string path = command == Command.Save ? Manual : checkpoint;
            Save(path);
            Refresh(command switch {
                Command.Save => Local("Manual save · Turn ", "Ручное сохранение · Ход ") + game.Turn,
                Command.Load => Local("Loaded manual save", "Загружено ручное сохранение"),
                Command.Create => Local("New game · ", "Новая игра · ") + game.HeroName,
                _ => game.MovementFeedback == "" ? Local("Saved on this device", "Игра сохранена на этом устройстве") : game.MovementFeedback + Local(" · Saved", " · Сохранено")
            });
        } catch (Exception e) {
            if (IsDestroyed) { game?.Dispose(); return; }
            if (IsFinishing) return;
            StopGame(e);
        } finally { generating = false; }
    }

    void Refresh(string note)
    {
        if (gameOver != game!.Dead) BuildLayout(game.Dead);
        message.Text = game.MapMessage;
        if (gameOver) {
            status.Text = "";
            return;
        }
        title.Text = Local("MIDGARD · Lv ", "МИДГАРД · Ур ") + game.Level + Local(" · Turn ", " · Ход ") + game.Turn;
        stats.Text = game.Health + "   " + game.Position;
        stats.Text += "   " + game.Food;
        food.Visibility = game.Hunger > 0 ? ViewStates.Visible : ViewStates.Gone;
        food.Text = "⚠ " + game.Warning;
        food.SetBackgroundColor(game.Hunger >= 2 ? Color.Rgb(148,42,31) : Color.Rgb(110,73,24));
        food.Enabled = game.Ready && !game.ChoosingLanding;
        if (shortcut.ContentDescription != game.Quick.Label) SetIcon(shortcut, "quick");
        shortcut.Text = game.QuickLabel;
        shortcut.ContentDescription = game.Quick.Label;
        hpMeter.Progress = game.HpPercent;
        mpMeter.Progress = game.MpPercent;
        foreach (var tab in tabs) tab.Visibility = game.Aiming || game.Walking ? ViewStates.Gone : ViewStates.Visible;
        cancel.Visibility = game.Aiming || game.Walking ? ViewStates.Visible : ViewStates.Gone;
        cancel.Text = game.Walking ? Local("Stop","Стоп") : Local("Cancel","Отмена");
        list.Visibility = game.Aiming ? ViewStates.Visible : ViewStates.Gone;
        status.Text = note;
        village.SetFrame(game);
        village.Invalidate();
        village.Enabled = !resolving;
        foreach (var tab in tabs) tab.Enabled = !resolving;
    }

    protected override void OnDestroy()
    {
        if (!generating) game?.Dispose();
        base.OnDestroy();
    }

    sealed class Village(MainActivity context) : View(context)
    {
        Bitmap? bitmap;
        long down;
        public bool Held { get; private set; }
        readonly Paint paint = new() { FilterBitmap = false, AntiAlias = false };
        readonly Rect target = new();
        Choice? pressed;
        // Keyboard and accessibility clicks without coordinates inspect the hero's tile.
        public Choice Selection => pressed ?? new("", Command.Inspect, context.game!.Columns/2, context.game.Rows/2);

        Choice? TileAt(float x, float y)
        {
            if (x < target.Left || x >= target.Right || y < target.Top || y >= target.Bottom) return null;
            return new("", Command.Inspect,
                (int)((x - target.Left) * context.game!.Columns / target.Width()),
                (int)((y - target.Top) * context.game!.Rows / target.Height()));
        }

        public override bool OnTouchEvent(MotionEvent? e)
        {
            if (!Enabled || e == null) return false;
            switch (e.ActionMasked) {
                case MotionEventActions.Down:
                    down = e.EventTime;
                    Held = false;
                    if (context.game?.Walking == true) { context.StopWalk(); context.Refresh(""); pressed = null; return true; }
                    pressed = TileAt(e.GetX(), e.GetY());
                    return pressed != null;
                case MotionEventActions.Move:
                    if (pressed != TileAt(e.GetX(), e.GetY())) pressed = null;
                    break;
                case MotionEventActions.Up:
                    Held = e.EventTime - down >= 420;
                    if (pressed != null && pressed == TileAt(e.GetX(), e.GetY())) PerformClick();
                    pressed = null;
                    break;
                case MotionEventActions.PointerDown:
                case MotionEventActions.Cancel:
                    pressed = null;
                    break;
            }
            return true;
        }

        protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
        {
            base.OnSizeChanged(w,h,oldw,oldh);
            if (context.village == this && !context.generating && context.game is {} g) SetFrame(g);
        }

        public void SetFrame(Midgard g)
        {
            float cell = Resources!.DisplayMetrics!.Density * 41;
            if (Width > 0 && Height > 0) g.Resize((int)Math.Round(Width/cell),(int)Math.Round(Height/cell*32/30));
            if (bitmap == null || bitmap.Width != g.PixelWidth || bitmap.Height != g.PixelHeight) {
                bitmap?.Dispose();
                bitmap = Bitmap.CreateBitmap(g.PixelWidth,g.PixelHeight,Bitmap.Config.Argb8888!);
            }
            bitmap.SetPixels(g.Render(),0,g.PixelWidth,0,0,g.PixelWidth,g.PixelHeight);
        }

        protected override void OnDraw(Canvas canvas)
        {
            if (bitmap == null) return;
            float scale = Math.Min(Width / (float)bitmap.Width, Height / (float)bitmap.Height);
            int w = (int)(bitmap.Width * scale), h = (int)(bitmap.Height * scale);
            int left = (Width - w) / 2, top = (Height - h) / 2;
            target.Set(left, top, left + w, top + h);
            canvas.DrawBitmap(bitmap, null, target, paint);
        }
    }
}
