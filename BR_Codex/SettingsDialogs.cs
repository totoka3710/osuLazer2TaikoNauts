using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace BeatmapRespacer.Codex;

internal sealed record Choice(string Label, string Value)
{
    public override string ToString() => Label;
}

internal static class SettingsUi
{
    public static ComboBox Combo(IEnumerable<Choice> choices, string selected)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
        combo.Items.AddRange(choices.Cast<object>().ToArray());
        int index = Enumerable.Range(0, combo.Items.Count).FirstOrDefault(i => ((Choice)combo.Items[i]!).Value == selected, -1);
        combo.SelectedIndex = index >= 0 ? index : 0;
        return combo;
    }

    public static string Value(ComboBox combo) => (combo.SelectedItem as Choice)?.Value ?? "";

    public static void AddRow(TableLayoutPanel table, string label, Control control, string? hint = null)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(4, 9, 8, 4) }, 0, row);
        control.Margin = new Padding(4, 4, 4, 4);
        table.Controls.Add(control, 1, row);
        if (!string.IsNullOrWhiteSpace(hint))
        {
            int hintRow = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var info = new Label { Text = hint, AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(620, 0), Margin = new Padding(4, 0, 4, 8) };
            table.Controls.Add(info, 1, hintRow);
        }
    }

    public static TableLayoutPanel Table()
    {
        var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(12), AutoScroll = false };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return table;
    }

    public static TextBox Text(JsonNode? node, string fallback = "") => new() { Text = node.Text(fallback), Width = 420 };

    public static Choice[] SortChoices(params string[] keys) => keys.Select(key => new Choice(key switch
    {
        "gojuon_asc" => "五十音順（昇順）", "gojuon_desc" => "五十音順（降順）",
        "gojuon_en_asc" => "英語も五十音順（昇順）", "gojuon_en_desc" => "英語も五十音順（降順）",
        "romaji_asc" => "ローマ字順（昇順）", "romaji_desc" => "ローマ字順（降順）",
        "difficulty_asc" => "難易度順（昇順）", "difficulty_desc" => "難易度順（降順）",
        "collection_order" => "osu!のコレクション順", "fixed" => "固定順（仕様書の順番）", _ => key
    }, key)).ToArray();

    public static IEnumerable<Choice> ModeChoices(IEnumerable<string> modes, bool isBackColor = false) => modes.Select(mode => new Choice(mode switch
    {
        "beatmap" => "譜面セットから選ぶ",
        "absolute_path" => "絶対パスを指定",
        "auto" => "自動",
        "osu" => "osu!の難易度カラー",
        "custom" => "カスタム入力",
        "none" => "出力しない",
        "borderless" => isBackColor ? "フチなし（オーバーレイ画像）" : "オーバーレイに馴染む色",
        "box_color" => "#BOXCOLORと同じ色",
        _ => mode
    }, mode));

    public static JsonObject CloneObject(JsonNode? input) => input?.DeepClone() as JsonObject ?? new JsonObject();

    public static void Set(JsonObject obj, string key, string value) => obj[key] = value;
    public static void Set(JsonObject obj, string key, bool value) => obj[key] = value;
    public static void Set(JsonObject obj, string key, double value) => obj[key] = value;
}

internal sealed class CategoryEditorDialog : Form
{
    private readonly string category;
    private readonly JsonObject data;
    private readonly TextBox name;
    private readonly ComboBox? boxSort;
    private readonly ComboBox? songSort;
    private readonly ListBox folders = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly List<JsonObject> folderItems = [];
    private bool folderListLoaded;
    private readonly Button styleButton = new() { Text = "box.def のスタイル...", AutoSize = true };

    public JsonObject Result { get; private set; }

