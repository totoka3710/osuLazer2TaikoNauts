using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace BeatmapRespacer.Codex;

internal sealed class MainForm : Form
{
    private readonly Configuration config;
    private readonly TextBox realm = new(), songs = new(), output = new(), targetStars = new();
    private readonly CheckBox inPlace = new() { Text = "タイトル順カテゴリーを osuTaiko フォルダー内に作成する", AutoSize = true };
    private readonly CheckBox delete = new() { Text = "無効になったカテゴリーを削除する", AutoSize = true };
    private readonly Dictionary<string, CheckBox> enabled = new();
    private readonly Dictionary<string, Panel> expanded = new();

    private static readonly (string Key, string Label, string Description)[] CategoryRows =
    [
        ("title", "タイトル順", "曲名でボックスをまとめます。ボックス内は難易度順に並べます。"),
        ("difficulty", "難易度順", "★の整数部分ごとのボックスと、追加の検索フォルダーを作ります。"),
        ("status", "ステータス別", "Ranked、Qualified、Loved などの状態ごとに曲をまとめます。"),
        ("collection", "コレクション", "osu!内のコレクションごとに曲をまとめます。"),
        ("custom", "カスタム", "追加した検索フォルダーだけを並べるカテゴリーです。")
    ];

    public MainForm(string? path)
    {
        config = new Configuration(path);
        Text = "BeatmapRespacer";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Width = 940; Height = 780; MinimumSize = new(780, 640); StartPosition = FormStartPosition.CenterScreen;
        try { if (File.Exists(config.FilePath)) config.Load(); } catch (Exception ex) { MessageBox.Show($"設定ファイルの読み込みに失敗しました。初期設定を表示します。\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var general = new TabPage("全体設定");
        var categories = new TabPage("カテゴリー設定");
        tabs.TabPages.AddRange([general, categories]);
        Controls.Add(tabs);
        BuildGeneralPage(general);
        BuildCategoryPage(categories);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, FlowDirection = FlowDirection.RightToLeft, Padding = new(8) };
        var run = new Button { Text = "保存して実行", AutoSize = true };
        var save = new Button { Text = "設定を保存", AutoSize = true };
        var close = new Button { Text = "閉じる", AutoSize = true };
        run.Click += (_, _) => Execute(true); save.Click += (_, _) => Execute(false); close.Click += (_, _) => Close();
        actions.Controls.AddRange([close, run, save]); Controls.Add(actions);
        LoadControls();
    }

    private void BuildGeneralPage(TabPage page)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new(22), GrowStyle = TableLayoutPanelGrowStyle.AddRows };
        layout.ColumnStyles.Add(new(SizeType.Absolute, 200)); layout.ColumnStyles.Add(new(SizeType.Percent, 100)); layout.ColumnStyles.Add(new(SizeType.Absolute, 88));
        AddPath(layout, "Realm データベース", realm, false);
        AddPath(layout, "osuTaiko フォルダー", songs, true);
        AddPath(layout, "出力先フォルダー", output, true);
        var hint = new Label { Text = "出力先を空欄にすると osuTaiko の親フォルダーを使います。", AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new(4, 0, 4, 10) };
        layout.Controls.Add(new Label(), 0, layout.RowCount); layout.Controls.Add(hint, 1, layout.RowCount); layout.SetColumnSpan(hint, 2); layout.RowCount++;
        SettingsUi.AddRow(layout, "適正難易度", targetStars, "複数の音源や背景画像から参照先を選ぶときに使います。初期値は5.2です。");
        SettingsUi.AddRow(layout, "タイトルカテゴリー", inPlace);
        SettingsUi.AddRow(layout, "生成時の整理", delete, "無効になったカテゴリー名を確認してから削除します。");
        page.Controls.Add(layout);
    }

    private void AddPath(TableLayoutPanel layout, string label, TextBox box, bool folder)
    {
        int row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new(4, 8, 4, 4) }, 0, row);
        box.Dock = DockStyle.Fill; layout.Controls.Add(box, 1, row);
        var browse = new Button { Text = "参照...", AutoSize = true };
        browse.Click += (_, _) => Browse(box, folder);
        layout.Controls.Add(browse, 2, row);
    }

    private void BuildCategoryPage(TabPage page)
    {
        var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new(18) };
        foreach (var row in CategoryRows)
        {
            var group = new Panel { Width = 850, Height = 112, Margin = new(4, 4, 4, 10), BorderStyle = BorderStyle.FixedSingle };
            var toggle = new CheckBox { Text = row.Label, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Location = new(14, 12), Tag = row.Key };
            var detail = new Panel { Location = new(14, 42), Width = 810, Height = 60, Visible = false };
            var description = new Label { Text = row.Description, AutoSize = true, MaximumSize = new Size(560, 0), Location = new(0, 6) };
            var edit = new Button { Text = "カテゴリー詳細を設定...", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new(595, 3) };
            edit.Click += (_, _) => EditCategory(row.Key, row.Label);
            detail.Controls.Add(description); detail.Controls.Add(edit); group.Controls.Add(toggle); group.Controls.Add(detail);
            enabled[row.Key] = toggle; expanded[row.Key] = detail;
            toggle.CheckedChanged += (_, _) => { detail.Visible = toggle.Checked; group.Height = toggle.Checked ? 112 : 42; };
            stack.Controls.Add(group);
        }
        page.Controls.Add(stack);
    }

    private void EditCategory(string key, string label)
    {
        JsonObject categories = config.Data["categories"] as JsonObject ?? new JsonObject();
        config.Data["categories"] = categories;
        JsonObject current = SettingsUi.CloneObject(categories[key]);
        using var dialog = new CategoryEditorDialog(key, current);
        if (dialog.ShowDialog(this) == DialogResult.OK) categories[key] = dialog.Result;
    }

    private static void Browse(TextBox destination, bool folder)
    {
        if (folder)
        {
            using var dialog = new FolderBrowserDialog { Description = "フォルダーを選択してください" };
            if (dialog.ShowDialog() == DialogResult.OK) destination.Text = dialog.SelectedPath;
        }
        else
        {
            using var dialog = new OpenFileDialog { Filter = "osu!lazer Realm|client.realm;*.realm|すべてのファイル|*.*" };
            if (dialog.ShowDialog() == DialogResult.OK) destination.Text = dialog.FileName;
        }
    }

    private void LoadControls()
    {
        realm.Text = config.Data.At("paths", "realm_path").Text();
        songs.Text = config.Data.At("paths", "osu_taiko_path").Text();
        output.Text = config.Data.At("paths", "output_path").Text();
        targetStars.Text = config.Data.At("general", "target_star_rating").Text("5.2");
        inPlace.Checked = config.Data.At("general", "use_osu_taiko_folder_for_title").Flag(true);
        delete.Checked = config.Data.At("general", "delete_disabled_categories").Flag();
        foreach (var (key, check) in enabled)
        {
            check.Checked = config.Data.At("categories", key, "enabled").Flag();
            expanded[key].Visible = check.Checked;
        }
    }

    private void ReadControls()
    {
        JsonObject paths = config.Data["paths"] as JsonObject ?? new JsonObject(); config.Data["paths"] = paths;
        paths["realm_path"] = realm.Text.Trim(); paths["osu_taiko_path"] = songs.Text.Trim(); paths["output_path"] = output.Text.Trim();
        JsonObject general = config.Data["general"] as JsonObject ?? new JsonObject(); config.Data["general"] = general;
        if (!double.TryParse(targetStars.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double stars) || stars < 0)
            throw new InvalidDataException("適正難易度には0以上の数値を入力してください。");
        general["target_star_rating"] = stars;
        general["use_osu_taiko_folder_for_title"] = inPlace.Checked;
        general["delete_disabled_categories"] = delete.Checked;
        JsonObject categories = config.Data["categories"] as JsonObject ?? new JsonObject(); config.Data["categories"] = categories;
        foreach (var (key, check) in enabled)
        {
            JsonObject category = categories[key] as JsonObject ?? new JsonObject(); categories[key] = category;
            category["enabled"] = check.Checked;
        }
    }

    private void Execute(bool generate)
    {
        try
        {
            ReadControls(); config.Save();
            if (!generate) { MessageBox.Show(this, "設定を保存しました。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            config.Validate();
            Library library = new LibraryReader().Read(config);
            string[] pending = Program.PendingDeletes(config, library).ToArray();
            if (pending.Length > 0)
            {
                DialogResult answer = MessageBox.Show(this, "次のカテゴリーを削除して生成しますか?\n\n" + string.Join("\n", pending), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes) return;
            }
            RunStats stats = new DefinitionWriter().Generate(config, library);
            string heading = stats.Written + stats.Deleted == 0 ? "変更なし" : "生成が完了しました。";
            MessageBox.Show(this, $"{heading}\nカテゴリー: {stats.Categories}\nボックス: {stats.Boxes}\n更新ファイル: {stats.Written}\n削除ファイル/カテゴリー: {stats.Deleted}\n変更なし: {stats.Unchanged}", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
