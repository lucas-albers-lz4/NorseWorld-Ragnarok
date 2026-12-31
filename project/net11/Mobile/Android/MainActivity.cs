using Path = System.IO.Path;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Views;
using NWR.Mobile;

namespace NorseWorld;

[Activity(Label = "Midgard", MainLauncher = true, Exported = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize)]
public class MainActivity : Activity
{
    Midgard? game;
    string checkpoint = "";
    string Manual => checkpoint + ".manual";
    TextView title = null!, stats = null!, message = null!, status = null!;
    Village village = null!;
    readonly List<Button> buttons = [], tabs = [];
    bool landscape, generating, resolving, gameOver;
    const int CreateDocument = 1;
    string? failureReport;
    byte[]? pendingExport;
    static readonly Color Amber = Color.Rgb(255, 208, 132);
    static readonly Color Night = Color.Rgb(16, 29, 32);

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        StartSession();
    }

    async void StartSession(bool recovering = false)
    {
        bool loadingSave = false;
        try {
            checkpoint = Path.Combine(FilesDir!.AbsolutePath, "viking.zip");
            loadingSave = recovering || File.Exists(checkpoint);
            byte[]? bytes = loadingSave ? File.ReadAllBytes(recovering ? Manual : checkpoint) : null;
            game = new Midgard(Path.Combine(CacheDir!.AbsolutePath, "world"), bytes);
            failureReport = null;
            BuildLayout(game.Dead);
            bool forced = game.ForcedTurnPending;
            if (!await FinishTurn()) return;
            if (!loadingSave) SelectChoice(new("", Command.Heroes), true);
            Refresh(recovering ? "Recovered manual save" : loadingSave ? "Resumed on this device" : "Viking · Village");
            // Only replace the broken autosave once the manual save loads and renders.
            if (forced) Save(checkpoint);
            else if (recovering) WriteSave(checkpoint, bytes!);
        } catch (Exception e) {
            if (IsDestroyed || IsFinishing) return;
            game?.Dispose();
            game = null;
            failureReport = Midgard.FailureReport("Android", e);
            var error = new LinearLayout(this) { Orientation = Orientation.Vertical };
            string note = recovering ? "Recovery failed. Both saves are unchanged." :
                loadingSave ? "Could not resume the autosave." : "Could not start Midgard.";
            error.AddView(Label(note + "\n" + e.GetBaseException().Message, 18), Weight(false));
            if (loadingSave && File.Exists(Manual)) {
                var recover = new Button(this) { Text = "Recover from manual save" };
                recover.Click += (_, _) => {
                    var dialog = new AlertDialog.Builder(this);
                    dialog.SetTitle("Replace autosave?");
                    dialog.SetMessage("Resume from the manual save and replace the autosave. Progress since the manual save will be lost.");
                    dialog.SetPositiveButton("Replace autosave", (_, _) => StartSession(true));
                    dialog.SetNegativeButton("Cancel", (_, _) => { });
                    dialog.Show();
                };
                error.AddView(recover);
            }
            var export = new Button(this) { Text = "Export report" };
            export.Click += (_, _) => ExportFile(false);
            error.AddView(export);
            SetContentView(error);
        }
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

    void BuildLayout(bool dead)
    {
        landscape = Resources!.Configuration!.Orientation == Android.Content.Res.Orientation.Landscape;
        var root = new LinearLayout(this) { Orientation = landscape ? Orientation.Horizontal : Orientation.Vertical };
        root.SetBackgroundColor(Night);
        int pad = (int)(Resources.DisplayMetrics!.Density * 12);
        root.SetPadding(pad, pad * 3, pad, pad * 4);
        buttons.Clear();
        tabs.Clear();
        gameOver = dead;
        if (gameOver) {
            root.Orientation = Orientation.Vertical;
            root.SetGravity(GravityFlags.Center);
            var heading = Label("Game over", 28);
            heading.SetTextColor(Amber);
            root.AddView(heading);
            root.AddView(message = Label("", 17));
            message.SetPadding(pad, pad, pad, pad * 2);
            var menu = new Button(this) { Text = "Menu", TextSize = 17 };
            menu.SetAllCaps(false);
            menu.SetTextColor(Night);
            menu.SetBackgroundColor(Amber);
            menu.Click += (_, _) => SelectChoice(new("Menu", Command.Menu));
            root.AddView(menu, new LinearLayout.LayoutParams(-1, pad * 5));
            root.AddView(status = Label("", 14));
            SetContentView(root);
            return;
        }
        var board = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var padView = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(board, Weight(landscape, 1.45f));
        root.AddView(padView, Weight(landscape));
        board.AddView(title = Label("", 19));
        title.SetTextColor(Amber);
        board.AddView(stats = Label("", 15));
        village = new Village(this) { ContentDescription = "Map · Inspect terrain" };
        village.Click += (_, _) => {
            if (failureReport == null && !generating) SelectChoice(village.Selection);
        };
        board.AddView(village, Weight(false));
        board.AddView(message = Label("", 15));
        message.SetMaxLines(2);

        for (int y = 0; y < 3; y++) {
            var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            padView.AddView(row, Weight(false));
            for (int x = 0; x < 3; x++) {
                int index = y * 3 + x;
                var button = new Button(this) {
                    Text = Midgard.Labels[index], ContentDescription = Midgard.Actions[index],
                    TextSize = index == 4 ? 15 : 25, Gravity = GravityFlags.Center
                };
                button.SetPadding(0, 0, 0, 0);
                button.SetBackgroundColor(index == 4 ? Amber : Color.Rgb(32, 56, 61));
                button.SetTextColor(index == 4 ? Night : Color.White);
                button.Click += (_, _) => Execute(null, index);
                var layout = Weight(true);
                layout.SetMargins(5, 5, 5, 5);
                row.AddView(button, layout);
                buttons.Add(button);
            }
        }
        var toolbar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var choice in Midgard.Toolbar) {
            var tab = new Button(this) { Text = choice.Label, TextSize = 12 };
            tab.SetAllCaps(false);
            tab.SetPadding(0, 0, 0, 0);
            tab.SetTextColor(Amber);
            tab.SetBackgroundColor(Color.Rgb(34, 66, 69));
            tab.Click += (_, _) => SelectChoice(choice);
            var cell = Weight(true);
            cell.SetMargins(4, 6, 4, 6);
            toolbar.AddView(tab, cell);
            tabs.Add(tab);
        }
        (landscape ? board : padView).AddView(toolbar, new LinearLayout.LayoutParams(-1, pad * 5));
        padView.AddView(status = Label("", 14));
        SetContentView(root);
    }

    async void SelectChoice(Choice choice, bool quick = false)
    {
        if (game == null || generating || resolving) return;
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
                if (choice.Command == Command.Topic) {
                    if (!await FinishTurn()) return;
                    Save(checkpoint);
                    Refresh("Saved on this device");
                    if (game.Dead) return;
                }
            } catch (Exception e) {
                if (IsDestroyed || IsFinishing) return;
                if (choice.Command == Command.Topic) StopGame(e);
                else status.Text = e.GetBaseException().Message;
                return;
            }
            var dialog = new AlertDialog.Builder(this);
            dialog.SetNegativeButton(quick ? "Quick start · Viking" : choice.Command == Command.Menu && !gameOver ? "Resume" : "Close", (_, _) => { });
            if (panel.Choices.Length == 0 || choice.Command is Command.EnterWish or Command.ConfirmRestart or Command.ConfirmSave or Command.ConfirmLoad or Command.ConfirmExport or Command.Diagnostics) {
                dialog.SetTitle(panel.Title);
                dialog.SetMessage(panel.Text);
                if (panel.Choices.Length == 1 && choice.Command is Command.ConfirmRestart or Command.EnterWish) {
                    bool wish = choice.Command == Command.EnterWish;
                    var input = new EditText(this) { Hint = wish ? "Item name" : "Hero name" };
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
                dialog.SetItems(panel.Choices.Select(c => c.Label).ToArray(), (_, e) => SelectChoice(panel.Choices[e.Which]));
            }
            var shown = dialog.Show();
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
        status.Text = "Stopped · " + error.GetBaseException().Message;
        foreach (var button in buttons) button.Enabled = false;
        foreach (var tab in tabs) tab.Enabled = true;
        ShowFailure();
    }

    void ShowFailure()
    {
        var dialog = new AlertDialog.Builder(this);
        dialog.SetTitle("Game stopped");
        dialog.SetMessage("You can save a text report of the error on this device.");
        dialog.SetPositiveButton("Export report", (_, _) => ExportFile(false));
        dialog.SetNegativeButton("Close", (_, _) => { });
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
            Toast.MakeText(this, "Could not start export", ToastLength.Long)?.Show();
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
            Toast.MakeText(this, "File unavailable. Try exporting again.", ToastLength.Long)?.Show();
            return;
        }
        try {
            var resolver = ContentResolver!;
            await Task.Run(() => {
                using var stream = resolver.OpenOutputStream(uri) ?? throw new IOException();
                stream.Write(payload);
            });
            Toast.MakeText(this, "File saved", ToastLength.Short)?.Show();
        } catch (Exception) {
            Toast.MakeText(this, "Could not write file. Try another folder.", ToastLength.Long)?.Show();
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
            resolving = true;
            try {
                if (!await game.ResolveForcedTurnsAsync(() => Refresh("Automatic turns"),
                    () => IsDestroyed || IsFinishing)) return false;
            } finally { resolving = false; }
        }
        if (!game.ChoosingLanding) return true;
        Refresh("Choose a landing to finish this turn");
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
                status.Text = "Creating your world…";
                await Task.Run(() => game.CreateHero(choice.Id, name));
                if (IsDestroyed) { game.Dispose(); return; }
            }
            else if (command == Command.Load) game.Restore(File.ReadAllBytes(Manual));
            else if (command != Command.Save && !game.Perform(choice, name)) {
                Refresh("Action unavailable");
                return;
            }
            if (!await FinishTurn()) return;
            string path = command == Command.Save ? Manual : checkpoint;
            Save(path);
            Refresh(command switch {
                Command.Save => "Manual save · Turn " + game.Turn,
                Command.Load => "Loaded manual save",
                Command.Create => "New game · " + game.HeroName,
                _ => game.MovementFeedback == "" ? "Saved on this device" : game.MovementFeedback + " · Saved"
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
        message.Text = game.Message;
        if (gameOver) {
            status.Text = "";
            return;
        }
        title.Text = $"MIDGARD     ·     Turn {game.Turn}";
        stats.Text = game.Health + "     " + game.Position;
        status.Text = note;
        village.SetFrame(game.Render());
        village.Invalidate();
        village.Enabled = !resolving;
        foreach (var tab in tabs) tab.Enabled = !resolving;
        foreach (var button in buttons) button.Enabled = failureReport == null && game.Ready && !game.ChoosingLanding;
    }

    protected override void OnDestroy()
    {
        if (!generating) game?.Dispose();
        base.OnDestroy();
    }

    sealed class Village(Context context) : View(context)
    {
        readonly Bitmap bitmap = Bitmap.CreateBitmap(Midgard.Width, Midgard.Height, Bitmap.Config.Argb8888!);
        readonly Paint paint = new() { FilterBitmap = false, AntiAlias = false };
        readonly Rect target = new();
        Choice? pressed;
        // Keyboard and accessibility clicks without coordinates inspect the hero's tile.
        public Choice Selection => pressed ?? new("", Command.Inspect, 5, 4);

        Choice? TileAt(float x, float y)
        {
            if (x < target.Left || x >= target.Right || y < target.Top || y >= target.Bottom) return null;
            return new("", Command.Inspect,
                (int)((x - target.Left) * 11 / target.Width()),
                (int)((y - target.Top) * 9 / target.Height()));
        }

        public override bool OnTouchEvent(MotionEvent? e)
        {
            if (!Enabled || e == null) return false;
            switch (e.ActionMasked) {
                case MotionEventActions.Down:
                    pressed = TileAt(e.GetX(), e.GetY());
                    return pressed != null;
                case MotionEventActions.Move:
                    if (pressed != TileAt(e.GetX(), e.GetY())) pressed = null;
                    break;
                case MotionEventActions.Up:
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

        public void SetFrame(int[] pixels) =>
            bitmap.SetPixels(pixels, 0, Midgard.Width, 0, 0, Midgard.Width, Midgard.Height);

        protected override void OnDraw(Canvas canvas)
        {
            float scale = Math.Min(Width / (float)Midgard.Width, Height / (float)Midgard.Height);
            int w = (int)(Midgard.Width * scale), h = (int)(Midgard.Height * scale);
            int left = (Width - w) / 2, top = (Height - h) / 2;
            target.Set(left, top, left + w, top + h);
            canvas.DrawBitmap(bitmap, null, target, paint);
        }
    }
}