    public CategoryEditorDialog(string category, JsonObject current) 
    {
        this.category = category;
        data = SettingsUi.CloneObject(current);
        Result = SettingsUi.CloneObject(current);
        string[] display = category switch { "title" => ["タイトル順"], "difficulty" => ["難易度順"], "status" => ["ステータス別"], "collection" => ["コレクション"], _ => ["カスタム"] };
        Text = display[0] + " - 詳細設定"; Width = 750; Height = 650; MinimumSize = new(650, 500); StartPosition = FormStartPosition.CenterParent;

        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var table = SettingsUi.Table();
        name = SettingsUi.Text(data.At("category_name"), "osu!(" + display[0] + ")");
        SettingsUi.AddRow(table, "カテゴリー名", name);

        if (category is "title" or "difficulty")
        {
            string[] keys = category == "title" ? ["gojuon_asc", "gojuon_desc", "gojuon_en_asc", "gojuon_en_desc", "romaji_asc", "romaji_desc"] : ["difficulty_asc", "difficulty_desc"];
            string currentBoxSort = Configuration.NormalizeSortKey((data.At("order", "box_sort") ?? data.At("box_sort")).Text(), keys[0]);
            boxSort = SettingsUi.Combo(SettingsUi.SortChoices(keys), currentBoxSort);
            SettingsUi.AddRow(table, "ボックスの並び順", boxSort);
        }
        else if (category == "collection")
        {
            string[] keys = ["gojuon_asc", "gojuon_desc", "gojuon_en_asc", "gojuon_en_desc", "romaji_asc", "romaji_desc", "collection_order"];
            string currentBoxSort = Configuration.NormalizeSortKey((data.At("order", "box_sort") ?? data.At("box_sort")).Text(), "collection_order");
            boxSort = SettingsUi.Combo(SettingsUi.SortChoices(keys), currentBoxSort);
            SettingsUi.AddRow(table, "ボックスの並び順", boxSort);
        }

        if (category != "custom")
        {
            string[] songKeys = category switch
            {
                "title" or "difficulty" => ["difficulty_asc", "difficulty_desc"],
                "status" => ["gojuon_asc", "gojuon_desc", "gojuon_en_asc", "gojuon_en_desc", "romaji_asc", "romaji_desc", "difficulty_asc", "difficulty_desc"],
                _ => ["gojuon_asc", "gojuon_desc", "gojuon_en_asc", "gojuon_en_desc", "romaji_asc", "romaji_desc", "difficulty_asc", "difficulty_desc", "collection_order"]
            };
            string currentSongSort = Configuration.NormalizeSortKey((data.At("order", "song_sort") ?? data.At("song_sort")).Text(), songKeys[0]);
            songSort = SettingsUi.Combo(SettingsUi.SortChoices(songKeys), currentSongSort);
            SettingsUi.AddRow(table, "ボックス内の譜面順", songSort);
            styleButton.Click += (_, _) => EditStyle();
            SettingsUi.AddRow(table, "ボックスの見た目", styleButton, "タイトル、説明、色、素材など12項目を設定します。");
        }

        var folderPanel = new Panel { Dock = DockStyle.Fill, Height = 230, MinimumSize = new(500, 200) };
        folders.Dock = DockStyle.Fill;
        folderPanel.Controls.Add(folders);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 116, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var add = new Button { Text = "追加...", Width = 100 };
        var edit = new Button { Text = "編集...", Width = 100 };
        var remove = new Button { Text = "削除", Width = 100 };
        var up = new Button { Text = "上へ", Width = 100 };
        var down = new Button { Text = "下へ", Width = 100 };
        add.Click += (_, _) => AddFolder(null);
        edit.Click += (_, _) => EditFolder();
        remove.Click += (_, _) => RemoveFolder();
        up.Click += (_, _) => MoveFolder(-1); down.Click += (_, _) => MoveFolder(1);
        buttons.Controls.AddRange([add, edit, remove, up, down]); folderPanel.Controls.Add(buttons);
        SettingsUi.AddRow(table, "カスタムフォルダー", folderPanel, "検索条件に合う譜面を集めたボックスを追加できます。上下ボタンで表示順を変更します。");
        LoadFolderList();
        panel.Controls.Add(table);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var ok = new Button { Text = "保存", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "キャンセル", DialogResult = DialogResult.Cancel, AutoSize = true };
        footer.Controls.AddRange([ok, cancel]); Controls.Add(panel); Controls.Add(footer); AcceptButton = ok; CancelButton = cancel;
        ok.Click += (_, _) => Commit();
    }

    private void EditStyle()
    {
        JsonObject style = SettingsUi.CloneObject(data.At("box_style"));
        if (style.Count == 0)
        {
            JsonNode? defaults = Configuration.Defaults().At("categories", category, "box_style");
            style = SettingsUi.CloneObject(defaults);
        }
        using var dialog = new BoxStyleDialog(category, style);
        if (dialog.ShowDialog(this) == DialogResult.OK) data["box_style"] = dialog.Result;
    }

    private void AddFolder(JsonObject? existing)
    {
        using var dialog = new CustomFolderDialog(category, existing);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        int selected = folders.SelectedIndex;
        if (existing is null) folderItems.Add(dialog.Result); else folderItems[selected] = dialog.Result;
        LoadFolderList(existing is null ? folderItems.Count - 1 : selected);
    }

