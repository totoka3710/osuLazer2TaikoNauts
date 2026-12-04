using BeatmapRespacer.Config;
using BeatmapRespacer.Logic;

namespace BeatmapRespacer.UI;

/// <summary>GUI モードのメイン画面(全体設定・カテゴリー設定・実行・ログ)。</summary>
internal sealed class MainForm : Form
{
    private readonly TextBox _realm = Ui.Text(520);
    private readonly TextBox _osuTaiko = Ui.Text(520);
    private readonly CheckBox _useTaikoForTitle = new() { Text = "タイトル順に osuTaiko フォルダーを使う", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
    private readonly TextBox _output = Ui.Text(520);
    private readonly TextBox _targetStar = Ui.Text(80);
    private readonly CheckBox _deleteDisabled = new() { Text = "無効のカテゴリーを消去", AutoSize = true, Margin = new Padding(3) };

    private readonly CategoryPanel _title = new(CategoryKind.Title, "タイトル順");
    private readonly CategoryPanel _difficulty = new(CategoryKind.Difficulty, "難易度順");
    private readonly CategoryPanel _status = new(CategoryKind.Status, "ステータス別");
    private readonly CategoryPanel _collection = new(CategoryKind.Collection, "コレクション");
    private readonly CategoryPanel _custom = new(CategoryKind.Custom, "カスタム");

    private readonly Button _saveButton = new() { Text = "設定保存", Width = 110, Height = 32 };
    private readonly Button _runButton = new() { Text = "保存して実行", Width = 130, Height = 32 };
    private readonly Button _logToggle = new() { Text = "ログ ▼", Width = 90, Height = 32 };
    private readonly TextBox _log = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 9f),
    };

    private const int DefaultLogHeight = 100;
    private Panel _bottom = null!;
    private FlowLayoutPanel _buttons = null!;
    private Splitter _splitter = null!;
    private Panel _scroll = null!;
    private GroupBox _generalGroup = null!;
    private TableLayoutPanel _generalTable = null!;
    private int _logHeight = DefaultLogHeight;
    private bool _logVisible = true;

    private readonly string _configPath = ConfigManager.DefaultConfigPath;

    public MainForm()
    {
        Text = "BeatmapRespacer";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(940, 820);
        MinimumSize = new Size(700, 500);

        // ---- 上部: スクロール領域 ----
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Location = new Point(0, 0),
            Padding = new Padding(8),
        };
        _scroll.Controls.Add(flow);

        _generalGroup = BuildGeneralGroup();
        flow.Controls.Add(_generalGroup);
        flow.Controls.Add(_title);
        flow.Controls.Add(_difficulty);
        flow.Controls.Add(_status);
        flow.Controls.Add(_collection);
        flow.Controls.Add(_custom);

        // ---- 下部: ボタン + ログ (スプリッターで高さ調整・折りたたみ可能) ----
        _bottom = new Panel { Dock = DockStyle.Bottom, Height = 44 + DefaultLogHeight };
        _buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6) };
        _buttons.Controls.Add(_saveButton);
        _buttons.Controls.Add(_runButton);
        _buttons.Controls.Add(_logToggle);
        _bottom.Controls.Add(_log);       // Fill
        _bottom.Controls.Add(_buttons);   // Top
        _log.BringToFront();

        _splitter = new Splitter { Dock = DockStyle.Bottom, Height = 5, MinSize = 60, MinExtra = 120 };

        // ドッキング順: 後ろに追加したものから先に配置される (下部 → スプリッター → 残り全体)
        Controls.Add(_scroll);
        Controls.Add(_splitter);
        Controls.Add(_bottom);

        _scroll.Resize += (_, _) => ResizeGeneralGroup();
        _logToggle.Click += (_, _) => SetLogVisible(!_logVisible);

        _saveButton.Click += (_, _) => SaveOnly();
        _runButton.Click += async (_, _) => await SaveAndRun();

        LoadConfig();
        Load += (_, _) => ResizeGeneralGroup();
    }

    private GroupBox BuildGeneralGroup()
    {
        var group = new GroupBox
        {
            Text = "全体設定",
            AutoSize = false,
            Margin = new Padding(4),
            Padding = new Padding(8, 4, 8, 8),
            Width = 600,
        };

        // 列: ラベル(固定) | 入力欄(ウィンドウ幅に追従) | 参照ボタン
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            Margin = new Padding(0),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _generalTable = table;

        void PathRow(string label, TextBox box, Action browse)
        {
            var btn = new Button { Text = "参照...", AutoSize = true, Margin = new Padding(3) };
            btn.Click += (_, _) => browse();
            box.Dock = DockStyle.Fill;
            box.Width = 100;
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(Ui.Label(label, 120), 0, row);
            table.Controls.Add(box, 1, row);
            table.Controls.Add(btn, 2, row);
        }

        PathRow("Realm *", _realm, () =>
        {
            var p = Ui.PickFile(_realm.Text, "Realm (*.realm)|*.realm|すべてのファイル (*.*)|*.*");
            if (p != null) _realm.Text = p;
        });
        PathRow("osuTaiko *", _osuTaiko, () =>
        {
            var p = Ui.PickFolder(_osuTaiko.Text);
            if (p != null) _osuTaiko.Text = p;
        });
        PathRow("output", _output, () =>
        {
            var p = Ui.PickFolder(_output.Text);
            if (p != null) _output.Text = p;
        });

        void FullRow(Control c)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(c, 1, row);
            table.SetColumnSpan(c, 2);
        }

        FullRow(new Label
        {
            Text = "※ output が空欄の場合は osuTaiko の親フォルダーを出力先にします。",
            AutoSize = true,
            Margin = new Padding(3, 0, 3, 3),
        });

        // 適正難易度
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(Ui.Label("適正難易度", 120), 0, row);
            var hint = Ui.Row("", _targetStar, new Label
            {
                Text = "0.00 以上。空欄は 5.2",
                AutoSize = true,
                Margin = new Padding(3, 8, 3, 3),
            });
            table.Controls.Add(hint, 1, row);
            table.SetColumnSpan(hint, 2);
        }

        // チェックボックス 2 つを同じ配置(縦並び)にする
        var checks = Ui.Column();
        _useTaikoForTitle.Margin = new Padding(3);
        _deleteDisabled.Margin = new Padding(3);
        checks.Controls.Add(_useTaikoForTitle);
        checks.Controls.Add(_deleteDisabled);
        FullRow(checks);

        group.Controls.Add(table);
        return group;
    }

    /// <summary>全体設定の幅を表示領域に合わせる(パス入力欄が伸び縮みする)。</summary>
    private void ResizeGeneralGroup()
    {
        if (_generalGroup == null || _generalTable == null) return;
        int width = _scroll.ClientSize.Width - 8 * 2 - _generalGroup.Margin.Horizontal
                    - SystemInformation.VerticalScrollBarWidth;
        _generalGroup.Width = Math.Max(480, width);
        _generalTable.PerformLayout();
        _generalGroup.Height = _generalTable.PreferredSize.Height
                               + _generalGroup.Padding.Vertical + 22;
    }

    // ------------------------------------------------------------------
    // ログ欄の折りたたみ
    // ------------------------------------------------------------------

    private void SetLogVisible(bool visible)
    {
        if (visible == _logVisible) return;
        if (visible)
        {
            _log.Visible = true;
            _splitter.Visible = true;
            _bottom.Height = _buttons.Height + Math.Max(60, _logHeight);
        }
        else
        {
            _logHeight = Math.Max(60, _bottom.Height - _buttons.Height);
            _log.Visible = false;
            _splitter.Visible = false;
            _bottom.Height = _buttons.Height;
        }
        _logVisible = visible;
        _logToggle.Text = visible ? "ログ ▼" : "ログ ▲";
    }

    // ------------------------------------------------------------------
    // 設定の読み書き
    // ------------------------------------------------------------------

    private void LoadConfig()
    {
        AppConfig cfg;
        try
        {
            cfg = File.Exists(_configPath) ? ConfigManager.Load(_configPath) : ConfigManager.CreateTemplate();
        }
        catch (Exception ex)
        {
            AppendLog("BR_config.json を読み込めませんでした。初期設定で起動します: " + ex.Message);
            cfg = ConfigManager.CreateTemplate();
        }

        _realm.Text = string.IsNullOrWhiteSpace(cfg.Paths.RealmPath) ? ConfigManager.DefaultRealmPath : cfg.Paths.RealmPath;
        _osuTaiko.Text = cfg.Paths.OsuTaikoPath;
        _output.Text = cfg.Paths.OutputPath;
        _useTaikoForTitle.Checked = cfg.General.UseOsuTaikoFolderForTitle;
        _targetStar.Text = (cfg.General.TargetStarRating ?? ConfigManager.DefaultTargetStar).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        _deleteDisabled.Checked = cfg.General.DeleteDisabledCategories;

        _title.Load(cfg.Categories.Title);
        _difficulty.Load(cfg.Categories.Difficulty);
        _status.Load(cfg.Categories.Status);
        _collection.Load(cfg.Categories.Collection);
        _custom.Load(cfg.Categories.Custom);
    }

    /// <summary>画面の内容から設定を組み立てる。入力エラーがあれば null。</summary>
    private AppConfig? ReadConfig(bool requirePaths)
    {
        if (!Ui.TryParseOptionalDouble(_targetStar.Text, out var star) || (star.HasValue && star.Value < 0))
        {
            MessageBox.Show(this, "適正難易度は 0.00 以上の数値か空欄にしてください。", Text);
            return null;
        }
        if (requirePaths)
        {
            if (string.IsNullOrWhiteSpace(_realm.Text) || string.IsNullOrWhiteSpace(_osuTaiko.Text))
            {
                MessageBox.Show(this, "Realm と osuTaiko は必須項目です。", Text);
                return null;
            }
        }

        var cfg = ConfigManager.CreateTemplate();
        cfg.Paths.RealmPath = _realm.Text.Trim();
        cfg.Paths.OsuTaikoPath = _osuTaiko.Text.Trim();
        cfg.Paths.OutputPath = _output.Text.Trim();
        cfg.General.UseOsuTaikoFolderForTitle = _useTaikoForTitle.Checked;
        cfg.General.TargetStarRating = star ?? ConfigManager.DefaultTargetStar;
        cfg.General.DeleteDisabledCategories = _deleteDisabled.Checked;

        _title.Save(cfg.Categories.Title);
        _difficulty.Save(cfg.Categories.Difficulty);
        _status.Save(cfg.Categories.Status);
        _collection.Save(cfg.Categories.Collection);
        _custom.Save(cfg.Categories.Custom);
        return cfg;
    }

    private bool TrySave(AppConfig cfg)
    {
        try
        {
            ConfigManager.Save(cfg, _configPath);
            AppendLog("設定を保存しました: " + _configPath);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "設定を保存できませんでした:\n" + ex.Message, Text);
            return false;
        }
    }

    private void SaveOnly()
    {
        var cfg = ReadConfig(requirePaths: false);
        if (cfg != null) TrySave(cfg);
    }

    private async Task SaveAndRun()
    {
        var cfg = ReadConfig(requirePaths: true);
        if (cfg == null) return;
        if (!TrySave(cfg)) return;

        SetBusy(true);
        try
        {
            int code = await Task.Run(() => Generator.Run(cfg, Log, ConfirmDelete));
            if (code == ExitCodes.Error) SetLogVisible(true);
            AppendLog(code switch
            {
                ExitCodes.Success => "--- 終了 (成功) ---",
                ExitCodes.Cancelled => "--- 終了 (キャンセル) ---",
                _ => "--- 終了 (エラー) ---",
            });
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _runButton.Enabled = !busy;
        _saveButton.Enabled = !busy;
        UseWaitCursor = busy;
    }

    // ------------------------------------------------------------------
    // ログ・確認ポップアップ
    // ------------------------------------------------------------------

    private void Log(string message)
    {
        if (InvokeRequired) BeginInvoke(new Action(() => AppendLog(message)));
        else AppendLog(message);
    }

    private void AppendLog(string message)
    {
        _log.AppendText(message + Environment.NewLine);
    }

    /// <summary>削除対象カテゴリー名の一覧を表示して承認を得る(ワーカースレッドから呼ばれる)。</summary>
    private bool ConfirmDelete(IReadOnlyList<string> names)
    {
        bool result = false;
        Invoke(new Action(() =>
        {
            var text = "次の無効なカテゴリーの出力を削除します。続行しますか?\n\n"
                       + string.Join("\n", names.Select(n => "・" + n));
            result = MessageBox.Show(this, text, "無効のカテゴリーを消去",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK;
        }));
        return result;
    }
}
