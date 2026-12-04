using System.Globalization;

namespace BeatmapRespacer.UI;

public enum CategoryKind
{
    Title,
    Difficulty,
    Status,
    Collection,
    Custom,
}

/// <summary>コンボボックスの選択肢(値と表示名)</summary>
internal sealed class Choice
{
    public string Value { get; }
    public string Label { get; }

    public Choice(string value, string label)
    {
        Value = value;
        Label = label;
    }

    public override string ToString() => Label;
}

internal static class Choices
{
    public static Choice[] Of(params (string Value, string Label)[] items) =>
        items.Select(i => new Choice(i.Value, i.Label)).ToArray();

    public static readonly Choice[] Gojuon =
        Of(("gojuon_asc", "五十音 昇順"), ("gojuon_desc", "五十音 降順"));
    public static readonly Choice[] GojuonEn =
        Of(("gojuon_en_asc", "英語も五十音 昇順"), ("gojuon_en_desc", "英語も五十音 降順"));
    public static readonly Choice[] Romaji =
        Of(("romaji_asc", "ローマ字 昇順"), ("romaji_desc", "ローマ字 降順"));
    public static readonly Choice[] Difficulty =
        Of(("difficulty_asc", "難易度 昇順"), ("difficulty_desc", "難易度 降順"));
    public static readonly Choice[] CollectionOrder =
        Of(("collection_order", "osu!コレクション順"));

    public static Choice[] Concat(params Choice[][] sets) => sets.SelectMany(x => x).ToArray();
}

internal static class Ui
{
    public static ComboBox Combo(IEnumerable<Choice> choices, int width = 200)
    {
        var cb = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            Margin = new Padding(3, 3, 3, 3),
        };
        foreach (var c in choices) cb.Items.Add(c);
        if (cb.Items.Count > 0) cb.SelectedIndex = 0;
        return cb;
    }

    public static void Select(ComboBox cb, string? value)
    {
        for (int i = 0; i < cb.Items.Count; i++)
        {
            if (cb.Items[i] is Choice c && string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase))
            {
                cb.SelectedIndex = i;
                return;
            }
        }
        if (cb.Items.Count > 0) cb.SelectedIndex = 0;
    }

    public static string Value(ComboBox cb) => (cb.SelectedItem as Choice)?.Value ?? "";

    public static TextBox Text(int width = 300) => new() { Width = width, Margin = new Padding(3) };

    public static Label Label(string text, int width = 170) => new()
    {
        Text = text,
        Width = width,
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Margin = new Padding(3),
        Height = 24,
    };

    public static FlowLayoutPanel Row(string label, params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
        };
        if (label.Length > 0) row.Controls.Add(Label(label));
        row.Controls.AddRange(controls);
        return row;
    }

    public static FlowLayoutPanel Column()
    {
        return new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0),
        };
    }

    public static string? PickFolder(string? initial)
    {
        using var dlg = new FolderBrowserDialog();
        if (!string.IsNullOrWhiteSpace(initial) && Directory.Exists(initial)) dlg.SelectedPath = initial;
        return dlg.ShowDialog() == DialogResult.OK ? dlg.SelectedPath : null;
    }

    public static string? PickFile(string? initial, string filter)
    {
        using var dlg = new OpenFileDialog { Filter = filter };
        if (!string.IsNullOrWhiteSpace(initial))
        {
            try
            {
                var dir = Path.GetDirectoryName(initial);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
            }
            catch { /* 無視 */ }
        }
        return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
    }

    /// <summary>空欄 → null、数値 → 値、不正 → ok=false</summary>
    public static bool TryParseOptionalDouble(string text, out double? value)
    {
        value = null;
        var t = text.Trim().Replace(',', '.');
        if (t.Length == 0) return true;
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
        {
            value = v;
            return true;
        }
        return false;
    }

    public static string FormatDouble(double? v) =>
        v.HasValue ? v.Value.ToString("0.##", CultureInfo.InvariantCulture) : "";
}

/// <summary>素材参照(モード + 絶対パス)の1行</summary>
internal sealed class AssetRow
{
    public FlowLayoutPanel Row { get; }
    private readonly ComboBox _mode;
    private readonly TextBox _path;

    public AssetRow(string label, bool allowBeatmap)
    {
        var choices = allowBeatmap
            ? Choices.Of(("beatmap", "Beatmap"), ("absolute_path", "絶対パス"), ("none", "なし"))
            : Choices.Of(("absolute_path", "絶対パス"), ("none", "なし"));
        _mode = Ui.Combo(choices, 140);
        _path = Ui.Text(360);
        Row = Ui.Row(label, _mode, _path);
        _mode.SelectedIndexChanged += (_, _) => UpdateVisibility();
        UpdateVisibility();
    }

    private void UpdateVisibility() => _path.Visible = Ui.Value(_mode) == "absolute_path";

    public void Load(Config.AssetConfig a)
    {
        Ui.Select(_mode, a.Mode);
        _path.Text = a.Path ?? "";
        UpdateVisibility();
    }

    public Config.AssetConfig Save() => new()
    {
        Mode = Ui.Value(_mode),
        Path = _path.Text.Trim(),
    };
}

/// <summary>#BOXCOLOR / #FORECOLOR / #BACKCOLOR の1行(モード + カスタム色 + オーバーレイ画像パス)</summary>
internal sealed class ColorRow
{
    public FlowLayoutPanel Row { get; }
    public ComboBox Mode { get; }
    private readonly TextBox _custom;
    private readonly TextBox? _overlay;
    private readonly Button? _overlayBrowse;

    public ColorRow(string label, IEnumerable<Choice> choices, string customDefault, bool allowOverlay = false)
    {
        Mode = Ui.Combo(choices, 200);
        _custom = Ui.Text(100);
        _custom.Text = customDefault;

        if (allowOverlay)
        {
            _overlay = Ui.Text(220);
            _overlay.PlaceholderText = "スキンのオーバーレイ画像パス";
            _overlayBrowse = new Button { Text = "参照...", AutoSize = true, Margin = new Padding(3) };
            _overlayBrowse.Click += (_, _) =>
            {
                var p = Ui.PickFile(_overlay.Text, "画像ファイル|*.png;*.jpg;*.jpeg;*.bmp;*.webp|すべてのファイル|*.*");
                if (p != null) _overlay.Text = p;
            };
            Row = Ui.Row(label, Mode, _custom, _overlay, _overlayBrowse);
        }
        else
        {
            Row = Ui.Row(label, Mode, _custom);
        }

        Mode.SelectedIndexChanged += (_, _) => UpdateVisibility();
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        var mode = Ui.Value(Mode);
        _custom.Visible = mode == "custom";
        bool showOverlay = mode == "borderless";
        if (_overlay != null) _overlay.Visible = showOverlay;
        if (_overlayBrowse != null) _overlayBrowse.Visible = showOverlay;
    }

    public void Load(string mode, string custom, string overlayPath = "")
    {
        Ui.Select(Mode, mode);
        _custom.Text = custom;
        if (_overlay != null) _overlay.Text = overlayPath ?? "";
        UpdateVisibility();
    }

    public (string Mode, string Custom, string OverlayPath) Save() =>
        (Ui.Value(Mode), _custom.Text.Trim(), _overlay?.Text.Trim() ?? "");
}