    private void EditFolder() { int i = folders.SelectedIndex; if (i >= 0) AddFolder(folderItems[i]); }
    private void RemoveFolder() { int i = folders.SelectedIndex; if (i < 0) return; folderItems.RemoveAt(i); LoadFolderList(Math.Min(i, folderItems.Count - 1)); }
    private void MoveFolder(int offset)
    {
        int i = folders.SelectedIndex, next = i + offset;
        if (i < 0 || next < 0 || next >= folderItems.Count) return;
        (folderItems[i], folderItems[next]) = (folderItems[next], folderItems[i]); LoadFolderList(next);
    }

    private void LoadFolderList(int select = 0)
    {
        if (!folderListLoaded)
        {
            foreach (JsonNode? item in data.ArrayAt("custom_folders")) if (item is JsonObject obj) folderItems.Add(SettingsUi.CloneObject(obj));
            folderListLoaded = true;
        }
        folders.Items.Clear();
        foreach (JsonObject item in folderItems)
        {
            string title = item.At("title").Text("(名称未設定)");
            string query = item.At("search_query").Text();
            folders.Items.Add(string.IsNullOrWhiteSpace(query) ? title : title + "   —   " + query);
        }
        if (folders.Items.Count > 0) folders.SelectedIndex = Math.Clamp(select, 0, folders.Items.Count - 1);
    }

    private void Commit()
    {
        data["category_name"] = name.Text.Trim();
        data.Remove("box_sort");
        data.Remove("song_sort");
        if (category != "custom")
        {
            var order = new JsonObject();
            if (boxSort is not null) order["box_sort"] = SettingsUi.Value(boxSort);
            if (songSort is not null) order["song_sort"] = SettingsUi.Value(songSort);
            data["order"] = order;
        }
        var list = new JsonArray(); foreach (JsonObject item in folderItems) list.Add(item.DeepClone());
        data["custom_folders"] = list;
        Result = data;
    }
}

internal sealed class BoxStyleDialog : Form
{
    private readonly string category;
    private readonly JsonObject style;
    private readonly Dictionary<string, ComboBox> modes = new();
    private readonly Dictionary<string, TextBox> text = new();
    private readonly Dictionary<string, CheckBox> flags = new();
    private readonly CheckBox[] explanationFlags = new CheckBox[5];
    private NumericUpDown? explanationChars;

    public JsonObject Result { get; private set; }

    public BoxStyleDialog(string category, JsonObject value)
    {
        this.category = category; style = SettingsUi.CloneObject(value); Result = SettingsUi.CloneObject(value);
        Text = "box.def のスタイル"; Width = 760; Height = 760; MinimumSize = new(650, 550); StartPosition = FormStartPosition.CenterParent;
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var table = SettingsUi.Table();
        if (category == "title")
        {
            AddMode(table, "#TITLE の表示", "title_mode", [new("TitleUnicodeを優先", "unicode_prefer"), new("Title（ローマ字）", "romaji")], "unicode_prefer");
        }
        string[] genreModes = category == "title" ? ["source", "title", "custom", "none"] : ["title", "custom", "none"];
        AddMode(table, "#GENRE", "genre_mode", genreModes.Select(x => new Choice(x switch { "source" => "ソース", "title" => "タイトル", "custom" => "カスタム入力", _ => "出力しない" }, x)), "none");
        if (category == "title")
        {
            var fallback = new CheckBox { Text = "ソースが空の場合はタイトルを使う", AutoSize = true, Checked = style.At("genre_source_fallback_to_title").Flag() };
            flags["genre_source_fallback_to_title"] = fallback;
            SettingsUi.AddRow(table, "ソースの代替", fallback);
            modes["genre_mode"].SelectedIndexChanged += (_, _) => fallback.Enabled = SettingsUi.Value(modes["genre_mode"]) == "source";
            fallback.Enabled = SettingsUi.Value(modes["genre_mode"]) == "source";
            AddExplanation(table);
        }
        AddMode(table, "#BOXCOLOR", "box_color_mode", ColorModes(category), category switch { "title" => "ranked_status", "difficulty" => "difficulty_color", "status" => "status", _ => "custom" });
        string[] fore = category == "difficulty" ? ["auto", "osu", "custom", "none", "borderless", "box_color"] : ["auto", "custom", "none", "borderless", "box_color"];
        AddMode(table, "#FORECOLOR", "fore_color_mode", SettingsUi.ModeChoices(fore, isBackColor: false), "auto");
        AddOverlayPath(table, "前景色用 Overlay画像", "fore_color_overlay_path", "fore_color_mode", "「オーバーレイに馴染む色」を選ぶ場合に必要です。");
        AddMode(table, "#BACKCOLOR", "back_color_mode", SettingsUi.ModeChoices(["auto", "custom", "none", "borderless", "box_color"], isBackColor: true), "auto");
        AddOverlayPath(table, "背景色用 Overlay画像", "back_color_overlay_path", "back_color_mode", "「フチなし」を選ぶ場合に必要です。");
        var decoration = new CheckBox { Text = "バー装飾を使う", AutoSize = true, Checked = style.At("use_bar_decoration").Flag() };
        flags["use_bar_decoration"] = decoration; SettingsUi.AddRow(table, "#USEBARDECORATION", decoration);
        foreach ((string key, string label) in Assets)
        {
            string[] choices = category == "title" ? ["beatmap", "absolute_path", "none"] : ["absolute_path", "none"];
            AddMode(table, label + " の指定方法", key, SettingsUi.ModeChoices(choices), "none", true);
        }
        panel.Controls.Add(table);
        AddFooter(panel, () => SaveResult());
        Controls.Add(panel);
    }

