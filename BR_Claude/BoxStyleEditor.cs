using BeatmapRespacer.Config;

namespace BeatmapRespacer.UI;

/// <summary>カテゴリーごとの box.def 設定(全12項目)エディター。</summary>
internal sealed class BoxStyleEditor : UserControl
{
    private readonly CategoryKind _kind;

    private readonly ComboBox? _titleMode;
    private readonly ComboBox _genreMode;
    private readonly TextBox _genreCustom;
    private readonly CheckBox? _genreFallback;

    private readonly CheckBox? _expArtist, _expArtistUnicode, _expCreator, _expSource, _expStatus, _expStar;
    private readonly NumericUpDown? _expMax;

    private readonly ColorRow _box, _fore, _back;
    private readonly CheckBox _bar;
    private readonly AssetRow _sound, _bg, _barImg, _pop, _diffBg;

    public BoxStyleEditor(CategoryKind kind)
    {
        _kind = kind;
        bool isTitle = kind == CategoryKind.Title;

        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var col = Ui.Column();
        Controls.Add(col);

        // #TITLE (タイトル順のみ)
        if (isTitle)
        {
            _titleMode = Ui.Combo(Choices.Of(("unicode_prefer", "TitleUnicode優先"), ("romaji", "Title (ローマ字)")));
            col.Controls.Add(Ui.Row("#TITLE", _titleMode));
        }

        // #GENRE
        var genreChoices = isTitle
            ? Choices.Of(("source", "ソース"), ("title", "タイトル"), ("custom", "カスタム"), ("none", "なし"))
            : Choices.Of(("title", "タイトル"), ("custom", "カスタム"), ("none", "なし"));
        _genreMode = Ui.Combo(genreChoices);
        _genreCustom = Ui.Text(300);
        var genreRow = Ui.Row("#GENRE", _genreMode);
        col.Controls.Add(genreRow);
        var genreExtra = Ui.Row("", _genreCustom);
        col.Controls.Add(genreExtra);
        if (isTitle)
        {
            _genreFallback = new CheckBox { Text = "ソースが空の場合に #TITLE を使う", AutoSize = true, Margin = new Padding(173, 3, 3, 3) };
            col.Controls.Add(_genreFallback);
        }
        _genreMode.SelectedIndexChanged += (_, _) => UpdateGenreVisibility();

        // #EXPLANATION (タイトル順のみ)
        if (isTitle)
        {
            var group = Ui.Column();
            _expArtist = new CheckBox { Text = "アーティスト", AutoSize = true, Margin = new Padding(3) };
            _expArtistUnicode = new CheckBox { Text = "ArtistUnicode優先", AutoSize = true, Margin = new Padding(3) };
            group.Controls.Add(Ui.Row("", _expArtist, _expArtistUnicode));
            _expCreator = new CheckBox { Text = "譜面製作者", AutoSize = true, Margin = new Padding(3) };
            group.Controls.Add(Ui.Row("", _expCreator));
            _expSource = new CheckBox { Text = "ソース", AutoSize = true, Margin = new Padding(3) };
            group.Controls.Add(Ui.Row("", _expSource));
            _expStatus = new CheckBox { Text = "ステータス", AutoSize = true, Margin = new Padding(3) };
            group.Controls.Add(Ui.Row("", _expStatus));
            _expStar = new CheckBox { Text = "難易度", AutoSize = true, Margin = new Padding(3) };
            _expMax = new NumericUpDown { Minimum = 1, Maximum = 500, Value = 40, Width = 60, Margin = new Padding(3) };
            group.Controls.Add(Ui.Row("", _expStar, new Label { Text = "1行あたりの最大文字数", AutoSize = true, Margin = new Padding(8, 8, 3, 3) }, _expMax));
            col.Controls.Add(Ui.Row("#EXPLANATION", group));
        }

        // 色
        var boxChoices = kind switch
        {
            CategoryKind.Title => Choices.Of(("ranked_status", "ステータス"), ("custom", "カスタム"), ("none", "なし")),
            CategoryKind.Difficulty => Choices.Of(("difficulty_color", "難易度の色"), ("custom", "カスタム"), ("none", "なし")),
            CategoryKind.Status => Choices.Of(("status", "ステータス"), ("custom", "カスタム"), ("none", "なし")),
            _ => Choices.Of(("custom", "カスタム"), ("none", "なし")),
        };
        _box = new ColorRow("#BOXCOLOR", boxChoices, "#ff87c6");
        col.Controls.Add(_box.Row);

        var foreChoices = kind == CategoryKind.Difficulty
            ? Choices.Of(("auto", "自動"), ("osu", "osu!"), ("custom", "カスタム"), ("box_color", "#BOXCOLORと同じ色"), ("borderless", "背景同化 (画像合成)"), ("none", "なし"))
            : Choices.Of(("auto", "自動"), ("custom", "カスタム"), ("box_color", "#BOXCOLORと同じ色"), ("borderless", "背景同化 (画像合成)"), ("none", "なし"));
        _fore = new ColorRow("#FORECOLOR", foreChoices, "#FFFFFF", allowOverlay: true);
        col.Controls.Add(_fore.Row);

        _back = new ColorRow("#BACKCOLOR", Choices.Of(("auto", "自動"), ("custom", "カスタム"), ("box_color", "#BOXCOLORと同じ色"), ("borderless", "フチなし (画像合成)"), ("none", "なし")), "#000000", allowOverlay: true);
        col.Controls.Add(_back.Row);

        _bar = new CheckBox { Text = "有効 (true)", AutoSize = true, Margin = new Padding(3) };
        col.Controls.Add(Ui.Row("#USEBARDECORATION", _bar));

        // 素材
        _sound = new AssetRow("#BOXFOCUSSOUND", isTitle);
        _bg = new AssetRow("#BGIMAGE", isTitle);
        _barImg = new AssetRow("#BARIMAGE", isTitle);
        _pop = new AssetRow("#BOXPOPIMAGE", isTitle);
        _diffBg = new AssetRow("#DIFFBGIMAGE", isTitle);
        foreach (var a in new[] { _sound, _bg, _barImg, _pop, _diffBg }) col.Controls.Add(a.Row);

        UpdateGenreVisibility();
    }

