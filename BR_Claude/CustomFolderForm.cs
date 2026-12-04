using BeatmapRespacer.Config;

namespace BeatmapRespacer.UI;

/// <summary>カスタムフォルダーの追加・編集ダイアログ。</summary>
internal sealed class CustomFolderForm : Form
{
    private readonly TextBox _title = Ui.Text(420);
    private readonly TextBox _min = Ui.Text(80);
    private readonly TextBox _max = Ui.Text(80);
    private readonly TextBox _query = Ui.Text(520);
    private readonly ComboBox _sort;
    private readonly TextBox _genre = Ui.Text(420);
    private readonly TextBox _explanation = Ui.Text(520);
    private readonly ColorRow _box;
    private readonly ColorRow _fore;
    private readonly ColorRow _back;
    private readonly CheckBox _bar = new() { Text = "有効 (true)", AutoSize = true, Margin = new Padding(3) };
    private readonly AssetRow _sound = new("#BOXFOCUSSOUND", false);
    private readonly AssetRow _bg = new("#BGIMAGE", false);
    private readonly AssetRow _barImg = new("#BARIMAGE", false);
    private readonly AssetRow _pop = new("#BOXPOPIMAGE", false);
    private readonly AssetRow _diffBg = new("#DIFFBGIMAGE", false);

    public CustomFolderConfig Result { get; private set; }

    public CustomFolderForm(CustomFolderConfig? source)
    {
        Text = source == null ? "カスタムフォルダーの追加" : "カスタムフォルダーの編集";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        AutoScroll = true;
        ClientSize = new Size(760, 640);

        _sort = Ui.Combo(Choices.Concat(Choices.Gojuon, Choices.GojuonEn, Choices.Romaji, Choices.Difficulty));
        _box = new ColorRow("#BOXCOLOR",
            Choices.Of(("average_difficulty", "難易度の平均値の色"), ("custom", "カスタム"), ("none", "なし")), "#ff87c6");
        _fore = new ColorRow("#FORECOLOR",
            Choices.Of(("auto", "自動"), ("osu", "osu!(平均値の色選択時のみ)"), ("custom", "カスタム"), ("box_color", "#BOXCOLORと同じ色"), ("borderless", "背景同化 (画像合成)"), ("none", "なし")), "#FFFFFF", allowOverlay: true);
        _back = new ColorRow("#BACKCOLOR",
            Choices.Of(("auto", "自動"), ("custom", "カスタム"), ("box_color", "#BOXCOLORと同じ色"), ("borderless", "フチなし (画像合成)"), ("none", "なし")), "#000000", allowOverlay: true);

        var col = Ui.Column();
        col.Location = new Point(10, 10);
        col.Controls.Add(Ui.Row("#TITLE", _title));
        col.Controls.Add(Ui.Row("最低難易度", _min,
            new Label { Text = "最高難易度", AutoSize = true, Margin = new Padding(12, 8, 3, 3) }, _max));
        col.Controls.Add(Ui.Row("ワード入力欄(検索)", _query));
        col.Controls.Add(Ui.Row("曲の並び順", _sort));
        col.Controls.Add(Ui.Row("#GENRE", _genre));
        col.Controls.Add(Ui.Row("#EXPLANATION", _explanation));
        col.Controls.Add(_box.Row);
        col.Controls.Add(_fore.Row);
        col.Controls.Add(_back.Row);
        col.Controls.Add(Ui.Row("#USEBARDECORATION", _bar));
        foreach (var a in new[] { _sound, _bg, _barImg, _pop, _diffBg }) col.Controls.Add(a.Row);

        var ok = new Button { Text = "OK", Width = 90, DialogResult = DialogResult.None };
        var cancel = new Button { Text = "キャンセル", Width = 90, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => OnOk();
        col.Controls.Add(Ui.Row("", ok, cancel));
        Controls.Add(col);
        AcceptButton = ok;
        CancelButton = cancel;

        var cfg = source ?? new CustomFolderConfig { Title = "", BoxColorMode = "none" };
        Result = cfg;
        Load(cfg);
    }

    private void Load(CustomFolderConfig c)
    {
        _title.Text = c.Title;
        _min.Text = Ui.FormatDouble(c.MinStar);
        _max.Text = Ui.FormatDouble(c.MaxStar);
        _query.Text = c.SearchQuery;
        Ui.Select(_sort, c.SongSort);
        _genre.Text = c.Genre;
        _explanation.Text = c.Explanation;
        _box.Load(c.BoxColorMode, c.BoxColorCustom);
        _fore.Load(c.ForeColorMode, c.ForeColorCustom, c.ForeColorOverlayPath);
        _back.Load(c.BackColorMode, c.BackColorCustom, c.BackColorOverlayPath);
        _bar.Checked = c.UseBarDecoration;
        _sound.Load(c.BoxFocusSound);
        _bg.Load(c.BgImage);
        _barImg.Load(c.BarImage);
        _pop.Load(c.BoxPopImage);
        _diffBg.Load(c.DiffBgImage);
    }

    private void OnOk()
    {
        if (!Ui.TryParseOptionalDouble(_min.Text, out var min) || (min.HasValue && min.Value < 0))
        {
            MessageBox.Show(this, "最低難易度は 0.00 以上の数値か空欄にしてください。", Text);
            return;
        }
        if (!Ui.TryParseOptionalDouble(_max.Text, out var max))
        {
            MessageBox.Show(this, "最高難易度は数値か空欄にしてください。", Text);
            return;
        }
        if (min.HasValue && max.HasValue && max.Value < min.Value)
        {
            MessageBox.Show(this, "最高難易度は最低難易度以上にしてください。", Text);
            return;
        }
        var (boxMode, boxCustom, _) = _box.Save();
        if (boxMode == "average_difficulty" && !(min.HasValue && max.HasValue))
        {
            MessageBox.Show(this, "「難易度の平均値の色」は最低・最高難易度の両方を入力した場合のみ選択できます。", Text);
            return;
        }
        var (foreMode, foreCustom, foreOverlay) = _fore.Save();
        if (foreMode == "osu" && boxMode != "average_difficulty")
        {
            MessageBox.Show(this, "#FORECOLOR の osu! は、#BOXCOLOR が「難易度の平均値の色」のときのみ選択できます。", Text);
            return;
        }
        var (backMode, backCustom, backOverlay) = _back.Save();

        Result = new CustomFolderConfig
        {
            Title = _title.Text.Trim(),
            MinStar = min,
            MaxStar = max,
            SearchQuery = _query.Text.Trim(),
            SongSort = Ui.Value(_sort),
            Genre = _genre.Text.Trim(),
            Explanation = _explanation.Text.Trim(),
            BoxColorMode = boxMode,
            BoxColorCustom = boxCustom,
            ForeColorMode = foreMode,
            ForeColorCustom = foreCustom,
            ForeColorOverlayPath = foreOverlay,
            BackColorMode = backMode,
            BackColorCustom = backCustom,
            BackColorOverlayPath = backOverlay,
            UseBarDecoration = _bar.Checked,
            BoxFocusSound = _sound.Save(),
            BgImage = _bg.Save(),
            BarImage = _barImg.Save(),
            BoxPopImage = _pop.Save(),
            DiffBgImage = _diffBg.Save(),
        };
        DialogResult = DialogResult.OK;
        Close();
    }
}