    private void AddExplanation(TableLayoutPanel table)
    {
        var flagsPanel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        string[] keys = ["show_artist", "show_creator", "show_source", "show_status", "show_star_rating"];
        string[] labels = ["アーティスト", "譜面製作者", "ソース", "ステータス", "難易度一覧"];
        JsonNode? exp = style.At("explanation");
        for (int i = 0; i < keys.Length; i++)
        {
            explanationFlags[i] = new CheckBox { Text = labels[i], AutoSize = true, Checked = exp.At(keys[i]).Flag(true) };
            flagsPanel.Controls.Add(explanationFlags[i]);
        }
        var artistUnicode = new CheckBox { Text = "Unicodeアーティストを優先", AutoSize = true, Checked = exp.At("artist_unicode_prefer").Flag(true) };
        flags["artist_unicode_prefer"] = artistUnicode; flagsPanel.Controls.Add(artistUnicode);
        explanationChars = new NumericUpDown { Minimum = 8, Maximum = 200, Value = Math.Clamp(exp.At("star_rating_max_chars").Integer(40), 8, 200), Width = 90 };
        flagsPanel.Controls.Add(new Label { Text = "難易度1行の目安文字数", AutoSize = true }); flagsPanel.Controls.Add(explanationChars);
        SettingsUi.AddRow(table, "#EXPLANATION に表示", flagsPanel, "チェックした項目を上から順に説明文へ表示します。");
    }

    private static IEnumerable<Choice> ColorModes(string category)
    {
        IEnumerable<string> values = category switch
        {
            "title" => ["ranked_status", "custom", "none"],
            "status" => ["status", "custom", "none"],
            "difficulty" => ["difficulty_color", "custom", "none"],
            _ => ["custom", "none"]
        };
        return values.Select(v => new Choice(v switch { "ranked_status" or "status" => "ステータスに合わせる", "difficulty_color" => "難易度カラー", "custom" => "カスタム色", _ => "出力しない" }, v));
    }

    private void AddMode(TableLayoutPanel table, string label, string key, IEnumerable<Choice> options, string fallback, bool asset = false)
    {
        JsonNode? node = style.At(key);
        string current = asset ? node.At("mode").Text(fallback) : node.Text(fallback);
        ComboBox combo = SettingsUi.Combo(options, current); modes[key] = combo;
        SettingsUi.AddRow(table, label, combo);
        if (asset)
        {
            var path = new TextBox { Text = node.At("path").Text(), Width = 360 };
            var browse = new Button { Text = "参照...", AutoSize = true };
            browse.Click += (_, _) => { using var dialog = new OpenFileDialog(); if (dialog.ShowDialog(this) == DialogResult.OK) path.Text = dialog.FileName; };
            var flow = new FlowLayoutPanel { AutoSize = true }; flow.Controls.AddRange([path, browse]);
            text[key] = path; SettingsUi.AddRow(table, "絶対パス", flow);
            combo.SelectedIndexChanged += (_, _) => flow.Enabled = SettingsUi.Value(combo) == "absolute_path";
            flow.Enabled = SettingsUi.Value(combo) == "absolute_path";
        }
        else if (key is "genre_mode" or "box_color_mode" or "fore_color_mode" or "back_color_mode")
        {
            string textKey = key switch { "genre_mode" => "genre_custom", "box_color_mode" => "box_color_custom", "fore_color_mode" => "fore_color_custom", _ => "back_color_custom" };
            string labelText = key == "genre_mode" ? "カスタムジャンル" : "カスタムカラー";
            if (!text.ContainsKey(textKey)) AddText(table, labelText, textKey, textKey.Contains("color") ? "#FFFFFF" : "");
            combo.SelectedIndexChanged += (_, _) => text[textKey].Enabled = SettingsUi.Value(combo) == "custom";
            text[textKey].Enabled = SettingsUi.Value(combo) == "custom";
        }
    }

