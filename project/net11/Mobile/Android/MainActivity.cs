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
    TextView title = null!, stats = null!, message = null!, status = null!;
    Village village = null!;
    readonly List<Button> buttons = [];
    bool landscape, stopped;
    static readonly Color Amber = Color.Rgb(255, 208, 132);
    static readonly Color Night = Color.Rgb(16, 29, 32);

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        try {
            checkpoint = Path.Combine(FilesDir!.AbsolutePath, "viking.zip");
            bool resuming = File.Exists(checkpoint);
            game = new Midgard(Path.Combine(CacheDir!.AbsolutePath, "world"),
                resuming ? File.ReadAllBytes(checkpoint) : null);
            BuildLayout();
            Refresh(resuming ? "Resumed on this device" : "Viking · Village");
        } catch (Exception e) {
            SetContentView(Label(e.GetBaseException().Message, 18));
        }
    }

    public override void OnConfigurationChanged(Android.Content.Res.Configuration config)
    {
        base.OnConfigurationChanged(config);
        if (game == null) return;
        var note = status.Text;
        BuildLayout();
        Refresh(note ?? "");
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

    void BuildLayout()
    {
        landscape = Resources!.Configuration!.Orientation == Android.Content.Res.Orientation.Landscape;
        var root = new LinearLayout(this) { Orientation = landscape ? Orientation.Horizontal : Orientation.Vertical };
        root.SetBackgroundColor(Night);
        int pad = (int)(Resources.DisplayMetrics!.Density * 12);
        root.SetPadding(pad, pad * 3, pad, pad * 4);
        var board = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var padView = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(board, Weight(landscape, 1.45f));
        root.AddView(padView, Weight(landscape));
        board.AddView(title = Label("", 19));
        title.SetTextColor(Amber);
        board.AddView(stats = Label("", 15));
        board.AddView(village = new Village(this), Weight(false));
        board.AddView(message = Label("", 15));
        message.SetMaxLines(2);

        buttons.Clear();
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
                button.Click += (_, _) => Act(index);
                var layout = Weight(true);
                layout.SetMargins(5, 5, 5, 5);
                row.AddView(button, layout);
                buttons.Add(button);
            }
        }
        padView.AddView(status = Label("", 14));
        SetContentView(root);
    }

    void Act(int index)
    {
        if (stopped || game == null || !game.Ready) return;
        try {
            game.Act(index);
            var bytes = game.Checkpoint();
            using (var file = File.Create(checkpoint + ".tmp")) {
                file.Write(bytes);
                file.Flush(true);
            }
            File.Move(checkpoint + ".tmp", checkpoint, true);
            Refresh(game.MovementFeedback == "" ? "Saved on this device" : game.MovementFeedback + " · Saved");
        } catch (Exception e) {
            stopped = true;
            Refresh("Stopped · " + e.GetBaseException().Message);
        }
    }

    void Refresh(string note)
    {
        title.Text = $"MIDGARD     ·     Turn {game!.Turn}";
        stats.Text = game.Health + "     " + game.Position;
        message.Text = game.Message;
        status.Text = note;
        village.Rows = game.Map();
        village.Invalidate();
        foreach (var button in buttons) button.Enabled = !stopped && game.Ready;
    }

    protected override void OnDestroy()
    {
        game?.Dispose();
        base.OnDestroy();
    }

    sealed class Village(Context context) : View(context)
    {
        public string[] Rows = [];
        readonly Paint paint = new() { TextAlign = Paint.Align.Center, AntiAlias = true };
        protected override void OnDraw(Canvas canvas)
        {
            float unit = Math.Min(Width / 11f, Height / 9f);
            paint.TextSize = unit * .76f;
            for (int y = 0; y < Rows.Length; y++)
                for (int x = 0; x < Rows[y].Length; x++) {
                    var cell = Rows[y][x];
                    float a = (Width - unit * 11) / 2 + x * unit;
                    float b = (Height - unit * 9) / 2 + y * unit;
                    paint.Color = cell switch {
                        ' ' => Color.Rgb(12, 23, 26), '#' => Color.Rgb(85, 100, 102),
                        '▲' => Color.Rgb(67, 76, 92),
                        '×' => Color.Rgb(94, 65, 58),
                        '≈' => Color.Rgb(45, 105, 135), '+' or '/' => Color.Rgb(132, 104, 66),
                        _ => Color.Rgb(38, 76, 65)
                    };
                    canvas.DrawRect(a + 1, b + 1, a + unit - 1, b + unit - 1, paint);
                    if (cell == '=') {
                        paint.Color = Color.Rgb(215, 166, 106);
                        foreach (float offset in new[] { .2f, .65f }) {
                            canvas.DrawRect(a + unit * offset, b + unit * .1f, a + unit * (offset + .15f), b + unit * .9f, paint);
                            canvas.DrawRect(a, b + unit * offset, a + unit, b + unit * (offset + .15f), paint);
                        }
                        continue;
                    }
                    paint.Color = cell switch {
                        '@' => Amber,
                        '▲' or '×' => Color.White,
                        _ => Color.Rgb(172, 212, 217)
                    };
                    if (cell != '#') canvas.DrawText(cell.ToString(), a + unit / 2, b + .78f * unit, paint);
                }
        }
    }
}
