using System.IO.Compression;
using NWR.Creatures;
using NWR.Database;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Mobile;

// One active engine per process. Both front ends call the same action loop.
public sealed partial class Midgard : IDisposable
{
    public static readonly string[] Labels = ["↖", "↑", "↗", "←", "Wait", "→", "↙", "↓", "↘"];
    public static readonly string[] Actions = ["Northwest", "North", "Northeast", "West", "Wait", "East", "Southwest", "South", "Southeast"];
    static readonly string[] RussianLabels = ["↖", "↑", "↗", "←", "Ждать", "→", "↙", "↓", "↘"];
    static readonly string[] RussianActions = ["Северо-запад", "Север", "Северо-восток", "Запад", "Ждать",
        "Восток", "Юго-запад", "Юг", "Юго-восток"];
    public string[] DirectionLabels => Language == GameLanguage.Russian ? RussianLabels : Labels;
    public string[] DirectionNames => Language == GameLanguage.Russian ? RussianActions : Actions;
    static readonly int[] Moves = [Directions.DtNorthWest, Directions.DtNorth, Directions.DtNorthEast,
        Directions.DtWest, Directions.DtPlace, Directions.DtEast, Directions.DtSouthWest, Directions.DtSouth, Directions.DtSouthEast];
    static readonly string[] Parts = ["rgp", "rgt", "rgj"];
    NWGameSpace game;
    readonly string root;
    public GameLanguage Language { get; private set; }

    public Midgard(string directory, byte[]? checkpoint = null, GameLanguage language = GameLanguage.English)
    {
        Language = language;
        root = directory;
        AppContext.SetData("NWR.DataRoot", root);
        var data = typeof(Midgard).Assembly;
        foreach (string key in data.GetManifestResourceNames().Where(k => k.StartsWith("data/"))) {
            string path = Path.Combine(root, key[5..]);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var input = data.GetManifestResourceStream(key)!;
            using var output = File.Create(path);
            input.CopyTo(output);
        }
        game = HarnessBootstrap.Init(root, Language);
        ConfigureHost();
        try { Restore(checkpoint); }
        catch { game.Dispose(); throw; }
    }

    void ConfigureHost()
    {
        game.Journal.RequireCompleteFile = true;
        var host = (HeadlessHost)GlobalVars.nwrHost;
        host.TargetRequested = RequestLanding;
        host.RagnarokOutcome = RecordOutcome;
        outcome = null;
    }

    // Slot 8 predates GenCount in UniverseBuilder.Gen_Items. Fill in missing
    // quantities only on a new Viking's loose drops, never on restored saves.
    void InitializeQuickStartLoot()
    {
        for (int i = 0; i < game.LayersCount; i++) {
            var layer = game.GetLayer(i);
            for (int y = 0; y < layer.H; y++)
            for (int x = 0; x < layer.W; x++) {
                var field = layer.GetField(x, y);
                if (!field.LandEntry.Flags.Contains(LandFlags.lsHasItems)) continue;
                for (int n = 0; n < field.Items.Count; n++) {
                    var item = field.Items[n];
                    if (item.Count == 0 && item.Owner == field && field.FindBuilding(item.PosX, item.PosY) == null)
                        item.GenCount();
                }
            }
        }
    }

    public void Restore(byte[]? checkpoint)
    {
        ResetTouch();
        ClearLanding();
        if (checkpoint != null) {
            using var archive = new ZipArchive(new MemoryStream(checkpoint));
            foreach (var part in Parts) {
                var entry = archive.GetEntry("rgame_9." + part)
                    ?? throw new InvalidDataException("Incomplete checkpoint");
                using var input = entry.Open();
                using var output = File.Create(FileName(part));
                input.CopyTo(output);
            }
        }
        MovementFeedback = "";
        ((HeadlessHost)GlobalVars.nwrHost).Messages.Clear();
        game.LoadGame(checkpoint == null ? 8 : 9);
        RestoreOutcome();
        if (checkpoint == null) {
            game.Player.Name = "Erik";
            InitializeQuickStartLoot();
            game.GenLostArtifacts(); // Slot 8 also predates lost artifact placement.
        }
        speaker = null;
        replies.Clear();
    }

