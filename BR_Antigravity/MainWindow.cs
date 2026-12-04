using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BeatmapRespacer;

public sealed class MainWindow : Window
{
    private readonly ConfigManager _configMgr;
    private bool _isDark;
    private bool _isInitialized;

    // 上部バー・下部バー
    private CheckBox _chkDarkMode = null!;
    private TextBlock _lblStatus = null!;
    private Button _btnSaveOnly = null!;
    private Button _btnSaveAndRun = null!;
    internal ScrollViewer MainScrollViewer { get; private set; } = null!;

    // ① 全体設定
    private TextBox _txtRealmPath = null!;
    private TextBox _txtOsuTaikoPath = null!;
    private CheckBox _chkUseOsuTaikoForTitle = null!;
    private TextBox _txtOutputPath = null!;
    private NumericSpinner _numTargetStar = null!;
    private CheckBox _chkDeleteDisabled = null!;

    // ② カテゴリー アコーディオン 5 種
    private AccordionSection _secTitle = null!;
    private AccordionSection _secDifficulty = null!;
    private AccordionSection _secStatus = null!;
    private AccordionSection _secCollection = null!;
    private AccordionSection _secCustom = null!;

    // 1. タイトル順
    private TextBox _txtTitleCatName = null!;
    private ComboBox _cmbTitleBoxSort = null!;
    private ComboBox _cmbTitleSongSort = null!;
    private ComboBox _cmbTitleMode = null!;
    private CheckBox _chkExpArtist = null!;
    private CheckBox _chkExpArtistUnicode = null!;
    private CheckBox _chkExpCreator = null!;
    private CheckBox _chkExpSource = null!;
    private CheckBox _chkExpStatus = null!;
    private CheckBox _chkExpStar = null!;
    private NumericSpinner _numExpStarMaxChars = null!;
    private CommonBoxStyleUi _titleStyleUi = null!;
    private CustomFolderEditorUi _titleCustomFolders = null!;

    // 2. 難易度順
    private TextBox _txtDiffCatName = null!;
    private ComboBox _cmbDiffBoxSort = null!;
    private ComboBox _cmbDiffSongSort = null!;
    private CommonBoxStyleUi _diffStyleUi = null!;
    private CustomFolderEditorUi _diffCustomFolders = null!;

    // 3. ステータス別
    private TextBox _txtStatusCatName = null!;
    private ComboBox _cmbStatusSongSort = null!;
    private CommonBoxStyleUi _statusStyleUi = null!;
    private CustomFolderEditorUi _statusCustomFolders = null!;

    // 4. コレクション
    private TextBox _txtColCatName = null!;
    private ComboBox _cmbColBoxSort = null!;
    private ComboBox _cmbColSongSort = null!;
    private CommonBoxStyleUi _colStyleUi = null!;
    private CustomFolderEditorUi _colCustomFolders = null!;

    // 5. カスタム
    private TextBox _txtCustomCatName = null!;
    private CustomFolderEditorUi _customCatFolders = null!;

    private sealed class AccordionSection
    {
        public Border Card { get; init; } = null!;
        public TextBlock Arrow { get; init; } = null!;
        public RotateTransform ArrowRotate { get; init; } = null!;
        public CheckBox EnabledToggle { get; init; } = null!;
        public TextBlock StatusBadge { get; init; } = null!;
        public Border BodyContainer { get; init; } = null!;
        public bool IsExpandedWhenEnabled { get; set; } = true;
        public Func<int> CustomFolderCountGetter { get; set; } = () => 0;

        private bool? _lastShownState;

        public void RefreshState(bool animate = false)
        {
            bool enabled = EnabledToggle.IsChecked == true;
            bool showBody = enabled && IsExpandedWhenEnabled;

            int cfCount = CustomFolderCountGetter();
            StatusBadge.Text = enabled
                ? (cfCount > 0 ? $"有効  |  カスタム {cfCount} 件" : "有効")
                : "無効";

            double targetAngle = showBody ? 0.0 : -90.0;
            bool stateChanged = _lastShownState.HasValue && _lastShownState.Value != showBody;
            _lastShownState = showBody;

            if (!animate || !stateChanged)
            {
                ArrowRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                ArrowRotate.Angle = targetAngle;

                BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, null);
                BodyContainer.BeginAnimation(UIElement.OpacityProperty, null);
                BodyContainer.Height = double.NaN;
                BodyContainer.Opacity = showBody ? 1.0 : 0.0;
                BodyContainer.Visibility = showBody ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            // 矢印の回転アニメーション
            var arrowAnim = new DoubleAnimation(targetAngle, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            ArrowRotate.BeginAnimation(RotateTransform.AngleProperty, arrowAnim);

            if (showBody)
            {
                // 展開アニメーション: 目標高さを計測して 0 -> targetHeight に補間後 Auto に戻す
                BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, null);
                BodyContainer.BeginAnimation(UIElement.OpacityProperty, null);
                BodyContainer.Visibility = Visibility.Visible;
                BodyContainer.Height = double.NaN;

                double measureWidth = Card.ActualWidth > 2 ? Card.ActualWidth - 2 : 900;
                BodyContainer.Measure(new Size(measureWidth, double.PositiveInfinity));
                double targetHeight = Math.Max(0, BodyContainer.DesiredSize.Height);

                BodyContainer.Height = 0;
                BodyContainer.Opacity = 0;

                var heightAnim = new DoubleAnimation(0, targetHeight, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                heightAnim.Completed += (_, _) =>
                {
                    if (_lastShownState == true)
                    {
                        BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, null);
                        BodyContainer.Height = double.NaN;
                    }
                };

                var opacityAnim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));

                BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, heightAnim);
                BodyContainer.BeginAnimation(UIElement.OpacityProperty, opacityAnim);
            }
            else
            {
                // 折りたたみアニメーション: 現在高さ -> 0 に補間後 Collapsed
                double startHeight = BodyContainer.ActualHeight;
                if (startHeight <= 0.5)
                {
                    BodyContainer.Visibility = Visibility.Collapsed;
                    return;
                }

                BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, null);
                BodyContainer.BeginAnimation(UIElement.OpacityProperty, null);
                BodyContainer.Height = startHeight;

                var heightAnim = new DoubleAnimation(startHeight, 0, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                };
                heightAnim.Completed += (_, _) =>
                {
                    if (_lastShownState == false)
                    {
                        BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, null);
                        BodyContainer.Height = double.NaN;
                        BodyContainer.Visibility = Visibility.Collapsed;
                    }
                };

                var opacityAnim = new DoubleAnimation(BodyContainer.Opacity, 0, TimeSpan.FromMilliseconds(150));

                BodyContainer.BeginAnimation(FrameworkElement.HeightProperty, heightAnim);
                BodyContainer.BeginAnimation(UIElement.OpacityProperty, opacityAnim);
            }
        }
    }

    private sealed class AssetRowUi
    {
        public ComboBox ModeCombo { get; init; } = null!;
        public FrameworkElement PathRow { get; init; } = null!;
        public TextBox PathTextBox { get; init; } = null!;
    }

    private sealed class CommonBoxStyleUi
    {
        public ComboBox GenreModeCombo { get; init; } = null!;
        public FrameworkElement GenreCustomRow { get; init; } = null!;
        public TextBox GenreCustomTextBox { get; init; } = null!;
        public CheckBox? GenreSourceFallbackToggle { get; init; }

        public ComboBox BoxColorModeCombo { get; init; } = null!;
        public FrameworkElement BoxColorCustomRow { get; init; } = null!;
        public TextBox BoxColorCustomTextBox { get; init; } = null!;

        public ComboBox ForeColorModeCombo { get; init; } = null!;
        public FrameworkElement ForeColorCustomRow { get; init; } = null!;
        public TextBox ForeColorCustomTextBox { get; init; } = null!;
        public FrameworkElement ForeColorOverlayRow { get; init; } = null!;
        public TextBox ForeColorOverlayTextBox { get; init; } = null!;

        public ComboBox BackColorModeCombo { get; init; } = null!;
        public FrameworkElement BackColorCustomRow { get; init; } = null!;
        public TextBox BackColorCustomTextBox { get; init; } = null!;
        public FrameworkElement BackColorOverlayRow { get; init; } = null!;
        public TextBox BackColorOverlayTextBox { get; init; } = null!;

        public CheckBox UseBarDecorationToggle { get; init; } = null!;

        public AssetRowUi FocusSound { get; init; } = null!;
        public AssetRowUi BgImage { get; init; } = null!;
        public AssetRowUi BarImage { get; init; } = null!;
        public AssetRowUi BoxPopImage { get; init; } = null!;
        public AssetRowUi DiffBgImage { get; init; } = null!;
    }

    private sealed class CustomFolderEditorUi
    {
        public List<CustomFolderConfig> Items { get; } = new();
        public ListBox ListBox { get; init; } = null!;
        public TextBlock EmptyPlaceholder { get; init; } = null!;
        public Action? OnChanged { get; set; }

        public void RefreshList()
        {
            int prevIdx = ListBox.SelectedIndex;
            ListBox.Items.Clear();

            for (int i = 0; i < Items.Count; i++)
            {
                var f = Items[i];
                string minStr = f.MinStar.HasValue ? f.MinStar.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";
                string maxStr = f.MaxStar.HasValue ? f.MaxStar.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-";
                string queryPart = string.IsNullOrWhiteSpace(f.SearchQuery) ? "" : $"  |  クエリ: {f.SearchQuery}";
                ListBox.Items.Add($"[Custom_{i + 1:D2}]  {f.Title}   (★{minStr} ～ ★{maxStr} / {SortLabel(f.SongSort)}{queryPart})");
            }

            EmptyPlaceholder.Visibility = Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            if (ListBox.Items.Count > 0)
            {
                ListBox.SelectedIndex = Math.Clamp(prevIdx, 0, ListBox.Items.Count - 1);
            }

            OnChanged?.Invoke();
        }

        private static string SortLabel(string sort) => sort switch
        {
            "gojuon_asc" => "五十音昇順",
            "gojuon_desc" => "五十音降順",
            "gojuon_en_asc" => "英語も五十音昇順",
            "gojuon_en_desc" => "英語も五十音降順",
            "romaji_asc" => "ローマ字昇順",
            "romaji_desc" => "ローマ字降順",
            "difficulty_desc" => "難易度降順",
            _ => "難易度昇順"
        };
    }

    public MainWindow(string? configFilePath = null, bool? initialDarkOverride = null)
    {
        _configMgr = new ConfigManager(configFilePath);
        _isDark = initialDarkOverride ?? Utils.IsWindowsDarkTheme();

        Title = "BeatmapRespacer - TaikøNauts 定義ファイル自動生成ツール";
        Width = 1060;
        Height = 860;
        MinWidth = 860;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Yu Gothic UI, Meiryo UI, Segoe UI");
        SetResourceReference(BackgroundProperty, "PageBgBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        Utils.ApplyAppIcon(this);

        SourceInitialized += (_, _) => Utils.ApplyWindowTitleBarTheme(this, _isDark);

        BuildLayout();

        _configMgr.LoadOrInitializeForGui();
        BindConfigToUi(_configMgr.CurrentConfig);
        _chkDarkMode.IsChecked = _isDark;
        _isInitialized = true;
    }

    private void BuildLayout()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body ScrollViewer
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

        // --------------------------------------------------------------------
        // トップヘッダーバー
        // --------------------------------------------------------------------
        var headerBar = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(22, 12, 22, 12)
        };
        headerBar.SetResourceReference(Border.BackgroundProperty, "HeaderBarBgBrush");
        headerBar.SetResourceReference(Border.BorderBrushProperty, "DividerBrush");

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel();
        var appTitle = new TextBlock
        {
            Text = "BeatmapRespacer",
            FontSize = 18,
            FontWeight = FontWeights.Bold
        };
        appTitle.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        var appSub = new TextBlock
        {
            Text = "osu!lazer (client.realm) × BeatmapLinker (osuTaiko) から TaikøNauts 定義ファイルを自動生成",
            FontSize = 12,
            Margin = new Thickness(0, 2, 0, 0)
        };
        appSub.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

        titleStack.Children.Add(appTitle);
        titleStack.Children.Add(appSub);

        _chkDarkMode = new CheckBox
        {
            Content = "ダークモード",
            VerticalAlignment = VerticalAlignment.Center
        };
        _chkDarkMode.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        _chkDarkMode.Checked += (_, _) => SetDarkMode(true);
        _chkDarkMode.Unchecked += (_, _) => SetDarkMode(false);

        Grid.SetColumn(titleStack, 0);
        Grid.SetColumn(_chkDarkMode, 1);
        headerGrid.Children.Add(titleStack);
        headerGrid.Children.Add(_chkDarkMode);
        headerBar.Child = headerGrid;
        Grid.SetRow(headerBar, 0);
        root.Children.Add(headerBar);

        // --------------------------------------------------------------------
        // メインスクロールエリア（常時スクロールバー枠を確保して横幅のズレを防止）
        // --------------------------------------------------------------------
        MainScrollViewer = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(22, 18, 18, 20)
        };
        Utils.AttachSmoothTouchpadScroll(MainScrollViewer);

        var mainStack = new StackPanel { Orientation = Orientation.Vertical };

        // ① 全体設定カード
        mainStack.Children.Add(BuildGlobalSettingsCard());

        // ② カテゴリー見出し
        var catHeadingStack = new StackPanel { Margin = new Thickness(2, 8, 0, 10) };
        var catHeading = new TextBlock
        {
            Text = "② カテゴリーの設定",
            FontSize = 15,
            FontWeight = FontWeights.Bold
        };
        catHeading.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        var catSub = new TextBlock
        {
            Text = "各カテゴリーの ON / OFF トグルを有効にすると詳細設定が展開されます（すべてのカテゴリーにカスタムフォルダーを追加可能）。",
            FontSize = 12,
            Margin = new Thickness(0, 3, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        catSub.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

        catHeadingStack.Children.Add(catHeading);
        catHeadingStack.Children.Add(catSub);
        mainStack.Children.Add(catHeadingStack);

        // 5 カテゴリー アコーディオン
        _secTitle = BuildTitleCategorySection();
        _secDifficulty = BuildDifficultyCategorySection();
        _secStatus = BuildStatusCategorySection();
        _secCollection = BuildCollectionCategorySection();
        _secCustom = BuildCustomCategorySection();

        mainStack.Children.Add(_secTitle.Card);
        mainStack.Children.Add(_secDifficulty.Card);
        mainStack.Children.Add(_secStatus.Card);
        mainStack.Children.Add(_secCollection.Card);
        mainStack.Children.Add(_secCustom.Card);

        MainScrollViewer.Content = mainStack;
        Grid.SetRow(MainScrollViewer, 1);
        root.Children.Add(MainScrollViewer);

        // --------------------------------------------------------------------
        // 下部アクションバー
        // --------------------------------------------------------------------
        var footerBar = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(22, 12, 22, 12)
        };
        footerBar.SetResourceReference(Border.BackgroundProperty, "HeaderBarBgBrush");
        footerBar.SetResourceReference(Border.BorderBrushProperty, "DividerBrush");

        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _lblStatus = new TextBlock
        {
            Text = "準備完了",
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 14, 0)
        };
        _lblStatus.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

        var actionStack = new StackPanel { Orientation = Orientation.Horizontal };

        _btnSaveOnly = new Button
        {
            Content = "設定保存",
            MinWidth = 115,
            Margin = new Thickness(0, 0, 10, 0)
        };
        _btnSaveOnly.SetResourceReference(StyleProperty, "SecondaryActionButtonStyle");
        _btnSaveOnly.Click += BtnSaveOnly_Click;

        _btnSaveAndRun = new Button
        {
            Content = "保存して実行",
            MinWidth = 148
        };
        _btnSaveAndRun.SetResourceReference(StyleProperty, "PrimaryActionButtonStyle");
        _btnSaveAndRun.Click += BtnSaveAndRun_Click;

        actionStack.Children.Add(_btnSaveOnly);
        actionStack.Children.Add(_btnSaveAndRun);

        Grid.SetColumn(_lblStatus, 0);
        Grid.SetColumn(actionStack, 1);
        footerGrid.Children.Add(_lblStatus);
        footerGrid.Children.Add(actionStack);
        footerBar.Child = footerGrid;
        Grid.SetRow(footerBar, 2);
        root.Children.Add(footerBar);

        Content = root;
    }

    private Border BuildGlobalSettingsCard()
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(20, 16, 20, 10),
            Margin = new Thickness(0, 0, 0, 14)
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var stack = new StackPanel();
        var title = new TextBlock
        {
            Text = "① 全体設定（* は必須項目）",
            FontSize = 14.5,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 14)
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
        stack.Children.Add(title);

        var grid = CreateFormGrid();

        // Realm *
        _txtRealmPath = new TextBox { Tag = @"例: C:\Users\<User>\AppData\Roaming\osu\client.realm" };
        AddFormRow(grid, "Realm *", CreatePathBrowseRow(_txtRealmPath, () =>
            Utils.BrowseFile(_txtRealmPath.Text, "Realm Database (client.realm)|*.realm|All Files|*.*", this)));

        // osuTaiko *
        _txtOsuTaikoPath = new TextBox { Tag = @"例: D:\TaikoNauts\Songs\osuTaiko" };
        AddFormRow(grid, "osuTaiko *", CreatePathBrowseRow(_txtOsuTaikoPath, () =>
            Utils.BrowseFolder(_txtOsuTaikoPath.Text, this)));

        // output
        _txtOutputPath = new TextBox { Tag = "空欄の場合は osuTaiko の親フォルダーを自動採用" };
        AddFormRow(grid, "output", CreatePathBrowseRow(_txtOutputPath, () =>
            Utils.BrowseFolder(_txtOutputPath.Text, this)));

        // 適正難易度 *（必須・数値専用スピナー）
        var starStack = new StackPanel { Orientation = Orientation.Horizontal };
        _numTargetStar = new NumericSpinner(isInteger: false, min: 0.0, max: 99.99, step: 0.1, initialValue: 5.2, width: 110);
        var starHint = new TextBlock
        {
            Text = "複数音源・背景があるセットの代表素材選択に使用します",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        starHint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        starStack.Children.Add(_numTargetStar);
        starStack.Children.Add(starHint);
        AddFormRow(grid, "適正難易度 *", starStack);

        // タイトル順にosuTaikoフォルダーを使う（ピルトグル単体＋説明文）
        var useTitleFolderStack = new StackPanel { Orientation = Orientation.Horizontal };
        _chkUseOsuTaikoForTitle = new CheckBox();
        _chkUseOsuTaikoForTitle.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        var useTitleHint = new TextBlock
        {
            Text = "ON でタイトル順のみ osuTaiko 内に直接生成、OFF ですべて output 配下に生成します",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        useTitleHint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        useTitleFolderStack.Children.Add(_chkUseOsuTaikoForTitle);
        useTitleFolderStack.Children.Add(useTitleHint);
        AddFormRow(grid, "タイトル順に\nosuTaikoフォルダーを使う", useTitleFolderStack);

        // 無効のカテゴリーを消去（ピルトグル単体＋説明文）
        var deleteStack = new StackPanel { Orientation = Orientation.Horizontal };
        _chkDeleteDisabled = new CheckBox();
        _chkDeleteDisabled.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        var delHint = new TextBlock
        {
            Text = "生成開始時に削除対象カテゴリー一覧の確認ポップアップを表示し、承認後に削除します",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        delHint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        deleteStack.Children.Add(_chkDeleteDisabled);
        deleteStack.Children.Add(delHint);
        AddFormRow(grid, "無効のカテゴリーを消去", deleteStack);

        stack.Children.Add(grid);
        card.Child = stack;
        return card;
    }

    // ========================================================================
    // 5カテゴリーのアコーディオン構築
    // ========================================================================

    private AccordionSection BuildTitleCategorySection()
    {
        var grid = CreateFormGrid();

        _txtTitleCatName = new TextBox { MaxWidth = 380, HorizontalAlignment = HorizontalAlignment.Left, Width = 340 };
        AddFormRow(grid, "カテゴリー名", _txtTitleCatName);

        AddSubDivider(grid, "order.def の並び順設定");
        _cmbTitleBoxSort = CreateDropDown(new[]
        {
            new ComboOption("gojuon_asc", "五十音昇順 (TitleUnicode)"),
            new ComboOption("gojuon_desc", "五十音降順 (TitleUnicode)"),
            new ComboOption("gojuon_en_asc", "英語も五十音昇順 (TitleUnicode)"),
            new ComboOption("gojuon_en_desc", "英語も五十音降順 (TitleUnicode)"),
            new ComboOption("romaji_asc", "ローマ字昇順 (Title)"),
            new ComboOption("romaji_desc", "ローマ字降順 (Title)")
        });
        AddFormRow(grid, "box の並び順", _cmbTitleBoxSort);

        _cmbTitleSongSort = CreateDropDown(new[]
        {
            new ComboOption("difficulty_asc", "難易度昇順"),
            new ComboOption("difficulty_desc", "難易度降順")
        });
        AddFormRow(grid, "box 内の並び順", _cmbTitleSongSort);

        AddSubDivider(grid, "box.def の詳細設定");

        _cmbTitleMode = CreateDropDown(new[]
        {
            new ComboOption("unicode_prefer", "TitleUnicode優先"),
            new ComboOption("romaji", "Title (ローマ字)")
        });
        AddFormRow(grid, "#TITLE", _cmbTitleMode);

        // #EXPLANATION（5項目の個別トグル）
        var expStack = new StackPanel();

        var artistRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
        _chkExpArtist = new CheckBox { Content = "1. アーティスト", MinWidth = 175 };
        _chkExpArtist.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        _chkExpArtistUnicode = new CheckBox { Content = "ArtistUnicode優先", Margin = new Thickness(16, 0, 0, 0) };
        _chkExpArtist.Checked += (_, _) => _chkExpArtistUnicode.IsEnabled = true;
        _chkExpArtist.Unchecked += (_, _) => _chkExpArtistUnicode.IsEnabled = false;
        artistRow.Children.Add(_chkExpArtist);
        artistRow.Children.Add(_chkExpArtistUnicode);
        expStack.Children.Add(artistRow);

        _chkExpCreator = new CheckBox { Content = "2. 譜面製作者 (Author.Username)", Margin = new Thickness(0, 0, 0, 7) };
        _chkExpCreator.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        expStack.Children.Add(_chkExpCreator);

        _chkExpSource = new CheckBox { Content = "3. ソース", Margin = new Thickness(0, 0, 0, 7) };
        _chkExpSource.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        expStack.Children.Add(_chkExpSource);

        _chkExpStatus = new CheckBox { Content = "4. ステータス", Margin = new Thickness(0, 0, 0, 7) };
        _chkExpStatus.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        expStack.Children.Add(_chkExpStatus);

        var starRow = new StackPanel { Orientation = Orientation.Horizontal };
        _chkExpStar = new CheckBox { Content = "5. 難易度", MinWidth = 175 };
        _chkExpStar.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        var maxCharsLabel = new TextBlock
        {
            Text = "1行あたりの最大文字数:",
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 8, 0)
        };
        maxCharsLabel.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        _numExpStarMaxChars = new NumericSpinner(isInteger: true, min: 1, max: 200, step: 1, initialValue: 40, width: 88);
        _chkExpStar.Checked += (_, _) => _numExpStarMaxChars.IsEnabled = true;
        _chkExpStar.Unchecked += (_, _) => _numExpStarMaxChars.IsEnabled = false;
        starRow.Children.Add(_chkExpStar);
        starRow.Children.Add(maxCharsLabel);
        starRow.Children.Add(_numExpStarMaxChars);
        expStack.Children.Add(starRow);

        _titleStyleUi = AddCommonBoxStyleRows(
            grid,
            isTitleCategory: true,
            isDifficultyCategory: false,
            boxColorOptions: new[]
            {
                new ComboOption("ranked_status", "ステータス"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            },
            explanationElement: expStack);

        AddSubDivider(grid, "カスタムフォルダー（カテゴリー末尾に設定順で配置）");
        AccordionSection? sectionRef = null;
        _titleCustomFolders = AddCustomFolderListRow(grid, () => sectionRef?.RefreshState());

        sectionRef = CreateAccordionCard("1. タイトル順", grid, () => _titleCustomFolders.Items.Count);
        return sectionRef;
    }

    private AccordionSection BuildDifficultyCategorySection()
    {
        var grid = CreateFormGrid();

        _txtDiffCatName = new TextBox { Width = 340, HorizontalAlignment = HorizontalAlignment.Left };
        AddFormRow(grid, "カテゴリー名", _txtDiffCatName);

        AddSubDivider(grid, "order.def の並び順設定");
        _cmbDiffBoxSort = CreateDropDown(new[]
        {
            new ComboOption("difficulty_asc", "難易度昇順"),
            new ComboOption("difficulty_desc", "難易度降順")
        });
        AddFormRow(grid, "box の並び順", _cmbDiffBoxSort);

        _cmbDiffSongSort = CreateDropDown(new[]
        {
            new ComboOption("difficulty_asc", "難易度昇順"),
            new ComboOption("difficulty_desc", "難易度降順")
        });
        AddFormRow(grid, "box 内の並び順", _cmbDiffSongSort);

        AddSubDivider(grid, "box.def の詳細設定（#TITLE・#EXPLANATION は自動採用）");
        _diffStyleUi = AddCommonBoxStyleRows(
            grid,
            isTitleCategory: false,
            isDifficultyCategory: true,
            boxColorOptions: new[]
            {
                new ComboOption("difficulty_color", "難易度の色"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            },
            explanationElement: null);

        AddSubDivider(grid, "カスタムフォルダー（カテゴリー末尾に設定順で配置）");
        AccordionSection? sectionRef = null;
        _diffCustomFolders = AddCustomFolderListRow(grid, () => sectionRef?.RefreshState());

        sectionRef = CreateAccordionCard("2. 難易度順", grid, () => _diffCustomFolders.Items.Count);
        return sectionRef;
    }

    private AccordionSection BuildStatusCategorySection()
    {
        var grid = CreateFormGrid();

        _txtStatusCatName = new TextBox { Width = 340, HorizontalAlignment = HorizontalAlignment.Left };
        AddFormRow(grid, "カテゴリー名", _txtStatusCatName);

        AddSubDivider(grid, "order.def の並び順設定");
        var fixedOrderLabel = new TextBlock
        {
            Text = "固定順: Ranked → Qualified → Loved → Pending → WIP → Graveyard → Unknown",
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 5, 0, 5),
            TextWrapping = TextWrapping.Wrap
        };
        fixedOrderLabel.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        AddFormRow(grid, "box の並び順", fixedOrderLabel);

        _cmbStatusSongSort = CreateDropDown(new[]
        {
            new ComboOption("gojuon_asc", "五十音昇順"),
            new ComboOption("gojuon_desc", "五十音降順"),
            new ComboOption("gojuon_en_asc", "英語も五十音昇順"),
            new ComboOption("gojuon_en_desc", "英語も五十音降順"),
            new ComboOption("romaji_asc", "ローマ字昇順"),
            new ComboOption("romaji_desc", "ローマ字降順"),
            new ComboOption("difficulty_asc", "難易度昇順"),
            new ComboOption("difficulty_desc", "難易度降順")
        });
        AddFormRow(grid, "box 内の並び順", _cmbStatusSongSort);

        AddSubDivider(grid, "box.def の詳細設定（#TITLE・#EXPLANATION は自動採用）");
        _statusStyleUi = AddCommonBoxStyleRows(
            grid,
            isTitleCategory: false,
            isDifficultyCategory: false,
            boxColorOptions: new[]
            {
                new ComboOption("status", "ステータス"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            },
            explanationElement: null);

        AddSubDivider(grid, "カスタムフォルダー（カテゴリー末尾に設定順で配置）");
        AccordionSection? sectionRef = null;
        _statusCustomFolders = AddCustomFolderListRow(grid, () => sectionRef?.RefreshState());

        sectionRef = CreateAccordionCard("3. ステータス別", grid, () => _statusCustomFolders.Items.Count);
        return sectionRef;
    }

    private AccordionSection BuildCollectionCategorySection()
    {
        var grid = CreateFormGrid();

        _txtColCatName = new TextBox { Width = 340, HorizontalAlignment = HorizontalAlignment.Left };
        AddFormRow(grid, "カテゴリー名", _txtColCatName);

        AddSubDivider(grid, "order.def の並び順設定");
        _cmbColBoxSort = CreateDropDown(new[]
        {
            new ComboOption("gojuon_asc", "五十音昇順"),
            new ComboOption("gojuon_desc", "五十音降順"),
            new ComboOption("gojuon_en_asc", "英語も五十音昇順"),
            new ComboOption("gojuon_en_desc", "英語も五十音降順"),
            new ComboOption("romaji_asc", "ローマ字昇順"),
            new ComboOption("romaji_desc", "ローマ字降順"),
            new ComboOption("collection_order", "osu!コレクション順")
        });
        AddFormRow(grid, "box の並び順", _cmbColBoxSort);

        _cmbColSongSort = CreateDropDown(new[]
        {
            new ComboOption("gojuon_asc", "五十音昇順"),
            new ComboOption("gojuon_desc", "五十音降順"),
            new ComboOption("gojuon_en_asc", "英語も五十音昇順"),
            new ComboOption("gojuon_en_desc", "英語も五十音降順"),
            new ComboOption("romaji_asc", "ローマ字昇順"),
            new ComboOption("romaji_desc", "ローマ字降順"),
            new ComboOption("difficulty_asc", "難易度昇順"),
            new ComboOption("difficulty_desc", "難易度降順"),
            new ComboOption("collection_order", "osu!コレクション順")
        });
        AddFormRow(grid, "box 内の並び順", _cmbColSongSort);

        AddSubDivider(grid, "box.def の詳細設定（#TITLE・#EXPLANATION は自動採用）");
        _colStyleUi = AddCommonBoxStyleRows(
            grid,
            isTitleCategory: false,
            isDifficultyCategory: false,
            boxColorOptions: new[]
            {
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            },
            explanationElement: null);

        AddSubDivider(grid, "カスタムフォルダー（カテゴリー末尾に設定順で配置）");
        AccordionSection? sectionRef = null;
        _colCustomFolders = AddCustomFolderListRow(grid, () => sectionRef?.RefreshState());

        sectionRef = CreateAccordionCard("4. コレクション", grid, () => _colCustomFolders.Items.Count);
        return sectionRef;
    }

    private AccordionSection BuildCustomCategorySection()
    {
        var grid = CreateFormGrid();

        _txtCustomCatName = new TextBox { Width = 340, HorizontalAlignment = HorizontalAlignment.Left };
        AddFormRow(grid, "カテゴリー名", _txtCustomCatName);

        var note = new TextBlock
        {
            Text = "固定（設定した順） ※ box 内の並び順や box.def のスタイルは各カスタムフォルダーごとに設定します。1件以上設定時に出力されます。",
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 5, 0, 5),
            TextWrapping = TextWrapping.Wrap
        };
        note.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        AddFormRow(grid, "box の並び順", note);

        AddSubDivider(grid, "カスタムフォルダー一覧");
        AccordionSection? sectionRef = null;
        _customCatFolders = AddCustomFolderListRow(grid, () => sectionRef?.RefreshState());

        sectionRef = CreateAccordionCard("5. カスタム", grid, () => _customCatFolders.Items.Count);
        return sectionRef;
    }

    // ========================================================================
    // box.def 共通 UI 行とカスタムフォルダー一覧 UI
    // ========================================================================

    private CommonBoxStyleUi AddCommonBoxStyleRows(
        Grid grid,
        bool isTitleCategory,
        bool isDifficultyCategory,
        ComboOption[] boxColorOptions,
        UIElement? explanationElement)
    {
        // #GENRE
        var genreStack = new StackPanel();
        var genreOptions = isTitleCategory
            ? new[]
            {
                new ComboOption("source", "ソース"),
                new ComboOption("title", "タイトル"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            }
            : new[]
            {
                new ComboOption("title", "タイトル"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            };

        var cmbGenre = CreateDropDown(genreOptions);
        var txtGenreCustom = new TextBox
        {
            Width = 340,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 6, 0, 0),
            Tag = "カスタムジャンル名を入力",
            Visibility = Visibility.Collapsed
        };

        CheckBox? chkGenreFallback = null;
        if (isTitleCategory)
        {
            chkGenreFallback = new CheckBox
            {
                Content = "ソースが空の場合に #TITLE を代わりに使う（OFF 時は osu!taiko）",
                Margin = new Thickness(0, 7, 0, 0)
            };
            chkGenreFallback.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        }

        cmbGenre.SelectionChanged += (_, _) =>
        {
            string mode = Utils.GetSelectedValue(cmbGenre);
            txtGenreCustom.Visibility = mode == "custom" ? Visibility.Visible : Visibility.Collapsed;
            if (chkGenreFallback != null)
            {
                chkGenreFallback.Visibility = mode == "source" ? Visibility.Visible : Visibility.Collapsed;
            }
        };

        genreStack.Children.Add(cmbGenre);
        if (chkGenreFallback != null) genreStack.Children.Add(chkGenreFallback);
        genreStack.Children.Add(txtGenreCustom);
        AddFormRow(grid, "#GENRE", genreStack);

        // #EXPLANATION（タイトル順のみ）
        if (explanationElement != null)
        {
            AddFormRow(grid, "#EXPLANATION", explanationElement);
        }

        // #BOXCOLOR
        var boxColorStack = new StackPanel();
        var cmbBoxColor = CreateDropDown(boxColorOptions);
        var (rowBoxColorCustom, txtBoxColorCustom) = CreateColorPickerRow("#ff87c6");
        cmbBoxColor.SelectionChanged += (_, _) =>
        {
            rowBoxColorCustom.Visibility = Utils.GetSelectedValue(cmbBoxColor) == "custom"
                ? Visibility.Visible : Visibility.Collapsed;
        };
        boxColorStack.Children.Add(cmbBoxColor);
        boxColorStack.Children.Add(rowBoxColorCustom);
        AddFormRow(grid, "#BOXCOLOR", boxColorStack);

        string audioFilter = "Audio Files|*.mp3;*.ogg;*.wav;*.flac;*.m4a|All Files|*.*";
        string imageFilter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All Files|*.*";

        // #FORECOLOR
        var foreColorStack = new StackPanel();
        var foreOpts = isDifficultyCategory
            ? new[]
            {
                new ComboOption("auto", "自動"),
                new ComboOption("osu", "osu!"),
                new ComboOption("box_color", "#BOXCOLOR"),
                new ComboOption("borderless", "背景同化 (画像合成)"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            }
            : new[]
            {
                new ComboOption("auto", "自動"),
                new ComboOption("box_color", "#BOXCOLOR"),
                new ComboOption("borderless", "背景同化 (画像合成)"),
                new ComboOption("custom", "カスタム"),
                new ComboOption("none", "なし")
            };
        var cmbForeColor = CreateDropDown(foreOpts);
        var (rowForeColorCustom, txtForeColorCustom) = CreateColorPickerRow("#FFFFFF");
        var (rowForeColorOverlay, txtForeColorOverlay) = CreateOverlayImagePickerRow(
            imageFilter,
            "※ #BOXCOLOR の上にこの画像を重ねたバー表面色を算出し、文字内側を背景に同化させます（中抜き風など）。");
        cmbForeColor.SelectionChanged += (_, _) =>
        {
            string m = Utils.GetSelectedValue(cmbForeColor);
            rowForeColorCustom.Visibility = m == "custom" ? Visibility.Visible : Visibility.Collapsed;
            rowForeColorOverlay.Visibility = m == "borderless" ? Visibility.Visible : Visibility.Collapsed;
        };
        foreColorStack.Children.Add(cmbForeColor);
        foreColorStack.Children.Add(rowForeColorCustom);
        foreColorStack.Children.Add(rowForeColorOverlay);
        AddFormRow(grid, "#FORECOLOR", foreColorStack);

        // #BACKCOLOR
        var backColorStack = new StackPanel();
        var cmbBackColor = CreateDropDown(new[]
        {
            new ComboOption("auto", "自動"),
            new ComboOption("box_color", "#BOXCOLOR"),
            new ComboOption("borderless", "フチなし"),
            new ComboOption("custom", "カスタム"),
            new ComboOption("none", "なし")
        });
        var (rowBackColorCustom, txtBackColorCustom) = CreateColorPickerRow("#000000");
        var (rowBackColorOverlay, txtBackColorOverlay) = CreateOverlayImagePickerRow(
            imageFilter,
            "※ #BOXCOLOR の上にこの画像を重ねた合成色を算出し、疑似的にフチなし文字にします。");
        cmbBackColor.SelectionChanged += (_, _) =>
        {
            string m = Utils.GetSelectedValue(cmbBackColor);
            rowBackColorCustom.Visibility = m == "custom" ? Visibility.Visible : Visibility.Collapsed;
            rowBackColorOverlay.Visibility = m == "borderless" ? Visibility.Visible : Visibility.Collapsed;
        };
        backColorStack.Children.Add(cmbBackColor);
        backColorStack.Children.Add(rowBackColorCustom);
        backColorStack.Children.Add(rowBackColorOverlay);
        AddFormRow(grid, "#BACKCOLOR", backColorStack);

        // #USEBARDECORATION（ON/OFF 連動ラベル）
        var chkBarDeco = new CheckBox();
        chkBarDeco.SetResourceReference(StyleProperty, "ToggleSwitchStyle");
        Utils.ConfigureUseBarDecorationToggle(chkBarDeco);
        AddFormRow(grid, "#USEBARDECORATION", chkBarDeco);

        // 素材 5 項目
        ComboOption[] assetOpts = isTitleCategory
            ? new[]
            {
                new ComboOption("beatmap", "Beatmap"),
                new ComboOption("absolute_path", "絶対パス"),
                new ComboOption("none", "なし")
            }
            : new[]
            {
                new ComboOption("absolute_path", "絶対パス"),
                new ComboOption("none", "なし")
            };

        var focusSound = AddAssetRow(grid, "#BOXFOCUSSOUND", assetOpts, audioFilter);
        var bgImage = AddAssetRow(grid, "#BGIMAGE", assetOpts, imageFilter);
        var barImage = AddAssetRow(grid, "#BARIMAGE", assetOpts, imageFilter);
        var boxPopImage = AddAssetRow(grid, "#BOXPOPIMAGE", assetOpts, imageFilter);
        var diffBgImage = AddAssetRow(grid, "#DIFFBGIMAGE", assetOpts, imageFilter);

        return new CommonBoxStyleUi
        {
            GenreModeCombo = cmbGenre,
            GenreCustomRow = txtGenreCustom,
            GenreCustomTextBox = txtGenreCustom,
            GenreSourceFallbackToggle = chkGenreFallback,
            BoxColorModeCombo = cmbBoxColor,
            BoxColorCustomRow = rowBoxColorCustom,
            BoxColorCustomTextBox = txtBoxColorCustom,
            ForeColorModeCombo = cmbForeColor,
            ForeColorCustomRow = rowForeColorCustom,
            ForeColorCustomTextBox = txtForeColorCustom,
            ForeColorOverlayRow = rowForeColorOverlay,
            ForeColorOverlayTextBox = txtForeColorOverlay,
            BackColorModeCombo = cmbBackColor,
            BackColorCustomRow = rowBackColorCustom,
            BackColorCustomTextBox = txtBackColorCustom,
            BackColorOverlayRow = rowBackColorOverlay,
            BackColorOverlayTextBox = txtBackColorOverlay,
            UseBarDecorationToggle = chkBarDeco,
            FocusSound = focusSound,
            BgImage = bgImage,
            BarImage = barImage,
            BoxPopImage = boxPopImage,
            DiffBgImage = diffBgImage
        };
    }

    private CustomFolderEditorUi AddCustomFolderListRow(Grid grid, Action onChanged)
    {
        var stack = new StackPanel();

        var listHost = new Grid { MinHeight = 96, MaxHeight = 170 };
        var listBox = new ListBox
        {
            MinHeight = 96,
            MaxHeight = 170
        };
        var emptyLabel = new TextBlock
        {
            Text = "カスタムフォルダーはまだありません。「＋ 追加」ボタンから追加できます。",
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        emptyLabel.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

        listHost.Children.Add(listBox);
        listHost.Children.Add(emptyLabel);

        var editor = new CustomFolderEditorUi
        {
            ListBox = listBox,
            EmptyPlaceholder = emptyLabel,
            OnChanged = onChanged
        };

        var btnBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0)
        };

        var btnAdd = new Button { Content = "＋ 追加", MinWidth = 84, Margin = new Thickness(0, 0, 8, 0) };
        var btnEdit = new Button { Content = "編集", MinWidth = 72, Margin = new Thickness(0, 0, 8, 0) };
        var btnUp = new Button { Content = "▲ 上へ", MinWidth = 76, Margin = new Thickness(0, 0, 8, 0) };
        var btnDown = new Button { Content = "▼ 下へ", MinWidth = 76, Margin = new Thickness(0, 0, 8, 0) };
        var btnDel = new Button { Content = "削除", MinWidth = 72 };
        btnDel.SetResourceReference(StyleProperty, "DangerButtonStyle");

        btnAdd.Click += (_, _) =>
        {
            var draft = new CustomFolderConfig { Title = $"カスタム_{editor.Items.Count + 1:D2}" };
            var dlg = new CustomFolderWindow(draft, _isDark) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                editor.Items.Add(dlg.ResultConfig);
                editor.RefreshList();
                listBox.SelectedIndex = editor.Items.Count - 1;
            }
        };

        void EditSelected()
        {
            int idx = listBox.SelectedIndex;
            if (idx < 0 || idx >= editor.Items.Count) return;
            var dlg = new CustomFolderWindow(editor.Items[idx], _isDark) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                editor.Items[idx] = dlg.ResultConfig;
                editor.RefreshList();
                listBox.SelectedIndex = idx;
            }
        }

        btnEdit.Click += (_, _) => EditSelected();
        listBox.MouseDoubleClick += (_, _) => EditSelected();

        btnUp.Click += (_, _) =>
        {
            int idx = listBox.SelectedIndex;
            if (idx <= 0 || idx >= editor.Items.Count) return;
            (editor.Items[idx - 1], editor.Items[idx]) = (editor.Items[idx], editor.Items[idx - 1]);
            editor.RefreshList();
            listBox.SelectedIndex = idx - 1;
        };

        btnDown.Click += (_, _) =>
        {
            int idx = listBox.SelectedIndex;
            if (idx < 0 || idx >= editor.Items.Count - 1) return;
            (editor.Items[idx + 1], editor.Items[idx]) = (editor.Items[idx], editor.Items[idx + 1]);
            editor.RefreshList();
            listBox.SelectedIndex = idx + 1;
        };

        btnDel.Click += (_, _) =>
        {
            int idx = listBox.SelectedIndex;
            if (idx < 0 || idx >= editor.Items.Count) return;
            editor.Items.RemoveAt(idx);
            editor.RefreshList();
        };

        btnBar.Children.Add(btnAdd);
        btnBar.Children.Add(btnEdit);
        btnBar.Children.Add(btnUp);
        btnBar.Children.Add(btnDown);
        btnBar.Children.Add(btnDel);

        stack.Children.Add(listHost);
        stack.Children.Add(btnBar);
        AddFormRow(grid, "カスタムフォルダー", stack);

        return editor;
    }

    private AccordionSection CreateAccordionCard(string titleText, Grid bodyGrid, Func<int> customCountGetter)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 12)
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var cardStack = new StackPanel();

        var header = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16, 11, 16, 11),
            Cursor = Cursors.Hand
        };
        header.SetResourceReference(Border.BackgroundProperty, "CardHeaderBgBrush");

        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Arrow
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(165) }); // Title
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Toggle
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Spacer
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Badge

        var arrowRotate = new RotateTransform(0);
        var arrow = new TextBlock
        {
            Text = "▼",
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
            Width = 14,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = arrowRotate
        };
        arrow.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

        var titleBlock = new TextBlock
        {
            Text = titleText,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        var chkToggle = new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0)
        };
        chkToggle.SetResourceReference(StyleProperty, "ToggleSwitchStyle");

        var badgeBorder = new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(10, 3, 10, 3),
            VerticalAlignment = VerticalAlignment.Center
        };
        badgeBorder.SetResourceReference(Border.BackgroundProperty, "BadgeBgBrush");

        var badgeText = new TextBlock
        {
            Text = "有効",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold
        };
        badgeText.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        badgeBorder.Child = badgeText;

        Grid.SetColumn(arrow, 0);
        Grid.SetColumn(titleBlock, 1);
        Grid.SetColumn(chkToggle, 2);
        Grid.SetColumn(badgeBorder, 4);
        headerGrid.Children.Add(arrow);
        headerGrid.Children.Add(titleBlock);
        headerGrid.Children.Add(chkToggle);
        headerGrid.Children.Add(badgeBorder);
        header.Child = headerGrid;

        var bodyContainer = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 14, 20, 12),
            ClipToBounds = true
        };
        bodyContainer.SetResourceReference(Border.BorderBrushProperty, "DividerBrush");
        bodyContainer.Child = bodyGrid;

        cardStack.Children.Add(header);
        cardStack.Children.Add(bodyContainer);
        card.Child = cardStack;

        var section = new AccordionSection
        {
            Card = card,
            Arrow = arrow,
            ArrowRotate = arrowRotate,
            EnabledToggle = chkToggle,
            StatusBadge = badgeText,
            BodyContainer = bodyContainer,
            CustomFolderCountGetter = customCountGetter
        };

        chkToggle.Checked += (_, _) =>
        {
            section.IsExpandedWhenEnabled = true;
            section.RefreshState(animate: _isInitialized);
        };
        chkToggle.Unchecked += (_, _) =>
        {
            section.RefreshState(animate: _isInitialized);
        };

        header.MouseLeftButtonUp += (_, e) =>
        {
            // トグル自身のクリックは二重反応させない
            if (IsDescendantOf(e.OriginalSource as DependencyObject, chkToggle))
            {
                return;
            }
            if (chkToggle.IsChecked == true)
            {
                section.IsExpandedWhenEnabled = !section.IsExpandedWhenEnabled;
                section.RefreshState(animate: _isInitialized);
            }
        };

        return section;
    }

    private static bool IsDescendantOf(DependencyObject? source, DependencyObject ancestor)
    {
        while (source != null)
        {
            if (ReferenceEquals(source, ancestor)) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    // ========================================================================
    // UI ⇔ AppConfig バインディング・保存・実行
    // ========================================================================

    private void BindConfigToUi(AppConfig cfg)
    {
        _txtRealmPath.Text = cfg.Paths.RealmPath;
        _txtOsuTaikoPath.Text = cfg.Paths.OsuTaikoPath;
        _txtOutputPath.Text = cfg.Paths.OutputPath;

        _chkUseOsuTaikoForTitle.IsChecked = cfg.General.UseOsuTaikoFolderForTitle;
        _numTargetStar.Value = cfg.General.TargetStarRating is double sr && sr >= 0.0 ? sr : 5.2;
        _chkDeleteDisabled.IsChecked = cfg.General.DeleteDisabledCategories;

        // 1. タイトル順
        var t = cfg.Categories.Title;
        _secTitle.EnabledToggle.IsChecked = t.Enabled;
        _txtTitleCatName.Text = t.CategoryName;
        Utils.SelectComboValue(_cmbTitleBoxSort, t.Order.BoxSort ?? "gojuon_asc");
        Utils.SelectComboValue(_cmbTitleSongSort, t.Order.SongSort);
        Utils.SelectComboValue(_cmbTitleMode, t.BoxStyle.TitleMode);

        var exp = t.BoxStyle.Explanation;
        _chkExpArtist.IsChecked = exp.ShowArtist;
        _chkExpArtistUnicode.IsChecked = exp.ArtistUnicodePrefer;
        _chkExpArtistUnicode.IsEnabled = exp.ShowArtist;
        _chkExpCreator.IsChecked = exp.ShowCreator;
        _chkExpSource.IsChecked = exp.ShowSource;
        _chkExpStatus.IsChecked = exp.ShowStatus;
        _chkExpStar.IsChecked = exp.ShowStarRating;
        _numExpStarMaxChars.IntValue = exp.StarRatingMaxChars > 0 ? exp.StarRatingMaxChars : 40;
        _numExpStarMaxChars.IsEnabled = exp.ShowStarRating;

        BindCommonBoxStyle(_titleStyleUi, t.BoxStyle, t.BoxStyle.GenreSourceFallbackToTitle);
        LoadCustomFolders(_titleCustomFolders, t.CustomFolders);
        _secTitle.RefreshState();

        // 2. 難易度順
        var d = cfg.Categories.Difficulty;
        _secDifficulty.EnabledToggle.IsChecked = d.Enabled;
        _txtDiffCatName.Text = d.CategoryName;
        Utils.SelectComboValue(_cmbDiffBoxSort, d.Order.BoxSort ?? "difficulty_asc");
        Utils.SelectComboValue(_cmbDiffSongSort, d.Order.SongSort);
        BindCommonBoxStyle(_diffStyleUi, d.BoxStyle);
        LoadCustomFolders(_diffCustomFolders, d.CustomFolders);
        _secDifficulty.RefreshState();

        // 3. ステータス別
        var st = cfg.Categories.Status;
        _secStatus.EnabledToggle.IsChecked = st.Enabled;
        _txtStatusCatName.Text = st.CategoryName;
        Utils.SelectComboValue(_cmbStatusSongSort, st.Order.SongSort);
        BindCommonBoxStyle(_statusStyleUi, st.BoxStyle);
        LoadCustomFolders(_statusCustomFolders, st.CustomFolders);
        _secStatus.RefreshState();

        // 4. コレクション
        var col = cfg.Categories.Collection;
        _secCollection.EnabledToggle.IsChecked = col.Enabled;
        _txtColCatName.Text = col.CategoryName;
        Utils.SelectComboValue(_cmbColBoxSort, col.Order.BoxSort ?? "collection_order");
        Utils.SelectComboValue(_cmbColSongSort, col.Order.SongSort);
        BindCommonBoxStyle(_colStyleUi, col.BoxStyle);
        LoadCustomFolders(_colCustomFolders, col.CustomFolders);
        _secCollection.RefreshState();

        // 5. カスタム
        var cu = cfg.Categories.Custom;
        _secCustom.EnabledToggle.IsChecked = cu.Enabled;
        _txtCustomCatName.Text = cu.CategoryName;
        LoadCustomFolders(_customCatFolders, cu.CustomFolders);
        _secCustom.RefreshState();
    }

    private static void BindCommonBoxStyle(CommonBoxStyleUi ui, BoxStyleBaseConfig style, bool genreFallback = false)
    {
        Utils.SelectComboValue(ui.GenreModeCombo, style.GenreMode);
        ui.GenreCustomTextBox.Text = style.GenreCustom;
        ui.GenreCustomRow.Visibility = Utils.GetSelectedValue(ui.GenreModeCombo) == "custom"
            ? Visibility.Visible : Visibility.Collapsed;
        if (ui.GenreSourceFallbackToggle != null)
        {
            ui.GenreSourceFallbackToggle.IsChecked = genreFallback;
            ui.GenreSourceFallbackToggle.Visibility = Utils.GetSelectedValue(ui.GenreModeCombo) == "source"
                ? Visibility.Visible : Visibility.Collapsed;
        }

        ui.BoxColorCustomTextBox.Text = style.BoxColorCustom;
        Utils.SelectComboValue(ui.BoxColorModeCombo, style.BoxColorMode);
        ui.BoxColorCustomRow.Visibility = Utils.GetSelectedValue(ui.BoxColorModeCombo) == "custom"
            ? Visibility.Visible : Visibility.Collapsed;

        ui.ForeColorCustomTextBox.Text = style.ForeColorCustom;
        ui.ForeColorOverlayTextBox.Text = style.ForeColorOverlayPath;
        Utils.SelectComboValue(ui.ForeColorModeCombo, style.ForeColorMode);
        string foreMode = Utils.GetSelectedValue(ui.ForeColorModeCombo);
        ui.ForeColorCustomRow.Visibility = foreMode == "custom" ? Visibility.Visible : Visibility.Collapsed;
        ui.ForeColorOverlayRow.Visibility = foreMode == "borderless" ? Visibility.Visible : Visibility.Collapsed;

        ui.BackColorCustomTextBox.Text = style.BackColorCustom;
        ui.BackColorOverlayTextBox.Text = style.BackColorOverlayPath;
        Utils.SelectComboValue(ui.BackColorModeCombo, style.BackColorMode);
        string backMode = Utils.GetSelectedValue(ui.BackColorModeCombo);
        ui.BackColorCustomRow.Visibility = backMode == "custom" ? Visibility.Visible : Visibility.Collapsed;
        ui.BackColorOverlayRow.Visibility = backMode == "borderless" ? Visibility.Visible : Visibility.Collapsed;

        ui.UseBarDecorationToggle.IsChecked = style.UseBarDecoration;

        BindAsset(ui.FocusSound, style.BoxFocusSound);
        BindAsset(ui.BgImage, style.BgImage);
        BindAsset(ui.BarImage, style.BarImage);
        BindAsset(ui.BoxPopImage, style.BoxPopImage);
        BindAsset(ui.DiffBgImage, style.DiffBgImage);
    }

    private static void BindAsset(AssetRowUi ui, AssetRefConfig cfg)
    {
        Utils.SelectComboValue(ui.ModeCombo, cfg.Mode);
        ui.PathTextBox.Text = cfg.Path;
        ui.PathRow.Visibility = Utils.GetSelectedValue(ui.ModeCombo) == "absolute_path"
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private static void LoadCustomFolders(CustomFolderEditorUi editor, List<CustomFolderConfig> items)
    {
        editor.Items.Clear();
        editor.Items.AddRange(items.Select(i => i.Clone()));
        editor.RefreshList();
    }

    private bool TryCollectConfig(out AppConfig config, out string error)
    {
        config = new AppConfig();
        error = "";

        if (!_numTargetStar.TryGetValidValue(out double targetStar))
        {
            error = "適正難易度には 0.00 以上の数値を入力してください。";
            return false;
        }

        if (!_numExpStarMaxChars.TryGetValidValue(out double starMaxCharsDouble) || starMaxCharsDouble < 1)
        {
            error = "タイトル順 #EXPLANATION の「1行あたりの最大文字数」には 1 以上の整数を指定してください。";
            return false;
        }
        int starMaxChars = (int)Math.Round(starMaxCharsDouble);

        if ((_secTitle.EnabledToggle.IsChecked == true && !ValidateSectionAssets(_titleStyleUi, "タイトル順", out error))
            || (_secDifficulty.EnabledToggle.IsChecked == true && !ValidateSectionAssets(_diffStyleUi, "難易度順", out error))
            || (_secStatus.EnabledToggle.IsChecked == true && !ValidateSectionAssets(_statusStyleUi, "ステータス別", out error))
            || (_secCollection.EnabledToggle.IsChecked == true && !ValidateSectionAssets(_colStyleUi, "コレクション", out error)))
        {
            return false;
        }

        config.Paths = new PathsConfig
        {
            RealmPath = _txtRealmPath.Text.Trim(),
            OsuTaikoPath = _txtOsuTaikoPath.Text.Trim(),
            OutputPath = _txtOutputPath.Text.Trim()
        };

        config.General = new GeneralConfig
        {
            UseOsuTaikoFolderForTitle = _chkUseOsuTaikoForTitle.IsChecked == true,
            TargetStarRating = targetStar,
            DeleteDisabledCategories = _chkDeleteDisabled.IsChecked == true
        };

        var titleStyle = new TitleBoxStyleConfig
        {
            TitleMode = Utils.GetSelectedValue(_cmbTitleMode, "unicode_prefer"),
            GenreSourceFallbackToTitle = _titleStyleUi.GenreSourceFallbackToggle?.IsChecked == true,
            Explanation = new TitleExplanationConfig
            {
                ShowArtist = _chkExpArtist.IsChecked == true,
                ArtistUnicodePrefer = _chkExpArtistUnicode.IsChecked == true,
                ShowCreator = _chkExpCreator.IsChecked == true,
                ShowSource = _chkExpSource.IsChecked == true,
                ShowStatus = _chkExpStatus.IsChecked == true,
                ShowStarRating = _chkExpStar.IsChecked == true,
                StarRatingMaxChars = starMaxChars
            }
        };
        PopulateBoxStyle(_titleStyleUi, titleStyle);

        var diffStyle = new BoxStyleBaseConfig();
        PopulateBoxStyle(_diffStyleUi, diffStyle);

        var statusStyle = new BoxStyleBaseConfig();
        PopulateBoxStyle(_statusStyleUi, statusStyle);

        var colStyle = new BoxStyleBaseConfig();
        PopulateBoxStyle(_colStyleUi, colStyle);

        config.Categories = new CategoriesConfig
        {
            Title = new TitleCategoryConfig
            {
                Enabled = _secTitle.EnabledToggle.IsChecked == true,
                CategoryName = _txtTitleCatName.Text.Trim(),
                Order = new OrderConfig
                {
                    BoxSort = Utils.GetSelectedValue(_cmbTitleBoxSort, "gojuon_asc"),
                    SongSort = Utils.GetSelectedValue(_cmbTitleSongSort, "difficulty_asc")
                },
                BoxStyle = titleStyle,
                CustomFolders = _titleCustomFolders.Items.Select(f => f.Clone()).ToList()
            },
            Difficulty = new DifficultyCategoryConfig
            {
                Enabled = _secDifficulty.EnabledToggle.IsChecked == true,
                CategoryName = _txtDiffCatName.Text.Trim(),
                Order = new OrderConfig
                {
                    BoxSort = Utils.GetSelectedValue(_cmbDiffBoxSort, "difficulty_asc"),
                    SongSort = Utils.GetSelectedValue(_cmbDiffSongSort, "difficulty_asc")
                },
                BoxStyle = diffStyle,
                CustomFolders = _diffCustomFolders.Items.Select(f => f.Clone()).ToList()
            },
            Status = new StatusCategoryConfig
            {
                Enabled = _secStatus.EnabledToggle.IsChecked == true,
                CategoryName = _txtStatusCatName.Text.Trim(),
                Order = new OrderConfig
                {
                    BoxSort = null,
                    SongSort = Utils.GetSelectedValue(_cmbStatusSongSort, "gojuon_asc")
                },
                BoxStyle = statusStyle,
                CustomFolders = _statusCustomFolders.Items.Select(f => f.Clone()).ToList()
            },
            Collection = new CollectionCategoryConfig
            {
                Enabled = _secCollection.EnabledToggle.IsChecked == true,
                CategoryName = _txtColCatName.Text.Trim(),
                Order = new OrderConfig
                {
                    BoxSort = Utils.GetSelectedValue(_cmbColBoxSort, "collection_order"),
                    SongSort = Utils.GetSelectedValue(_cmbColSongSort, "collection_order")
                },
                BoxStyle = colStyle,
                CustomFolders = _colCustomFolders.Items.Select(f => f.Clone()).ToList()
            },
            Custom = new CustomCategoryConfig
            {
                Enabled = _secCustom.EnabledToggle.IsChecked == true,
                CategoryName = _txtCustomCatName.Text.Trim(),
                CustomFolders = _customCatFolders.Items.Select(f => f.Clone()).ToList()
            }
        };

        return true;
    }

    private static bool ValidateSectionAssets(CommonBoxStyleUi ui, string sectionName, out string error)
    {
        error = "";

        if (Utils.GetSelectedValue(ui.ForeColorModeCombo) == "borderless")
        {
            string p = ui.ForeColorOverlayTextBox.Text.Trim();
            if (string.IsNullOrEmpty(p) || !File.Exists(p))
            {
                error = $"[{sectionName}] の #FORECOLOR で「背景同化 (画像合成)」を選択した場合は、重ね合わせるスキン画像のパスを指定してください。";
                return false;
            }
        }

        if (Utils.GetSelectedValue(ui.BackColorModeCombo) == "borderless")
        {
            string p = ui.BackColorOverlayTextBox.Text.Trim();
            if (string.IsNullOrEmpty(p) || !File.Exists(p))
            {
                error = $"[{sectionName}] の #BACKCOLOR で「フチなし」を選択した場合は、重ね合わせるスキン画像のパスを指定してください。";
                return false;
            }
        }

        (AssetRowUi Row, string Name)[] items =
        {
            (ui.FocusSound, "#BOXFOCUSSOUND"),
            (ui.BgImage, "#BGIMAGE"),
            (ui.BarImage, "#BARIMAGE"),
            (ui.BoxPopImage, "#BOXPOPIMAGE"),
            (ui.DiffBgImage, "#DIFFBGIMAGE")
        };

        foreach (var (row, name) in items)
        {
            if (Utils.GetSelectedValue(row.ModeCombo) == "absolute_path")
            {
                string p = row.PathTextBox.Text.Trim();
                if (string.IsNullOrEmpty(p) || !Path.IsPathRooted(p))
                {
                    error = $"[{sectionName}] の {name} に有効な絶対パスを指定してください（相対パスは非対応です）。";
                    return false;
                }
            }
        }
        return true;
    }

    private static void PopulateBoxStyle(CommonBoxStyleUi ui, BoxStyleBaseConfig target)
    {
        target.GenreMode = Utils.GetSelectedValue(ui.GenreModeCombo, "none");
        target.GenreCustom = ui.GenreCustomTextBox.Text.Trim();
        target.BoxColorMode = Utils.GetSelectedValue(ui.BoxColorModeCombo, "custom");
        target.BoxColorCustom = ui.BoxColorCustomTextBox.Text.Trim();
        target.ForeColorMode = Utils.GetSelectedValue(ui.ForeColorModeCombo, "auto");
        target.ForeColorCustom = ui.ForeColorCustomTextBox.Text.Trim();
        target.ForeColorOverlayPath = ui.ForeColorOverlayTextBox.Text.Trim();
        target.BackColorMode = Utils.GetSelectedValue(ui.BackColorModeCombo, "auto");
        target.BackColorCustom = ui.BackColorCustomTextBox.Text.Trim();
        target.BackColorOverlayPath = ui.BackColorOverlayTextBox.Text.Trim();
        target.UseBarDecoration = ui.UseBarDecorationToggle.IsChecked == true;
        target.BoxFocusSound = ReadAsset(ui.FocusSound);
        target.BgImage = ReadAsset(ui.BgImage);
        target.BarImage = ReadAsset(ui.BarImage);
        target.BoxPopImage = ReadAsset(ui.BoxPopImage);
        target.DiffBgImage = ReadAsset(ui.DiffBgImage);
    }

    private static AssetRefConfig ReadAsset(AssetRowUi ui)
    {
        string mode = Utils.GetSelectedValue(ui.ModeCombo, "none");
        return new AssetRefConfig
        {
            Mode = mode,
            Path = mode == "absolute_path" ? ui.PathTextBox.Text.Trim() : ""
        };
    }

    private void BtnSaveOnly_Click(object sender, RoutedEventArgs e)
    {
        if (!TryCollectConfig(out var cfg, out string err))
        {
            ThemedMessageWindow.Show(this, "入力エラー", err, MessageKind.Warning, _isDark);
            return;
        }

        try
        {
            _configMgr.SaveConfig(cfg);
            _lblStatus.Text = $"設定を保存しました: {_configMgr.ConfigFilePath}";
            ThemedMessageWindow.Show(this, "保存完了", $"設定を保存しました:\n{_configMgr.ConfigFilePath}", MessageKind.Success, _isDark);
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "設定の保存に失敗しました";
            ThemedMessageWindow.Show(this, "エラー", $"設定ファイルの保存に失敗しました:\n{ex.Message}", MessageKind.Error, _isDark);
        }
    }

    private async void BtnSaveAndRun_Click(object sender, RoutedEventArgs e)
    {
        if (!TryCollectConfig(out var cfg, out string uiErr))
        {
            ThemedMessageWindow.Show(this, "入力エラー", uiErr, MessageKind.Warning, _isDark);
            return;
        }

        try
        {
            _configMgr.SaveConfig(cfg);
        }
        catch (Exception ex)
        {
            ThemedMessageWindow.Show(this, "エラー", $"設定ファイルの保存に失敗しました:\n{ex.Message}", MessageKind.Error, _isDark);
            return;
        }

        if (!ConfigManager.ValidateConfig(cfg, out string pathErr))
        {
            ThemedMessageWindow.Show(this, "パス・設定エラー", pathErr, MessageKind.Error, _isDark);
            return;
        }

        _btnSaveOnly.IsEnabled = false;
        _btnSaveAndRun.IsEnabled = false;
        _lblStatus.Text = "Realm データベースと manifest.json を読み込み中...";

        try
        {
            var reader = new RealmMetadataReader();
            RealmLibraryData library = await Task.Run(() => reader.ReadLibrary(cfg.Paths.RealmPath, cfg.Paths.OsuTaikoPath));

            List<DisabledCategoryTarget> cleanupTargets = new();
            if (cfg.General.DeleteDisabledCategories)
            {
                cleanupTargets = DefGenerator.GetDisabledCategoryCleanupTargets(cfg, library);
                if (cleanupTargets.Count > 0)
                {
                    var confirmDlg = new DeleteConfirmWindow(cleanupTargets, _isDark) { Owner = this };
                    if (confirmDlg.ShowDialog() != true)
                    {
                        _lblStatus.Text = "ユーザーによりキャンセルされました";
                        return;
                    }
                }
            }

            _lblStatus.Text = "定義ファイル (category.def / box.def / order.def) を生成中...";

            var summary = await Task.Run(() =>
            {
                int deleted = 0;
                if (cfg.General.DeleteDisabledCategories && cleanupTargets.Count > 0)
                {
                    deleted = DefGenerator.DeleteDisabledCategories(cleanupTargets);
                }

                var generator = new DefGenerator();
                var res = generator.GenerateAll(cfg, library);
                res.DisabledCategoriesDeleted = deleted;
                return res;
            });

            bool hasChanges = summary.FilesWritten > 0
                              || summary.StaleItemsRemoved > 0
                              || summary.DisabledCategoriesDeleted > 0;

            string detailsBlock =
                $"・対象譜面セット数: {library.BeatmapSets.Count} セット ({library.AllBeatmaps.Count} 譜面)\n" +
                $"・出力カテゴリー数: {summary.CategoriesGenerated}\n" +
                $"・出力ボックス数: {summary.BoxesGenerated}\n" +
                $"・書き込みファイル数: {summary.FilesWritten} (差分スキップ: {summary.FilesUnchanged})\n" +
                $"・削除した無効カテゴリー: {summary.DisabledCategoriesDeleted}";

            if (hasChanges)
            {
                _lblStatus.Text =
                    $"完了: {summary.CategoriesGenerated} カテゴリー / {summary.BoxesGenerated} ボックス / 更新 {summary.FilesWritten} 件 (変更なし {summary.FilesUnchanged} 件)";

                ThemedMessageWindow.Show(
                    this,
                    "生成完了",
                    $"定義ファイルの生成が完了しました！\n\n{detailsBlock}\n\nTaikøNauts の選曲画面で F2 キーを押すと再読み込みされます。",
                    MessageKind.Success,
                    _isDark);
            }
            else
            {
                _lblStatus.Text =
                    $"変更なし: {summary.CategoriesGenerated} カテゴリー / {summary.BoxesGenerated} ボックス (差分スキップ {summary.FilesUnchanged} 件)";

                ThemedMessageWindow.Show(
                    this,
                    "変更なし",
                    $"すべての定義ファイルは最新の状態です。変更はありませんでした。\n\n{detailsBlock}",
                    MessageKind.Info,
                    _isDark);
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "エラーが発生しました";
            ThemedMessageWindow.Show(this, "エラー", $"処理中にエラーが発生しました:\n{ex.Message}", MessageKind.Error, _isDark);
        }
        finally
        {
            _btnSaveOnly.IsEnabled = true;
            _btnSaveAndRun.IsEnabled = true;
        }
    }

    private void SetDarkMode(bool isDark)
    {
        _isDark = isDark;
        if (Application.Current != null)
        {
            ThemeManager.ApplyTheme(Application.Current, isDark);
        }
        Utils.ApplyWindowTitleBarTheme(this, isDark);
    }

    // ========================================================================
    // レイアウト構築ヘルパー
    // ========================================================================

    private static Grid CreateFormGrid()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        return g;
    }

    private static void AddSubDivider(Grid grid, string title)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var stack = new StackPanel { Margin = new Thickness(0, 8, 0, 10) };

        var line = new Border
        {
            Height = 1,
            Margin = new Thickness(0, 0, 0, 8)
        };
        line.SetResourceReference(Border.BackgroundProperty, "DividerBrush");

        var text = new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeights.Bold
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        stack.Children.Add(line);
        stack.Children.Add(text);

        Grid.SetRow(stack, row);
        Grid.SetColumn(stack, 0);
        Grid.SetColumnSpan(stack, 2);
        grid.Children.Add(stack);
    }

    private static void AddFormRow(Grid grid, string labelText, UIElement editor)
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

        if (editor is FrameworkElement fe)
        {
            fe.Margin = new Thickness(0, 0, 0, 10);
        }

        Grid.SetRow(lbl, row);
        Grid.SetColumn(lbl, 0);
        Grid.SetRow(editor, row);
        Grid.SetColumn(editor, 1);
        grid.Children.Add(lbl);
        grid.Children.Add(editor);
    }

    private static Grid CreatePathBrowseRow(TextBox textBox, Func<string?> browseAction)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var btn = new Button
        {
            Content = "参照...",
            MinWidth = 72,
            Margin = new Thickness(8, 0, 0, 0)
        };
        btn.Click += (_, _) =>
        {
            string? selected = browseAction();
            if (!string.IsNullOrEmpty(selected)) textBox.Text = selected;
        };

        Grid.SetColumn(textBox, 0);
        Grid.SetColumn(btn, 1);
        g.Children.Add(textBox);
        g.Children.Add(btn);
        return g;
    }

    private static ComboBox CreateDropDown(IEnumerable<ComboOption> options)
    {
        var cmb = new ComboBox
        {
            Width = 260,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        Utils.PopulateCombo(cmb, options, null);
        return cmb;
    }

    private (FrameworkElement Row, TextBox TextBox) CreateColorPickerRow(string defaultHex)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 6, 0, 0),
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

        var btn = new Button { Content = "色選択...", MinWidth = 76 };

        void RefreshSwatch()
        {
            if (ColorAndTextFormatter.TryParseHexColor(txt.Text, out System.Drawing.Color c))
            {
                swatch.Background = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B));
            }
        }

        txt.TextChanged += (_, _) => RefreshSwatch();
        btn.Click += (_, _) =>
        {
            string? picked = Utils.PickColorHex(txt.Text, this, _isDark);
            if (!string.IsNullOrEmpty(picked)) txt.Text = picked;
        };
        RefreshSwatch();

        panel.Children.Add(txt);
        panel.Children.Add(swatch);
        panel.Children.Add(btn);
        return (panel, txt);
    }

    private (FrameworkElement Row, TextBox TextBox) CreateOverlayImagePickerRow(string imageFilter, string hintText)
    {
        var stack = new StackPanel
        {
            Margin = new Thickness(0, 6, 0, 0),
            Visibility = Visibility.Collapsed
        };

        var txt = new TextBox { Tag = "重ねるスキン画像（PNG等）のパスを入力または参照" };
        var pathRow = CreatePathBrowseRow(txt, () => Utils.BrowseFile(txt.Text, imageFilter, this));
        var hint = new TextBlock
        {
            Text = hintText,
            FontSize = 11.5,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");

        stack.Children.Add(pathRow);
        stack.Children.Add(hint);
        return (stack, txt);
    }

    private AssetRowUi AddAssetRow(Grid grid, string labelText, ComboOption[] options, string fileFilter)
    {
        var stack = new StackPanel();
        var cmb = CreateDropDown(options);
        Utils.SelectComboValue(cmb, "none");

        var txtPath = new TextBox { Tag = "絶対パスを入力（出力時に box.def 基準の相対パスへ自動変換）" };
        var pathRow = CreatePathBrowseRow(txtPath, () => Utils.BrowseFile(txtPath.Text, fileFilter, this));
        pathRow.Margin = new Thickness(0, 6, 0, 0);
        pathRow.Visibility = Visibility.Collapsed;

        cmb.SelectionChanged += (_, _) =>
        {
            pathRow.Visibility = Utils.GetSelectedValue(cmb) == "absolute_path"
                ? Visibility.Visible : Visibility.Collapsed;
        };

        stack.Children.Add(cmb);
        stack.Children.Add(pathRow);
        AddFormRow(grid, labelText, stack);

        return new AssetRowUi
        {
            ModeCombo = cmb,
            PathRow = pathRow,
            PathTextBox = txtPath
        };
    }
}