    private void AddText(TableLayoutPanel table, string label, string key, string fallback)
    {
        var box = SettingsUi.Text(style.At(key), fallback); text[key] = box;
        SettingsUi.AddRow(table, label, box);
    }

    private void AddOverlayPath(TableLayoutPanel table, string label, string pathKey, string modeKey, string hint)
    {
        string initial = style.At(pathKey).Text();
        if (string.IsNullOrEmpty(initial)) initial = style.At("overlay_image_path").Text();
        var path = new TextBox { Text = initial, Width = 360 };
        var browse = new Button { Text = "画像を選択...", AutoSize = true };
        browse.Click += (_, _) => { using var dialog = new OpenFileDialog { Filter = "画像ファイル|*.png;*.jpg;*.jpeg;*.bmp;*.webp|すべてのファイル|*.*" }; if (dialog.ShowDialog(this) == DialogResult.OK) path.Text = dialog.FileName; };
        var flow = new FlowLayoutPanel { AutoSize = true }; flow.Controls.AddRange([path, browse]);
        SettingsUi.AddRow(table, label, flow, hint);
        text[pathKey] = path;
        void Update() => flow.Enabled = SettingsUi.Value(modes[modeKey]) == "borderless";
        modes[modeKey].SelectedIndexChanged += (_, _) => Update();
        Update();
    }

    private void SaveResult()
    {
        foreach ((string key, ComboBox combo) in modes)
        {
            if (Assets.Any(x => x.Key == key))
            {
                JsonObject asset = SettingsUi.CloneObject(style.At(key));
                asset["mode"] = SettingsUi.Value(combo); asset["path"] = text[key].Text.Trim(); style[key] = asset;
            }
            else style[key] = SettingsUi.Value(combo);
        }
        foreach ((string key, TextBox box) in text)
            if (!Assets.Any(x => x.Key == key)) style[key] = box.Text;
        foreach ((string key, CheckBox box) in flags)
            if (key != "artist_unicode_prefer") style[key] = box.Checked;
        if (explanationFlags[0] is not null)
        {
            JsonObject e = SettingsUi.CloneObject(style.At("explanation"));
            string[] keys = ["show_artist", "show_creator", "show_source", "show_status", "show_star_rating"];
            for (int i=0;i<keys.Length;i++) e[keys[i]] = explanationFlags[i].Checked;
            e["artist_unicode_prefer"] = flags["artist_unicode_prefer"].Checked;
            e["star_rating_max_chars"] = (int)explanationChars!.Value;
            style["explanation"] = e;
        }
        style.Remove("overlay_image_path");
        Result = style;
    }

    private void AddFooter(Control parent, Action save)
    {
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var ok = new Button { Text = "保存", AutoSize = true, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "キャンセル", AutoSize = true, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => save(); footer.Controls.AddRange([ok,cancel]); parent.Controls.Add(footer); AcceptButton=ok; CancelButton=cancel;
    }

    private static readonly (string Key, string Label)[] Assets = [("box_focus_sound", "#BOXFOCUSSOUND"), ("bg_image", "#BGIMAGE"), ("bar_image", "#BARIMAGE"), ("box_pop_image", "#BOXPOPIMAGE"), ("diff_bg_image", "#DIFFBGIMAGE")];
}

internal sealed class CustomFolderDialog : Form
{
    private readonly string category;
    private readonly JsonObject data;
    private readonly TextBox title, min, max, query, genre, explanation, foreOverlayPath, backOverlayPath;
    private readonly ComboBox songSort, boxColor, fore, back;
    private readonly TextBox color;
    private readonly CheckBox decoration;
    private readonly Dictionary<string,(ComboBox mode,TextBox path)> assets = new();
    public JsonObject Result { get; private set; }

