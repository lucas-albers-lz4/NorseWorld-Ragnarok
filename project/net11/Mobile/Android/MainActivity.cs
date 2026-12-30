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
        village.SetFrame(game.Render());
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
        readonly Bitmap bitmap = Bitmap.CreateBitmap(Midgard.Width, Midgard.Height, Bitmap.Config.Argb8888!);
        readonly Paint paint = new() { FilterBitmap = false, AntiAlias = false };
        readonly Rect target = new();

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
