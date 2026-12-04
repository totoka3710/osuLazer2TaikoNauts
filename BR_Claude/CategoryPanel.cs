using BeatmapRespacer.Config;

namespace BeatmapRespacer.UI;

/// <summary>アコーディオン式のカテゴリー設定パネル。トグルが ON のときのみ詳細を展開する。</summary>
internal sealed class CategoryPanel : Panel
{
    private readonly CategoryKind _kind;
    private readonly CheckBox _enabled;
    private readonly Button _expandButton;
    private readonly FlowLayoutPanel _body;
    private readonly TextBox _categoryName = Ui.Text(320);
    private readonly ComboBox? _boxSort;
    private readonly ComboBox? _songSort;
    private readonly BoxStyleEditor? _style;
    private readonly ListBox _folderList = new() { Width = 520, Height = 110, Margin = new Padding(3) };
    private List<CustomFolderConfig> _folders = new();
    private bool _expanded = true;

    public CategoryPanel(CategoryKind kind, string displayName)
    {
        _kind = kind;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BorderStyle = BorderStyle.FixedSingle;
        Padding = new Padding(6);
        Margin = new Padding(4);

        var root = Ui.Column();
        Controls.Add(root);

        // ヘッダー
        _enabled = new CheckBox
        {
            Text = displayName,
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(3, 6, 12, 3),
        };
        _expandButton = new Button { Text = "▲ 折りたたむ", AutoSize = true, Margin = new Padding(3) };
        root.Controls.Add(Ui.Row("", _enabled, _expandButton));

        // 本体
        _body = Ui.Column();
        root.Controls.Add(_body);

        _body.Controls.Add(Ui.Row("カテゴリー名", _categoryName));

        if (kind != CategoryKind.Custom)
        {
            var boxSortChoices = kind switch
            {
                CategoryKind.Title => Choices.Concat(Choices.Gojuon, Choices.GojuonEn, Choices.Romaji),
                CategoryKind.Difficulty => Choices.Difficulty,
                CategoryKind.Collection => Choices.Concat(Choices.Gojuon, Choices.GojuonEn, Choices.Romaji, Choices.CollectionOrder),
                _ => Array.Empty<Choice>(),
            };
            if (kind == CategoryKind.Status)
            {
                _body.Controls.Add(Ui.Row("box の並び順", new Label
                {
                    Text = "固定順: Ranked → Qualified → Loved → Pending → WIP → Graveyard → Unknown",
                    AutoSize = true,
                    Margin = new Padding(3, 8, 3, 3),
                }));
            }
            else
            {
                _boxSort = Ui.Combo(boxSortChoices);
                _body.Controls.Add(Ui.Row("box の並び順", _boxSort));
            }

            var songSortChoices = kind switch
            {
                CategoryKind.Title => Choices.Difficulty,
                CategoryKind.Difficulty => Choices.Difficulty,
                CategoryKind.Status => Choices.Concat(Choices.Gojuon, Choices.GojuonEn, Choices.Romaji, Choices.Difficulty),
                _ => Choices.Concat(Choices.Gojuon, Choices.GojuonEn, Choices.Romaji, Choices.Difficulty, Choices.CollectionOrder),
            };
            _songSort = Ui.Combo(songSortChoices);
            _body.Controls.Add(Ui.Row("box 内の並び順", _songSort));

            _body.Controls.Add(new Label { Text = "box.def 設定", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 10, 3, 3) });
            _style = new BoxStyleEditor(kind);
            _body.Controls.Add(_style);
        }