    public CustomFolderDialog(string category, JsonObject? existing)
    {
        this.category=category;
        data = existing is null ? Template() : SettingsUi.CloneObject(existing);
        Result=SettingsUi.CloneObject(data);
        Text = "カスタムフォルダー"; Width=760; Height=760; MinimumSize=new(650,550); StartPosition=FormStartPosition.CenterParent;
        var panel=new Panel{Dock=DockStyle.Fill,AutoScroll=true}; var table=SettingsUi.Table();
        title=SettingsUi.Text(data.At("title")); SettingsUi.AddRow(table,"フォルダー名 (#TITLE)",title);
        min=SettingsUi.Text(data.At("min_star")); min.Text=data.At("min_star").Text(); SettingsUi.AddRow(table,"最低難易度",min,"空欄の場合は下限なしです。");
        max=SettingsUi.Text(data.At("max_star")); max.Text=data.At("max_star").Text(); SettingsUi.AddRow(table,"最高難易度",max,"空欄の場合は上限なしです。");
        query=new TextBox{Text=data.At("search_query").Text(),Width=440}; SettingsUi.AddRow(table,"検索クエリ",query,"語句はAND、大文字 OR はOR条件です。語句をダブルクォートで囲むとフレーズ検索になります。");
        string[] sortKeys=["gojuon_asc","gojuon_desc","gojuon_en_asc","gojuon_en_desc","romaji_asc","romaji_desc","difficulty_asc","difficulty_desc"];
        songSort=SettingsUi.Combo(SettingsUi.SortChoices(sortKeys),Configuration.NormalizeSortKey(data.At("song_sort").Text(),sortKeys[0])); SettingsUi.AddRow(table,"譜面の並び順",songSort);
        genre=SettingsUi.Text(data.At("genre")); SettingsUi.AddRow(table,"#GENRE",genre);
        explanation=SettingsUi.Text(data.At("explanation")); SettingsUi.AddRow(table,"#EXPLANATION",explanation);
        var colorChoices=new List<Choice>{new("最低・最高難易度の平均カラー","average_difficulty"),new("カスタム色","custom"),new("出力しない","none")};
        boxColor=SettingsUi.Combo(colorChoices,data.At("box_color_mode").Text("custom")); SettingsUi.AddRow(table,"#BOXCOLOR",boxColor);
        color=SettingsUi.Text(data.At("box_color_custom"),"#ff87c6"); SettingsUi.AddRow(table,"カスタム色",color);
        boxColor.SelectedIndexChanged+=(_,_)=>color.Enabled=SettingsUi.Value(boxColor)=="custom"; color.Enabled=SettingsUi.Value(boxColor)=="custom";
        bool initialAverage=SettingsUi.Value(boxColor)=="average_difficulty";
        var foreModes=new List<Choice>(SettingsUi.ModeChoices(["auto","custom","none"], isBackColor: false));
        if(initialAverage) foreModes.Add(new Choice("osu!の難易度カラー","osu"));
        foreModes.AddRange([new Choice("オーバーレイに馴染む色","borderless"),new Choice("#BOXCOLORと同じ色","box_color")]);
        fore=SettingsUi.Combo(foreModes, Configuration.NormalizeColorMode(data.At("fore_color_mode").Text("auto"))); SettingsUi.AddRow(table,"#FORECOLOR",fore);
        var foreCustom=SettingsUi.Text(data.At("fore_color_custom"),"#FFFFFF"); assets["fore_color_custom"]=(new ComboBox(),foreCustom); SettingsUi.AddRow(table,"カスタム前景色",foreCustom);
        fore.SelectedIndexChanged+=(_,_)=>foreCustom.Enabled=SettingsUi.Value(fore)=="custom"; foreCustom.Enabled=SettingsUi.Value(fore)=="custom";
        string legacyOv = data.At("overlay_image_path").Text();
        foreOverlayPath = new TextBox { Text = string.IsNullOrEmpty(data.At("fore_color_overlay_path").Text()) ? legacyOv : data.At("fore_color_overlay_path").Text(), Width = 360 };
        var foreOvBrowse=new Button{Text="画像を選択...",AutoSize=true};foreOvBrowse.Click+=(_,_)=>{using var dialog=new OpenFileDialog{Filter="画像ファイル|*.png;*.jpg;*.jpeg;*.bmp;*.webp|すべてのファイル|*.*"};if(dialog.ShowDialog(this)==DialogResult.OK)foreOverlayPath.Text=dialog.FileName;};
        var foreOvFlow=new FlowLayoutPanel{AutoSize=true};foreOvFlow.Controls.AddRange([foreOverlayPath,foreOvBrowse]);SettingsUi.AddRow(table,"前景色用 Overlay画像",foreOvFlow,"「オーバーレイに馴染む色」を選ぶ場合に必要です。");
        void UpdateForeOverlay()=>foreOvFlow.Enabled=SettingsUi.Value(fore)=="borderless";
        fore.SelectedIndexChanged+=(_,_)=>UpdateForeOverlay();UpdateForeOverlay();
        back=SettingsUi.Combo(SettingsUi.ModeChoices(["auto","custom","none","borderless","box_color"], isBackColor: true),Configuration.NormalizeColorMode(data.At("back_color_mode").Text("auto"))); SettingsUi.AddRow(table,"#BACKCOLOR",back);
        var backCustom=SettingsUi.Text(data.At("back_color_custom"),"#000000"); assets["back_color_custom"]=(new ComboBox(),backCustom); SettingsUi.AddRow(table,"カスタム背景色",backCustom);
        back.SelectedIndexChanged+=(_,_)=>backCustom.Enabled=SettingsUi.Value(back)=="custom"; backCustom.Enabled=SettingsUi.Value(back)=="custom";
        backOverlayPath = new TextBox { Text = string.IsNullOrEmpty(data.At("back_color_overlay_path").Text()) ? legacyOv : data.At("back_color_overlay_path").Text(), Width = 360 };
        var backOvBrowse=new Button{Text="画像を選択...",AutoSize=true};backOvBrowse.Click+=(_,_)=>{using var dialog=new OpenFileDialog{Filter="画像ファイル|*.png;*.jpg;*.jpeg;*.bmp;*.webp|すべてのファイル|*.*"};if(dialog.ShowDialog(this)==DialogResult.OK)backOverlayPath.Text=dialog.FileName;};
        var backOvFlow=new FlowLayoutPanel{AutoSize=true};backOvFlow.Controls.AddRange([backOverlayPath,backOvBrowse]);SettingsUi.AddRow(table,"背景色用 Overlay画像",backOvFlow,"「フチなし」を選ぶ場合に必要です。");
        void UpdateBackOverlay()=>backOvFlow.Enabled=SettingsUi.Value(back)=="borderless";
        back.SelectedIndexChanged+=(_,_)=>UpdateBackOverlay();UpdateBackOverlay();
        decoration=new CheckBox{Text="バー装飾を使う",AutoSize=true,Checked=data.At("use_bar_decoration").Flag()}; SettingsUi.AddRow(table,"#USEBARDECORATION",decoration);
        foreach ((string key,string label) in new[]{("box_focus_sound","#BOXFOCUSSOUND"),("bg_image","#BGIMAGE"),("bar_image","#BARIMAGE"),("box_pop_image","#BOXPOPIMAGE"),("diff_bg_image","#DIFFBGIMAGE")}) AddAsset(table,key,label);
        boxColor.SelectedIndexChanged+=(_,_)=>{UpdateColorInput();UpdateOsuForeground();}; min.TextChanged+=(_,_)=>UpdateAverageOption(); max.TextChanged+=(_,_)=>UpdateAverageOption();
        UpdateAverageOption(); UpdateColorInput(); UpdateOsuForeground();
        panel.Controls.Add(table);
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=50,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(8)};
        var ok=new Button{Text="保存",AutoSize=true,DialogResult=DialogResult.OK}; var cancel=new Button{Text="キャンセル",AutoSize=true,DialogResult=DialogResult.Cancel};
        ok.Click+=(_,_)=>Commit(); footer.Controls.AddRange([ok,cancel]); Controls.Add(panel); Controls.Add(footer); AcceptButton=ok; CancelButton=cancel;
    }