    string FileName(string part) => Path.Combine(root, "save", "rgame_9." + part);
    public int Turn => game.Player.Turn;
    public bool Dead => game.Player.State == CreatureState.Dead;
    public string Health => Dead ? L("Dead", "Вы погибли") : $"{L("HP", "ОЗ")} {game.Player.HPCur}/{game.Player.HPMax_Renamed}   {L("MP", "ОМ")} {game.Player.MPCur}/{game.Player.MPMax}";
    public string Position => $"{game.Player.PosX}, {game.Player.PosY}";
    public string Message => Dead ? L("You have died. Open Menu to load a save or start a new game.", "Вы погибли. Откройте меню, чтобы загрузить сохранение или начать новую игру.") :
        ChoosingLanding ? L("Locus Mastery · Tap a tile or open Actions for coordinates.", "Выбор места · Нажмите на клетку или задайте координаты в разделе «Действия».") :
        ForcedTurnPending ? L("Waiting for control to return…", "Ожидание возможности действовать…") :
        Ready && game.ThokkRemovalPending ? BaseLocale.GetStr(RS.rs_ThokkCaptured) :
        ((HeadlessHost)GlobalVars.nwrHost).Messages.LastOrDefault() ?? L("Explore the village.", "Осмотрите деревню.");
    public bool Ready => game.TurnState == TurnState.Wait && game.Player.State is CreatureState.Alive or CreatureState.Undead;

    public string MovementFeedback { get; private set; } = "";

    public void Act(int index)
    {
        MovementFeedback = "";
        if (!Ready || ChoosingLanding || (uint)index >= Moves.Length) return;
        var player = game.Player;
        var before = (player.CurrentField, player.PosX, player.PosY);
        if (index == 4) game.DoPlayerAction(CreatureAction.caWait, 0);
        else game.DoPlayerAction(CreatureAction.caMove, Moves[index]);
        game.ProcessGameStep(delayForcedTurn: false);
        if (index == 4 || before != (player.CurrentField, player.PosX, player.PosY)) return;

        // Match tap inspection. A visited square may now be unseen or covered by fog.
        var direction = Directions.Data[Moves[index]];
        int x = player.PosX + direction.DX, y = player.PosY + direction.DY;
        var field = player.CurrentField;
        var cell = field.IsValid(x, y) && field.GetTile(x, y) is NWTile { FogID: 0 } tile &&
            tile.HasState(BaseTile.TS_SEEN) && !player.CanMove(field, x, y)
            ? Map()[4 + direction.DY][5 + direction.DX] : ' ';
        var reason = cell switch {
            '=' => L("blocked by fence", "мешает ограда"),
            '#' => L("blocked by wall", "мешает стена"),
            '+' => L("closed door", "дверь закрыта"),
            '▲' => L("blocked by mountain", "мешает гора"),
            '♠' => L("blocked by tree", "мешает дерево"),
            '≈' => L("blocked by water", "мешает вода"),
            '|' => L("blocked by gate", "мешают ворота"),
            '×' => L("impassable terrain", "непроходимая местность"),
            _ => L("no movement", "пройти не удалось")
        };
        MovementFeedback = $"{DirectionNames[index]} · {reason}";
    }

    public string[] Map()
    {
        var p = game.Player;
        var field = p.CurrentField;
        var rows = new string[9];
        for (int row = 0; row < 9; row++) {
            var line = new char[11];
            for (int col = 0; col < 11; col++) {
                int x = p.PosX + col - 5, y = p.PosY + row - 4;
                line[col] = ' ';
                if (!field.IsValid(x, y)) continue;
                var tile = field.GetTile(x, y);
                if (x == p.PosX && y == p.PosY) line[col] = '@';
                else if (field.FindCreature(x, y) is NWCreature c && game.IsCreatureVisible(c, tile)) line[col] = 'N';
                else if (tile.HasState(BaseTile.TS_VISITED)) {
                    line[col] = (tile.ForeBase == 0 ? tile.BackBase : tile.ForeBase) switch {
                        PlaceID.pid_Mountain => '▲',
                        PlaceID.pid_Tree or PlaceID.pid_DeadTree or PlaceID.pid_IronTree => '♠',
                        PlaceID.pid_Water => '≈',
                        >= PlaceID.pid_DoorN and <= PlaceID.pid_DoorE => '/',
                        >= PlaceID.pid_DoorN_Closed and <= PlaceID.pid_DoorE_Closed => '+',
                        >= PlaceID.pid_WallN and <= PlaceID.pid_WallSE => '#',
                        >= PlaceID.pid_FenceN and <= PlaceID.pid_FenceSW => '=',
                        >= PlaceID.pid_FenceGateN and <= PlaceID.pid_FenceGateE => '|',
                        // Missing artwork must not make a barrier look like open ground.
                        _ when !p.CanMove(field, x, y) => '×',
                        PlaceID.pid_Floor => '·',
                        _ => '.'
                    };
                }
            }
            rows[row] = new string(line);
        }
        return rows;
    }

    public byte[] Checkpoint()
    {
        if (ChoosingLanding) throw new InvalidOperationException(L("Choose a landing before saving.", "Перед сохранением выберите место прибытия."));
        game.SaveGame(9);
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create)) {
            foreach (var part in Parts) {
                var file = FileName(part);
                zip.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Fastest);
            }
        }
        return buffer.ToArray();
    }

    public void Dispose() { ClearLanding(); game.Dispose(); }
}