    private void UpdateGenreVisibility()
    {
        var mode = Ui.Value(_genreMode);
        _genreCustom.Visible = mode == "custom";
        if (_genreFallback != null) _genreFallback.Visible = mode == "source";
    }

    public void Load(BoxStyleConfig s)
    {
        if (_titleMode != null) Ui.Select(_titleMode, s.TitleMode ?? "unicode_prefer");
        Ui.Select(_genreMode, s.GenreMode);
        _genreCustom.Text = s.GenreCustom;
        if (_genreFallback != null) _genreFallback.Checked = s.GenreSourceFallbackToTitle ?? false;

        if (_expArtist != null)
        {
            var e = s.Explanation ?? new ExplanationConfig();
            _expArtist.Checked = e.ShowArtist;
            _expArtistUnicode!.Checked = e.ArtistUnicodePrefer;
            _expCreator!.Checked = e.ShowCreator;
            _expSource!.Checked = e.ShowSource;
            _expStatus!.Checked = e.ShowStatus;
            _expStar!.Checked = e.ShowStarRating;
            _expMax!.Value = Math.Clamp(e.StarRatingMaxChars, (int)_expMax.Minimum, (int)_expMax.Maximum);
        }

        _box.Load(s.BoxColorMode, s.BoxColorCustom);
        _fore.Load(s.ForeColorMode, s.ForeColorCustom, s.ForeColorOverlayPath);
        _back.Load(s.BackColorMode, s.BackColorCustom, s.BackColorOverlayPath);
        _bar.Checked = s.UseBarDecoration;
        _sound.Load(s.BoxFocusSound);
        _bg.Load(s.BgImage);
        _barImg.Load(s.BarImage);
        _pop.Load(s.BoxPopImage);
        _diffBg.Load(s.DiffBgImage);
        UpdateGenreVisibility();
    }

    public void Save(BoxStyleConfig s)
    {
        bool isTitle = _kind == CategoryKind.Title;
        s.TitleMode = isTitle && _titleMode != null ? Ui.Value(_titleMode) : null;
        s.GenreMode = Ui.Value(_genreMode);
        s.GenreCustom = _genreCustom.Text.Trim();
        s.GenreSourceFallbackToTitle = isTitle && _genreFallback != null ? _genreFallback.Checked : null;

        if (isTitle && _expArtist != null)
        {
            s.Explanation = new ExplanationConfig
            {
                ShowArtist = _expArtist.Checked,
                ArtistUnicodePrefer = _expArtistUnicode!.Checked,
                ShowCreator = _expCreator!.Checked,
                ShowSource = _expSource!.Checked,
                ShowStatus = _expStatus!.Checked,
                ShowStarRating = _expStar!.Checked,
                StarRatingMaxChars = (int)_expMax!.Value,
            };
        }
        else
        {
            s.Explanation = null;
        }

        (s.BoxColorMode, s.BoxColorCustom, _) = _box.Save();
        (s.ForeColorMode, s.ForeColorCustom, s.ForeColorOverlayPath) = _fore.Save();
        (s.BackColorMode, s.BackColorCustom, s.BackColorOverlayPath) = _back.Save();
        s.UseBarDecoration = _bar.Checked;
        s.BoxFocusSound = _sound.Save();
        s.BgImage = _bg.Save();
        s.BarImage = _barImg.Save();
        s.BoxPopImage = _pop.Save();
        s.DiffBgImage = _diffBg.Save();
    }
}