    private static JsonObject Template() => new()
    {
        ["title"]="新しいフォルダー", ["min_star"]=null,["max_star"]=null,["search_query"]="",["song_sort"]="difficulty_asc",
        ["genre"]="",["explanation"]="",["box_color_mode"]="custom",["box_color_custom"]="#ff87c6",
        ["fore_color_mode"]="auto",["fore_color_custom"]="#FFFFFF",["fore_color_overlay_path"]="",
        ["back_color_mode"]="auto",["back_color_custom"]="#000000",["back_color_overlay_path"]="",
        ["use_bar_decoration"]=false,
        ["box_focus_sound"]=new JsonObject{["mode"]="none",["path"]=""},["bg_image"]=new JsonObject{["mode"]="none",["path"]=""},
        ["bar_image"]=new JsonObject{["mode"]="none",["path"]=""},["box_pop_image"]=new JsonObject{["mode"]="none",["path"]=""},["diff_bg_image"]=new JsonObject{["mode"]="none",["path"]=""}
    };

    private void AddAsset(TableLayoutPanel table,string key,string label)
    {
        JsonNode? value=data.At(key); var mode=SettingsUi.Combo(SettingsUi.ModeChoices(["absolute_path","none"]),value.At("mode").Text("none"));
        var path=new TextBox{Text=value.At("path").Text(),Width=340}; var browse=new Button{Text="参照...",AutoSize=true}; browse.Click+=(_,_)=>{using var dialog=new OpenFileDialog(); if(dialog.ShowDialog(this)==DialogResult.OK)path.Text=dialog.FileName;};
        var flow=new FlowLayoutPanel{AutoSize=true};flow.Controls.AddRange([mode,path,browse]);SettingsUi.AddRow(table,label,flow);assets[key]=(mode,path);
        mode.SelectedIndexChanged+=(_,_)=>{path.Enabled=SettingsUi.Value(mode)=="absolute_path";browse.Enabled=path.Enabled;};
        path.Enabled=SettingsUi.Value(mode)=="absolute_path";browse.Enabled=path.Enabled;
    }

