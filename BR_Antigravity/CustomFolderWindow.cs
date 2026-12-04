using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BeatmapRespacer;

/// <summary>
/// 文字の塗りつぶし（#FORECOLOR）と文字の縁（#BACKCOLOR）を正確に描画するプレビュー用コントロール。
/// </summary>
internal sealed class OutlinedTextElement : FrameworkElement
{
    private string _text = "";
    private Brush _fill = Brushes.White;
    private Brush? _stroke = Brushes.Black;
    private double _strokeThickness = 3.5;
    private double _fontSize = 18.0;
    private Typeface _typeface = new(
        new FontFamily("Yu Gothic UI, Meiryo UI, Segoe UI"),
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);

    public void Update(string text, Brush fill, Brush? stroke, double strokeThickness, double fontSize = 18.0)
    {
        _text = text;
        _fill = fill;
        _stroke = stroke;
        _strokeThickness = strokeThickness;
        _fontSize = fontSize;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private FormattedText BuildFormattedText(double maxWidth)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var ft = new FormattedText(
            string.IsNullOrEmpty(_text) ? " " : _text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            _typeface,
            _fontSize,
            _fill,
            dpi)
        {
            Trimming = TextTrimming.CharacterEllipsis,
            MaxLineCount = 1
        };
        if (maxWidth > 10 && !double.IsInfinity(maxWidth))
        {
            ft.MaxTextWidth = maxWidth;
        }
        return ft;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var ft = BuildFormattedText(availableSize.Width);
        double pad = _strokeThickness;
        return new Size(Math.Ceiling(ft.Width + pad * 2), Math.Ceiling(ft.Height + pad * 2));
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var ft = BuildFormattedText(ActualWidth > 10 ? ActualWidth - _strokeThickness * 2 : double.PositiveInfinity);
        var geo = ft.BuildGeometry(new Point(_strokeThickness, _strokeThickness * 0.5));
        if (_stroke != null && _strokeThickness > 0)
        {
            var pen = new Pen(_stroke, _strokeThickness)
            {
                LineJoin = PenLineJoin.Round
            };
            dc.DrawGeometry(null, pen, geo);
        }
        dc.DrawGeometry(_fill, null, geo);
    }
}

public sealed class CustomFolderWindow : Window
{
    public CustomFolderConfig ResultConfig { get; private set; }

    private readonly bool _isDark;
    private bool _suppressEvents;

    private TextBox _txtTitle = null!;
    private TextBox _txtMinStar = null!;
    private TextBox _txtMaxStar = null!;
    private TextBox _txtSearchQuery = null!;
    private ComboBox _cmbSongSort = null!;

    private TextBox _txtGenre = null!;
    private TextBox _txtExplanation = null!;

    private ComboBox _cmbBoxColorMode = null!;
    private FrameworkElement _pnlBoxColorCustom = null!;
    private TextBox _txtBoxColorCustom = null!;
    private TextBlock _lblAvgDiffHint = null!;

    private ComboBox _cmbForeColorMode = null!;
    private FrameworkElement _pnlForeColorCustom = null!;
    private TextBox _txtForeColorCustom = null!;
    private FrameworkElement _pnlForeColorOverlay = null!;
    private TextBox _txtForeColorOverlay = null!;

    private ComboBox _cmbBackColorMode = null!;
    private FrameworkElement _pnlBackColorCustom = null!;
    private TextBox _txtBackColorCustom = null!;
    private FrameworkElement _pnlBackColorOverlay = null!;
    private TextBox _txtBackColorOverlay = null!;

    private Border _previewOuterBox = null!;
    private Border _previewOverlayPlate = null!;
    private OutlinedTextElement _previewOutlinedTitle = null!;
    private TextBlock _previewMeta = null!;

    private CheckBox _chkUseBarDecoration = null!;

    private AssetSelector _assetFocusSound = null!;
    private AssetSelector _assetBgImage = null!;
    private AssetSelector _assetBarImage = null!;
    private AssetSelector _assetBoxPopImage = null!;
    private AssetSelector _assetDiffBgImage = null!;

    private const string ImageFileFilter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All Files|*.*";
    private const string AudioFileFilter = "Audio Files|*.mp3;*.ogg;*.wav;*.flac;*.m4a|All Files|*.*";