        // カスタムフォルダー
        _body.Controls.Add(new Label { Text = "カスタムフォルダー (上から順に末尾へ配置)", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 10, 3, 3) });
        var add = new Button { Text = "追加", Width = 70, Margin = new Padding(3) };
        var edit = new Button { Text = "編集", Width = 70, Margin = new Padding(3) };
        var del = new Button { Text = "削除", Width = 70, Margin = new Padding(3) };
        var up = new Button { Text = "↑", Width = 70, Margin = new Padding(3) };
        var down = new Button { Text = "↓", Width = 70, Margin = new Padding(3) };
        var btns = Ui.Column();
        btns.Controls.AddRange(new Control[] { add, edit, del, up, down });
        _body.Controls.Add(Ui.Row("", _folderList, btns));

        add.Click += (_, _) => AddFolder();
        edit.Click += (_, _) => EditFolder();
        del.Click += (_, _) => DeleteFolder();
        up.Click += (_, _) => MoveFolder(-1);
        down.Click += (_, _) => MoveFolder(1);
        _folderList.DoubleClick += (_, _) => EditFolder();

        _enabled.CheckedChanged += (_, _) => UpdateVisibility();
        _expandButton.Click += (_, _) =>
        {
            _expanded = !_expanded;
            UpdateVisibility();
        };
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        _expandButton.Visible = _enabled.Checked;
        _expandButton.Text = _expanded ? "▲ 折りたたむ" : "▼ 展開";
        _body.Visible = _enabled.Checked && _expanded;
    }

    // ---- カスタムフォルダー操作 ----

    private void RefreshList(int select = -1)
    {
        _folderList.Items.Clear();
        for (int i = 0; i < _folders.Count; i++)
        {
            var t = string.IsNullOrWhiteSpace(_folders[i].Title) ? "(無題)" : _folders[i].Title;
            _folderList.Items.Add($"{i + 1:00}. {t}");
        }
        if (select >= 0 && select < _folderList.Items.Count) _folderList.SelectedIndex = select;
    }

    private void AddFolder()
    {
        using var dlg = new CustomFolderForm(null);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        _folders.Add(dlg.Result);
        RefreshList(_folders.Count - 1);
    }

    private void EditFolder()
    {
        int i = _folderList.SelectedIndex;
        if (i < 0) return;
        using var dlg = new CustomFolderForm(_folders[i]);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        _folders[i] = dlg.Result;
        RefreshList(i);
    }

    private void DeleteFolder()
    {
        int i = _folderList.SelectedIndex;
        if (i < 0) return;
        _folders.RemoveAt(i);
        RefreshList(Math.Min(i, _folders.Count - 1));
    }

    private void MoveFolder(int delta)
    {
        int i = _folderList.SelectedIndex;
        int j = i + delta;
        if (i < 0 || j < 0 || j >= _folders.Count) return;
        (_folders[i], _folders[j]) = (_folders[j], _folders[i]);
        RefreshList(j);
    }

    // ---- 設定との入出力 ----

    public void Load(CategoryConfig c)
    {
        _enabled.Checked = c.Enabled;
        _categoryName.Text = c.CategoryName;
        if (_boxSort != null) Ui.Select(_boxSort, c.Order.BoxSort);
        if (_songSort != null) Ui.Select(_songSort, c.Order.SongSort);
        _style?.Load(c.BoxStyle);
        _folders = c.CustomFolders.Select(Clone).ToList();
        RefreshList();
        UpdateVisibility();
    }

    public void Load(CustomCategoryConfig c)
    {
        _enabled.Checked = c.Enabled;
        _categoryName.Text = c.CategoryName;
        _folders = c.CustomFolders.Select(Clone).ToList();
        RefreshList();
        UpdateVisibility();
    }

    public void Save(CategoryConfig c)
    {
        c.Enabled = _enabled.Checked;
        c.CategoryName = _categoryName.Text.Trim();
        if (_boxSort != null) c.Order.BoxSort = Ui.Value(_boxSort);
        else c.Order.BoxSort = null;
        if (_songSort != null) c.Order.SongSort = Ui.Value(_songSort);
        _style?.Save(c.BoxStyle);
        c.CustomFolders = _folders.Select(Clone).ToList();
    }

    public void Save(CustomCategoryConfig c)
    {
        c.Enabled = _enabled.Checked;
        c.CategoryName = _categoryName.Text.Trim();
        c.CustomFolders = _folders.Select(Clone).ToList();
    }

    private static CustomFolderConfig Clone(CustomFolderConfig f)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(f, ConfigManager.JsonOptions);
        return System.Text.Json.JsonSerializer.Deserialize<CustomFolderConfig>(json, ConfigManager.JsonOptions)!;
    }
}