    private void UpdateAverageOption()
    {
        bool valid=double.TryParse(min.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double lo)&&double.TryParse(max.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double hi)&&lo>=0&&hi>=lo;
        int averageIndex=-1;
        for(int i=0;i<boxColor.Items.Count;i++) if(((Choice)boxColor.Items[i]!).Value=="average_difficulty") averageIndex=i;
        if(valid&&averageIndex<0) boxColor.Items.Insert(0,new Choice("最低・最高難易度の平均カラー","average_difficulty"));
        if(!valid&&averageIndex>=0)
        {
            bool selected=SettingsUi.Value(boxColor)=="average_difficulty";
            boxColor.Items.RemoveAt(averageIndex);
            if(selected) boxColor.SelectedIndex=0;
        }
        UpdateColorInput();
        UpdateOsuForeground();
    }

    private void UpdateColorInput() => color.Enabled=SettingsUi.Value(boxColor)=="custom";

    private void UpdateOsuForeground()
    {
        bool allowed=SettingsUi.Value(boxColor)=="average_difficulty";
        int osuIndex=-1;
        for(int i=0;i<fore.Items.Count;i++) if(((Choice)fore.Items[i]!).Value=="osu") osuIndex=i;
        if(allowed&&osuIndex<0) fore.Items.Insert(1,new Choice("osu!の難易度カラー","osu"));
        if(!allowed&&osuIndex>=0)
        {
            bool selected=SettingsUi.Value(fore)=="osu";
            fore.Items.RemoveAt(osuIndex);
            if(selected) fore.SelectedIndex=0;
        }
    }

    private void Commit()
    {
        if(string.IsNullOrWhiteSpace(title.Text)){MessageBox.Show(this,"フォルダー名を入力してください。");DialogResult=DialogResult.None;return;}
        if(!TryBound(min.Text,out double? lower)||!TryBound(max.Text,out double? upper)){MessageBox.Show(this,"難易度は0以上の数値または空欄で入力してください。");DialogResult=DialogResult.None;return;}
        if(lower.HasValue&&upper.HasValue&&upper<lower){MessageBox.Show(this,"最高難易度は最低難易度以上にしてください。");DialogResult=DialogResult.None;return;}
        if(SettingsUi.Value(boxColor)=="average_difficulty"&&(!lower.HasValue||!upper.HasValue)){MessageBox.Show(this,"平均難易度カラーには最低と最高の両方が必要です。");DialogResult=DialogResult.None;return;}
        data["title"]=title.Text.Trim();data["min_star"]=lower.HasValue?JsonValue.Create(lower.Value):null;data["max_star"]=upper.HasValue?JsonValue.Create(upper.Value):null;
        data["search_query"]=query.Text;data["song_sort"]=SettingsUi.Value(songSort);data["genre"]=genre.Text;data["explanation"]=explanation.Text;
        data["box_color_mode"]=SettingsUi.Value(boxColor);data["box_color_custom"]=color.Text;data["fore_color_mode"]=SettingsUi.Value(fore);data["back_color_mode"]=SettingsUi.Value(back);
        data["fore_color_custom"]=assets["fore_color_custom"].path.Text;data["fore_color_overlay_path"]=foreOverlayPath.Text.Trim();
        data["back_color_custom"]=assets["back_color_custom"].path.Text;data["back_color_overlay_path"]=backOverlayPath.Text.Trim();
        data.Remove("overlay_image_path");
        data["use_bar_decoration"]=decoration.Checked;
        foreach((string key,(ComboBox mode,TextBox path) item) in assets.Where(x=>!x.Key.EndsWith("_custom",StringComparison.Ordinal))) data[key]=new JsonObject{["mode"]=SettingsUi.Value(item.mode),["path"]=item.path.Text};
        Result=data;
    }

    private static bool TryBound(string value,out double? result)
    {
        if(string.IsNullOrWhiteSpace(value)){result=null;return true;}
        if(double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&n>=0){result=n;return true;}
        result=null;return false;
    }
}