    private static readonly ComboOption[] SongSortOptions =
    {
        new("gojuon_asc", "五十音昇順"),
        new("gojuon_desc", "五十音降順"),
        new("gojuon_en_asc", "英語も五十音昇順"),
        new("gojuon_en_desc", "英語も五十音降順"),
        new("romaji_asc", "ローマ字昇順"),
        new("romaji_desc", "ローマ字降順"),
        new("difficulty_asc", "難易度昇順"),
        new("difficulty_desc", "難易度降順")
    };

    private static readonly ComboOption[] CustomAssetOptions =
    {
        new("none", "なし"),
        new("absolute_path", "絶対パス")
    };

    private sealed class AssetSelector
    {
        public ComboBox ModeCombo { get; init; } = null!;
        public FrameworkElement PathRow { get; init; } = null!;
        public TextBox PathTextBox { get; init; } = null!;
    }

    public CustomFolderWindow(CustomFolderConfig initial, bool isDark)
    {
        ResultConfig = initial.Clone();
        _isDark = isDark;
        Title = "カスタムフォルダー設定";
        Width = 780;
        Height = 800;
        MinWidth = 660;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Yu Gothic UI, Meiryo UI, Segoe UI");
        SetResourceReference(BackgroundProperty, "PageBgBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        Utils.ApplyAppIcon(this);

        SourceInitialized += (_, _) => Utils.ApplyWindowTitleBarTheme(this, isDark);

        BuildLayout();
        LoadFromConfig(ResultConfig);
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(20, 16, 16, 16)
        };
        Utils.AttachSmoothTouchpadScroll(scroll);

        var mainStack = new StackPanel { Orientation = Orientation.Vertical };

        // ① 基本・フィルタリング設定カード
        var filterCard = CreateCard("① 基本・フィルタリング設定", out var filterGrid);

        _txtTitle = new TextBox { Tag = "例: 適正難易度 (★4.80～5.20)" };
        _txtTitle.TextChanged += (_, _) => UpdateColorPreview();
        AddFormRow(filterGrid, "#TITLE *", _txtTitle);

        // 最低 / 最高難易度
        var starPanel = new StackPanel { Orientation = Orientation.Horizontal };
        starPanel.Children.Add(CreateInlineLabel("最低:"));
        _txtMinStar = new TextBox { Width = 100, Tag = "0.00 以上" };
        _txtMinStar.TextChanged += (_, _) => OnStarRangeChanged();
        starPanel.Children.Add(_txtMinStar);

        starPanel.Children.Add(CreateInlineLabel("  ～  最高:", leftMargin: 8));
        _txtMaxStar = new TextBox { Width = 100, Tag = "上限なし" };
        _txtMaxStar.TextChanged += (_, _) => OnStarRangeChanged();
        starPanel.Children.Add(_txtMaxStar);
        AddFormRow(filterGrid, "最低 / 最高難易度", starPanel);

        // 検索クエリ
        var queryStack = new StackPanel();
        _txtSearchQuery = new TextBox { Tag = "例: 太鼓の達人 OR \"Taiko no Tatsujin\" BPM>=\"200\" stars>=4.8" };
        var queryHint = CreateHintText("スペース区切りで AND、大文字 OR で優先 OR 結合。\"\" 内はフレーズ検索（演算子無効）。難易度指定時は入力欄より優先。");
        queryStack.Children.Add(_txtSearchQuery);
        queryStack.Children.Add(queryHint);
        AddFormRow(filterGrid, "ワード入力欄\n(検索クエリ)", queryStack);

        _cmbSongSort = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        Utils.PopulateCombo(_cmbSongSort, SongSortOptions, "difficulty_asc");
        AddFormRow(filterGrid, "box 内の並び順", _cmbSongSort);

        mainStack.Children.Add(filterCard);

        // ② box.def スタイル設定カード
        var styleCard = CreateCard("② box.def スタイル設定", out var styleGrid);

        _txtGenre = new TextBox { Tag = "空欄の場合は #GENRE 行を非出力" };
        AddFormRow(styleGrid, "#GENRE", _txtGenre);

        _txtExplanation = new TextBox { Tag = "空欄の場合は #EXPLANATION 行を非出力（改行は \\n）" };
        AddFormRow(styleGrid, "#EXPLANATION", _txtExplanation);

        // カラープレビュー（#BOXCOLOR 背景 + オーバーレイ層 + 文字塗り #FORECOLOR + 文字縁 #BACKCOLOR）
        var previewContainer = new StackPanel();
        _previewOuterBox = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 2, 0, 4)
        };
        _previewOuterBox.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        _previewOverlayPlate = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(12, 6, 12, 6),
            Background = Brushes.Transparent
        };

        _previewOutlinedTitle = new OutlinedTextElement
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };

        _previewOverlayPlate.Child = _previewOutlinedTitle;
        _previewOuterBox.Child = _previewOverlayPlate;

        _previewMeta = new TextBlock
        {
            FontSize = 11.5,
            Margin = new Thickness(2, 2, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        _previewMeta.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

        previewContainer.Children.Add(_previewOuterBox);
        previewContainer.Children.Add(_previewMeta);
        AddFormRow(styleGrid, "カラープレビュー", previewContainer);

        // #BOXCOLOR
        var boxColorStack = new StackPanel();
        _cmbBoxColorMode = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        _cmbBoxColorMode.SelectionChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            OnBoxColorModeChanged();
        };
        _lblAvgDiffHint = CreateHintText("※ 最低難易度と最高難易度の両方を入力すると「難易度の平均値の色」を選択できます。");
        (_pnlBoxColorCustom, _txtBoxColorCustom) = CreateColorPickerRow("#ff87c6");
        boxColorStack.Children.Add(_cmbBoxColorMode);
        boxColorStack.Children.Add(_lblAvgDiffHint);
        boxColorStack.Children.Add(_pnlBoxColorCustom);
        AddFormRow(styleGrid, "#BOXCOLOR", boxColorStack);

        // #FORECOLOR
        var foreColorStack = new StackPanel();
        _cmbForeColorMode = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        _cmbForeColorMode.SelectionChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            SyncForeColorSubRows();
            UpdateColorPreview();
        };
        (_pnlForeColorCustom, _txtForeColorCustom) = CreateColorPickerRow("#FFFFFF");
        (_pnlForeColorOverlay, _txtForeColorOverlay) = CreateOverlayImageRow(
            "※ #BOXCOLOR の上にこの画像を重ねたバー表面色を算出し、文字内側を背景に同化させます（中抜き風など）。");
        foreColorStack.Children.Add(_cmbForeColorMode);
        foreColorStack.Children.Add(_pnlForeColorCustom);
        foreColorStack.Children.Add(_pnlForeColorOverlay);
        AddFormRow(styleGrid, "#FORECOLOR", foreColorStack);

        // #BACKCOLOR
        var backColorStack = new StackPanel();
        _cmbBackColorMode = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        Utils.PopulateCombo(_cmbBackColorMode, new[]
        {
            new ComboOption("auto", "自動"),
            new ComboOption("box_color", "#BOXCOLOR"),
            new ComboOption("borderless", "フチなし"),
            new ComboOption("custom", "カスタム"),
            new ComboOption("none", "なし")
        }, "auto");
        _cmbBackColorMode.SelectionChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            SyncBackColorSubRows();
            UpdateColorPreview();
        };
        (_pnlBackColorCustom, _txtBackColorCustom) = CreateColorPickerRow("#000000");
        (_pnlBackColorOverlay, _txtBackColorOverlay) = CreateOverlayImageRow(
            "※ #BOXCOLOR の上にこの画像を重ねた合成色を算出し、疑似的にフチなし文字にします。");
        backColorStack.Children.Add(_cmbBackColorMode);
        backColorStack.Children.Add(_pnlBackColorCustom);
        backColorStack.Children.Add(_pnlBackColorOverlay);
        AddFormRow(styleGrid, "#BACKCOLOR", backColorStack);

        // #USEBARDECORATION
        _chkUseBarDecoration = new CheckBox();
        _chkUseBarDecoration.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        Utils.ConfigureUseBarDecorationToggle(_chkUseBarDecoration);
        AddFormRow(styleGrid, "#USEBARDECORATION", _chkUseBarDecoration);

        // 素材 5 項目（絶対パス / なし のみ）
        _assetFocusSound = AddAssetRow(styleGrid, "#BOXFOCUSSOUND", AudioFileFilter);
        _assetBgImage = AddAssetRow(styleGrid, "#BGIMAGE", ImageFileFilter);
        _assetBarImage = AddAssetRow(styleGrid, "#BARIMAGE", ImageFileFilter);
        _assetBoxPopImage = AddAssetRow(styleGrid, "#BOXPOPIMAGE", ImageFileFilter);
        _assetDiffBgImage = AddAssetRow(styleGrid, "#DIFFBGIMAGE", ImageFileFilter);

        mainStack.Children.Add(styleCard);
        scroll.Content = mainStack;
        Grid.SetRow(scroll, 0);
        root.Children.Add(scroll);

        // 下部固定バー
        var footer = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 12, 20, 12)
        };
        footer.SetResourceReference(Border.BackgroundProperty, "HeaderBarBgBrush");
        footer.SetResourceReference(Border.BorderBrushProperty, "DividerBrush");

        var btnStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var btnCancel = new Button
        {
            Content = "キャンセル",
            MinWidth = 105,
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        btnCancel.Click += (_, _) =>
        {
            DialogResult = false;
            Close();
        };

        var btnOk = new Button
        {
            Content = "設定を反映",
            MinWidth = 130,
            IsDefault = true
        };
        btnOk.SetResourceReference(StyleProperty, "PrimaryActionButtonStyle");
        btnOk.Click += BtnOk_Click;

        btnStack.Children.Add(btnCancel);
        btnStack.Children.Add(btnOk);
        footer.Child = btnStack;
        Grid.SetRow(footer, 1);
        root.Children.Add(footer);

        Content = root;
    }

    private void LoadFromConfig(CustomFolderConfig cfg)
    {
        _suppressEvents = true;
        try
        {
            _txtTitle.Text = cfg.Title;
            _txtMinStar.Text = cfg.MinStar.HasValue
                ? cfg.MinStar.Value.ToString("0.##", CultureInfo.InvariantCulture)
                : "";
            _txtMaxStar.Text = cfg.MaxStar.HasValue
                ? cfg.MaxStar.Value.ToString("0.##", CultureInfo.InvariantCulture)
                : "";
            _txtSearchQuery.Text = cfg.SearchQuery;
            Utils.SelectComboValue(_cmbSongSort, cfg.SongSort);

            _txtGenre.Text = cfg.Genre;
            _txtExplanation.Text = cfg.Explanation;

            _txtBoxColorCustom.Text = cfg.BoxColorCustom;
            _txtForeColorCustom.Text = cfg.ForeColorCustom;
            _txtForeColorOverlay.Text = cfg.ForeColorOverlayPath;
            _txtBackColorCustom.Text = cfg.BackColorCustom;
            _txtBackColorOverlay.Text = cfg.BackColorOverlayPath;

            PopulateBoxColorOptions(cfg.BoxColorMode);
            PopulateForeColorOptions(cfg.ForeColorMode);
            Utils.SelectComboValue(_cmbBackColorMode, cfg.BackColorMode);

            _pnlBoxColorCustom.Visibility = Utils.GetSelectedValue(_cmbBoxColorMode) == "custom"
                ? Visibility.Visible : Visibility.Collapsed;
            SyncForeColorSubRows();
            SyncBackColorSubRows();

            _chkUseBarDecoration.IsChecked = cfg.UseBarDecoration;

            LoadAsset(_assetFocusSound, cfg.BoxFocusSound);
            LoadAsset(_assetBgImage, cfg.BgImage);
            LoadAsset(_assetBarImage, cfg.BarImage);
            LoadAsset(_assetBoxPopImage, cfg.BoxPopImage);
            LoadAsset(_assetDiffBgImage, cfg.DiffBgImage);
        }
        finally
        {
            _suppressEvents = false;
        }

        UpdateColorPreview();
    }

    private void SyncForeColorSubRows()
    {
        string mode = Utils.GetSelectedValue(_cmbForeColorMode);
        _pnlForeColorCustom.Visibility = mode == "custom" ? Visibility.Visible : Visibility.Collapsed;
        _pnlForeColorOverlay.Visibility = mode == "borderless" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SyncBackColorSubRows()
    {
        string mode = Utils.GetSelectedValue(_cmbBackColorMode);
        _pnlBackColorCustom.Visibility = mode == "custom" ? Visibility.Visible : Visibility.Collapsed;
        _pnlBackColorOverlay.Visibility = mode == "borderless" ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool TryGetValidStarRange(out double? min, out double? max)
    {
        bool okMin = TryParseStarField(_txtMinStar.Text, out min) && (!min.HasValue || min.Value >= 0.0);
        bool okMax = TryParseStarField(_txtMaxStar.Text, out max) && (!max.HasValue || max.Value >= 0.0);
        if (!okMin || !okMax) return false;
        if (min.HasValue && max.HasValue && max.Value < min.Value) return false;
        return true;
    }

    private bool HasBothMinAndMaxStar(out double averageStar)
    {
        averageStar = 0;
        if (TryGetValidStarRange(out double? min, out double? max) && min.HasValue && max.HasValue)
        {
            averageStar = (min.Value + max.Value) / 2.0;
            return true;
        }
        return false;
    }

    private void PopulateBoxColorOptions(string? desiredMode)
    {
        bool bothStars = HasBothMinAndMaxStar(out _);
        _lblAvgDiffHint.Visibility = bothStars ? Visibility.Collapsed : Visibility.Visible;

        var opts = new List<ComboOption>();
        if (bothStars)
        {
            opts.Add(new ComboOption("average_difficulty", "難易度の平均値の色"));
        }
        opts.Add(new ComboOption("custom", "カスタム"));
        opts.Add(new ComboOption("none", "なし"));

        string target = (desiredMode == "average_difficulty" && !bothStars) ? "custom" : (desiredMode ?? "custom");
        Utils.PopulateCombo(_cmbBoxColorMode, opts, target);
    }

    private void PopulateForeColorOptions(string? desiredMode)
    {
        bool allowOsu = Utils.GetSelectedValue(_cmbBoxColorMode) == "average_difficulty";
        var opts = new List<ComboOption> { new("auto", "自動") };
        if (allowOsu)
        {
            opts.Add(new ComboOption("osu", "osu!"));
        }
        opts.Add(new ComboOption("box_color", "#BOXCOLOR"));
        opts.Add(new ComboOption("borderless", "背景同化 (画像合成)"));
        opts.Add(new ComboOption("custom", "カスタム"));
        opts.Add(new ComboOption("none", "なし"));

        string target = (desiredMode == "osu" && !allowOsu) ? "auto" : (desiredMode ?? "auto");
        Utils.PopulateCombo(_cmbForeColorMode, opts, target);
    }

    private void OnStarRangeChanged()
    {
        if (_suppressEvents) return;
        _suppressEvents = true;
        try
        {
            string curBox = Utils.GetSelectedValue(_cmbBoxColorMode, "custom");
            string curFore = Utils.GetSelectedValue(_cmbForeColorMode, "auto");
            PopulateBoxColorOptions(curBox);
            PopulateForeColorOptions(curFore);
            _pnlBoxColorCustom.Visibility = Utils.GetSelectedValue(_cmbBoxColorMode) == "custom"
                ? Visibility.Visible : Visibility.Collapsed;
            SyncForeColorSubRows();
        }
        finally
        {
            _suppressEvents = false;
        }
        UpdateColorPreview();
    }

    private void OnBoxColorModeChanged()
    {
        _suppressEvents = true;
        try
        {
            string curFore = Utils.GetSelectedValue(_cmbForeColorMode, "auto");
            PopulateForeColorOptions(curFore);
            _pnlBoxColorCustom.Visibility = Utils.GetSelectedValue(_cmbBoxColorMode) == "custom"
                ? Visibility.Visible : Visibility.Collapsed;
            SyncForeColorSubRows();
        }
        finally
        {
            _suppressEvents = false;
        }
        UpdateColorPreview();
    }

    private void UpdateColorPreview()
    {
        if (_previewOuterBox == null
            || _cmbBoxColorMode == null
            || _cmbForeColorMode == null
            || _cmbBackColorMode == null
            || _txtBoxColorCustom == null
            || _txtForeColorCustom == null
            || _txtForeColorOverlay == null
            || _txtBackColorCustom == null
            || _txtBackColorOverlay == null)
        {
            return;
        }

        bool hasAvg = HasBothMinAndMaxStar(out double avgStar);
        string boxMode = Utils.GetSelectedValue(_cmbBoxColorMode, "custom");
        string? resolvedBox = boxMode switch
        {
            "average_difficulty" when hasAvg => ColorAndTextFormatter.GetStarRatingBoxColorHex(avgStar),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(_txtBoxColorCustom.Text, "#FF87C6"),
            _ => null
        };

        string foreMode = Utils.GetSelectedValue(_cmbForeColorMode, "auto");
        string? resolvedFore = foreMode switch
        {
            "auto" => ColorAndTextFormatter.ComputeAutoForeColorHex(resolvedBox),
            "osu" when boxMode == "average_difficulty" && hasAvg => ColorAndTextFormatter.GetOsuStarForeColorHex(avgStar),
            "box_color" => ColorAndTextFormatter.ComputeSameAsBoxColorHex(resolvedBox, "#FFFFFF"),
            "borderless" => ColorAndTextFormatter.ComputeBorderlessColorHex(resolvedBox, _txtForeColorOverlay.Text, "#FFFFFF"),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(_txtForeColorCustom.Text, "#FFFFFF"),
            _ => null
        };

        string backMode = Utils.GetSelectedValue(_cmbBackColorMode, "auto");
        string? resolvedBack = backMode switch
        {
            "auto" => ColorAndTextFormatter.ComputeAutoBackColorHex(resolvedBox),
            "box_color" => ColorAndTextFormatter.ComputeSameAsBoxColorHex(resolvedBox, "#620616"),
            "borderless" => ColorAndTextFormatter.ComputeBorderlessColorHex(resolvedBox, _txtBackColorOverlay.Text, "#620616"),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(_txtBackColorCustom.Text, "#000000"),
            _ => null
        };

        // 外側のバー背景は #BOXCOLOR
        _previewOuterBox.Background = HexToWpfBrush(resolvedBox ?? "#3A3F4B");

        // フチなし用のオーバーレイ画像が設定されている場合は内側の重ねレイヤーもプレビュー反映
        string? activeOverlayPath = backMode == "borderless"
            ? _txtBackColorOverlay.Text
            : (foreMode == "borderless" ? _txtForeColorOverlay.Text : null);

        if (!string.IsNullOrWhiteSpace(activeOverlayPath)
            && ColorAndTextFormatter.TrySampleOverlayColor(activeOverlayPath, out System.Drawing.Color ov))
        {
            _previewOverlayPlate.Background = new SolidColorBrush(Color.FromArgb(ov.A, ov.R, ov.G, ov.B));
        }
        else
        {
            _previewOverlayPlate.Background = Brushes.Transparent;
        }

        // 文字の塗り (#FORECOLOR) と文字の縁 (#BACKCOLOR) を描画
        string titleText = string.IsNullOrWhiteSpace(_txtTitle.Text) ? "カスタムフォルダー プレビュー" : _txtTitle.Text.Trim();
        Brush fillBrush = HexToWpfBrush(resolvedFore ?? "#FFFFFF");
        Brush? strokeBrush = resolvedBack != null ? HexToWpfBrush(resolvedBack) : null;
        double strokeThickness = resolvedBack != null ? 4.0 : 0.0;
        _previewOutlinedTitle.Update(titleText, fillBrush, strokeBrush, strokeThickness, fontSize: 17.5);

        _previewMeta.Text = $"BOX(背景): {resolvedBox ?? "なし"}   /   FORE(文字): {resolvedFore ?? "なし"}   /   BACK(文字フチ): {resolvedBack ?? "なし"}";
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_txtTitle.Text))
        {
            ThemedMessageWindow.Show(this, "入力エラー", "#TITLE を入力してください。", MessageKind.Warning, _isDark);
            _txtTitle.Focus();
            return;
        }

        if (!TryParseStarField(_txtMinStar.Text, out double? minStar) || (minStar.HasValue && minStar.Value < 0.0))
        {
            ThemedMessageWindow.Show(this, "入力エラー", "最低難易度は空欄、または 0.00 以上の実数を入力してください。", MessageKind.Warning, _isDark);
            _txtMinStar.Focus();
            return;
        }

        if (!TryParseStarField(_txtMaxStar.Text, out double? maxStar) || (maxStar.HasValue && maxStar.Value < 0.0))
        {
            ThemedMessageWindow.Show(this, "入力エラー", "最高難易度は空欄、または 0.00 以上の実数を入力してください。", MessageKind.Warning, _isDark);
            _txtMaxStar.Focus();
            return;
        }

        if (minStar.HasValue && maxStar.HasValue && maxStar.Value < minStar.Value)
        {
            ThemedMessageWindow.Show(this, "入力エラー", "最高難易度には最低難易度以上の数値を入力してください。", MessageKind.Warning, _isDark);
            _txtMaxStar.Focus();
            return;
        }

        if (Utils.GetSelectedValue(_cmbForeColorMode) == "borderless"
            && (string.IsNullOrWhiteSpace(_txtForeColorOverlay.Text) || !File.Exists(_txtForeColorOverlay.Text.Trim())))
        {
            ThemedMessageWindow.Show(this, "入力エラー", "#FORECOLOR で「背景同化 (画像合成)」を選択した場合は、重ね合わせるスキン画像のパスを指定してください。", MessageKind.Warning, _isDark);
            _txtForeColorOverlay.Focus();
            return;
        }

        if (Utils.GetSelectedValue(_cmbBackColorMode) == "borderless"
            && (string.IsNullOrWhiteSpace(_txtBackColorOverlay.Text) || !File.Exists(_txtBackColorOverlay.Text.Trim())))
        {
            ThemedMessageWindow.Show(this, "入力エラー", "#BACKCOLOR で「フチなし」を選択した場合は、重ね合わせるスキン画像のパスを指定してください。", MessageKind.Warning, _isDark);
            _txtBackColorOverlay.Focus();
            return;
        }

        if (!ValidateAsset(_assetFocusSound, "#BOXFOCUSSOUND")
            || !ValidateAsset(_assetBgImage, "#BGIMAGE")
            || !ValidateAsset(_assetBarImage, "#BARIMAGE")
            || !ValidateAsset(_assetBoxPopImage, "#BOXPOPIMAGE")
            || !ValidateAsset(_assetDiffBgImage, "#DIFFBGIMAGE"))
        {
            return;
        }

        ResultConfig = new CustomFolderConfig
        {
            Title = _txtTitle.Text.Trim(),
            MinStar = minStar,
            MaxStar = maxStar,
            SearchQuery = _txtSearchQuery.Text.Trim(),
            SongSort = Utils.GetSelectedValue(_cmbSongSort, "difficulty_asc"),
            Genre = _txtGenre.Text.Trim(),
            Explanation = _txtExplanation.Text.Trim(),
            BoxColorMode = Utils.GetSelectedValue(_cmbBoxColorMode, "custom"),
            BoxColorCustom = _txtBoxColorCustom.Text.Trim(),
            ForeColorMode = Utils.GetSelectedValue(_cmbForeColorMode, "auto"),
            ForeColorCustom = _txtForeColorCustom.Text.Trim(),
            ForeColorOverlayPath = _txtForeColorOverlay.Text.Trim(),
            BackColorMode = Utils.GetSelectedValue(_cmbBackColorMode, "auto"),
            BackColorCustom = _txtBackColorCustom.Text.Trim(),
            BackColorOverlayPath = _txtBackColorOverlay.Text.Trim(),
            UseBarDecoration = _chkUseBarDecoration.IsChecked == true,
            BoxFocusSound = ReadAsset(_assetFocusSound),
            BgImage = ReadAsset(_assetBgImage),
            BarImage = ReadAsset(_assetBarImage),
            BoxPopImage = ReadAsset(_assetBoxPopImage),
            DiffBgImage = ReadAsset(_assetDiffBgImage)
        };

        DialogResult = true;
        Close();
    }

    private bool ValidateAsset(AssetSelector row, string label)
    {
        if (Utils.GetSelectedValue(row.ModeCombo) == "absolute_path")
        {
            string p = row.PathTextBox.Text.Trim();
            if (string.IsNullOrEmpty(p) || !Path.IsPathRooted(p))
            {
                ThemedMessageWindow.Show(this, "入力エラー", $"{label} に有効な絶対パスを指定してください（相対パスは非対応です）。", MessageKind.Warning, _isDark);
                row.PathTextBox.Focus();
                return false;
            }
        }
        return true;
    }

    private (FrameworkElement Row, TextBox TextBox) CreateColorPickerRow(string defaultHex)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 6, 0, 2),
            Visibility = Visibility.Collapsed
        };

        var txt = new TextBox { Width = 120, Text = defaultHex };
        var swatch = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(8, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        swatch.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

        var btnPick = new Button { Content = "色選択...", MinWidth = 76 };

        void Refresh()
        {
            if (ColorAndTextFormatter.TryParseHexColor(txt.Text, out System.Drawing.Color c))
            {
                swatch.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            }
            UpdateColorPreview();
        }

        txt.TextChanged += (_, _) => Refresh();
        btnPick.Click += (_, _) =>
        {
            string? picked = Utils.PickColorHex(txt.Text, this, _isDark);
            if (!string.IsNullOrEmpty(picked)) txt.Text = picked;
        };
        Refresh();

        panel.Children.Add(txt);
        panel.Children.Add(swatch);
        panel.Children.Add(btnPick);
        return (panel, txt);
    }

    private (FrameworkElement Row, TextBox TextBox) CreateOverlayImageRow(string hintText)
    {
        var stack = new StackPanel
        {
            Margin = new Thickness(0, 6, 0, 2),
            Visibility = Visibility.Collapsed
        };

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var txt = new TextBox { Tag = "重ねるスキン画像（PNG等）のパスを入力または参照" };
        txt.TextChanged += (_, _) => UpdateColorPreview();

        var btn = new Button { Content = "参照...", MinWidth = 72, Margin = new Thickness(8, 0, 0, 0) };
        btn.Click += (_, _) =>
        {
            string? selected = Utils.BrowseFile(txt.Text, ImageFileFilter, this);
            if (!string.IsNullOrEmpty(selected)) txt.Text = selected;
        };

        Grid.SetColumn(txt, 0);
        Grid.SetColumn(btn, 1);
        g.Children.Add(txt);
        g.Children.Add(btn);

        var hint = CreateHintText(hintText);
        stack.Children.Add(g);
        stack.Children.Add(hint);
        return (stack, txt);
    }

    private AssetSelector AddAssetRow(Grid grid, string label, string filter)
    {
        var stack = new StackPanel();
        var cmb = new ComboBox { Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
        Utils.PopulateCombo(cmb, CustomAssetOptions, "none");

        var pathGrid = new Grid
        {
            Margin = new Thickness(0, 6, 0, 2),
            Visibility = Visibility.Collapsed
        };
        pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var txtPath = new TextBox { Tag = "絶対パスを入力（出力時に相対パスへ自動変換）" };
        var btnBrowse = new Button { Content = "参照...", MinWidth = 72, Margin = new Thickness(8, 0, 0, 0) };
        btnBrowse.Click += (_, _) =>
        {
            string? selected = Utils.BrowseFile(txtPath.Text, filter, this);
            if (!string.IsNullOrEmpty(selected)) txtPath.Text = selected;
        };

        Grid.SetColumn(txtPath, 0);
        Grid.SetColumn(btnBrowse, 1);
        pathGrid.Children.Add(txtPath);
        pathGrid.Children.Add(btnBrowse);

        cmb.SelectionChanged += (_, _) =>
        {
            pathGrid.Visibility = Utils.GetSelectedValue(cmb) == "absolute_path"
                ? Visibility.Visible : Visibility.Collapsed;
        };

        stack.Children.Add(cmb);
        stack.Children.Add(pathGrid);
        AddFormRow(grid, label, stack);

        return new AssetSelector
        {
            ModeCombo = cmb,
            PathRow = pathGrid,
            PathTextBox = txtPath
        };
    }

    private static void LoadAsset(AssetSelector row, AssetRefConfig cfg)
    {
        string mode = string.Equals(cfg.Mode, "absolute_path", StringComparison.OrdinalIgnoreCase)
            ? "absolute_path" : "none";
        Utils.SelectComboValue(row.ModeCombo, mode);
        row.PathTextBox.Text = cfg.Path ?? "";
        row.PathRow.Visibility = mode == "absolute_path" ? Visibility.Visible : Visibility.Collapsed;
    }

    private static AssetRefConfig ReadAsset(AssetSelector row)
    {
        string mode = Utils.GetSelectedValue(row.ModeCombo, "none");
        return new AssetRefConfig
        {
            Mode = mode,
            Path = mode == "absolute_path" ? row.PathTextBox.Text.Trim() : ""
        };
    }

    private static Border CreateCard(string title, out Grid contentGrid)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 14)
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var stack = new StackPanel();
        var header = new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        contentGrid = new Grid();
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
        contentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        stack.Children.Add(header);
        stack.Children.Add(contentGrid);
        card.Child = stack;
        return card;
    }

    private static void AddFormRow(Grid grid, string labelText, UIElement control)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var lbl = new TextBlock
        {
            Text = labelText,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 6, 12, 10),
            TextWrapping = TextWrapping.Wrap
        };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        Utils.ApplyBoxDefTooltipIfApplicable(lbl, labelText);

        if (control is FrameworkElement fe)
        {
            fe.Margin = new Thickness(0, 0, 0, 10);
        }

        Grid.SetRow(lbl, row);
        Grid.SetColumn(lbl, 0);
        Grid.SetRow(control, row);
        Grid.SetColumn(control, 1);
        grid.Children.Add(lbl);
        grid.Children.Add(control);
    }

    private static TextBlock CreateInlineLabel(string text, double leftMargin = 0)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(leftMargin, 0, 6, 0)
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        return tb;
    }

    private static TextBlock CreateHintText(string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        return tb;
    }

    private static SolidColorBrush HexToWpfBrush(string hex)
    {
        if (ColorAndTextFormatter.TryParseHexColor(hex, out System.Drawing.Color c))
        {
            return new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
        }
        return new SolidColorBrush(Colors.Gray);
    }

    private static bool TryParseStarField(string raw, out double? val)
    {
        val = null;
        if (string.IsNullOrWhiteSpace(raw)) return true;
        if (double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
            && !double.IsNaN(d) && !double.IsInfinity(d))
        {
            val = d;
            return true;
        }
        return false;
    }
}
