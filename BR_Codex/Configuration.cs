using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BeatmapRespacer.Codex;

internal sealed class Configuration
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonDocumentOptions ParseOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public string FilePath { get; }
    public JsonObject Data { get; set; }

    public Configuration(string? filePath = null)
    {
        FilePath = Path.GetFullPath(filePath ?? Path.Combine(AppContext.BaseDirectory, "BR_config.json"));
        Data = Defaults();
    }

    public static string DefaultRealmPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "osu", "client.realm");

    public string RealmPath
    {
        get
        {
            string value = Data.At("paths", "realm_path").Text().Trim();
            return string.IsNullOrWhiteSpace(value) ? DefaultRealmPath : value;
        }
    }

    public string SongsPath => Data.At("paths", "osu_taiko_path").Text();
    public string OutputPath => Data.At("paths", "output_path").Text();
    public double TargetStars => Data.At("general", "target_star_rating").Number(5.2);

    public string ResolvedOutputPath
    {
        get
        {
            string root = string.IsNullOrWhiteSpace(OutputPath)
                ? Directory.GetParent(Path.GetFullPath(SongsPath))?.FullName ?? Path.GetFullPath(SongsPath)
                : Path.GetFullPath(OutputPath);
            return root;
        }
    }

    public void Load()
    {
        JsonNode? parsed = JsonNode.Parse(File.ReadAllText(FilePath), documentOptions: ParseOptions);
        if (parsed is not JsonObject obj) throw new InvalidDataException("BR_config.json のルートはJSONオブジェクトである必要があります。");
        MigrateLegacy(obj);
        Data = Defaults();
        Merge(Data, obj);
        Normalize(Data);
    }

    public void Save()
    {
        Normalize(Data);
        Write(Data);
    }

    public void WriteTemplate()
    {
        Data = Defaults();
        Write(Data);
    }

    public void Validate()
    {
        if (!File.Exists(RealmPath)) throw new FileNotFoundException("client.realm がありません。", RealmPath);
        if (!Directory.Exists(SongsPath)) throw new DirectoryNotFoundException($"osuTaiko フォルダーがありません: {SongsPath}");
        if (!File.Exists(Path.Combine(SongsPath, "manifest.json"))) throw new FileNotFoundException("osuTaiko/manifest.json がありません。BeatmapLinkerで先に同期してください。", Path.Combine(SongsPath, "manifest.json"));
        if (TargetStars < 0) throw new InvalidDataException("target_star_rating は0以上にしてください。");
    }

    public static JsonObject Defaults()
    {
        string realm = DefaultRealmPath;
        JsonObject Style(string genre, string colorMode, string foreMode, bool title = false)
        {
            var style = new JsonObject();
            if (title) style["title_mode"] = "unicode_prefer";
            style["genre_mode"] = genre;
            style["genre_custom"] = "";
            if (title)
            {
                style["genre_source_fallback_to_title"] = false;
                style["explanation"] = new JsonObject
                {
                    ["show_artist"] = true,
                    ["artist_unicode_prefer"] = true,
                    ["show_creator"] = true,
                    ["show_source"] = true,
                    ["show_status"] = true,
                    ["show_star_rating"] = true,
                    ["star_rating_max_chars"] = 40
                };
            }
            style["box_color_mode"] = colorMode;
            style["box_color_custom"] = "#ff87c6";
            style["fore_color_mode"] = foreMode;
            style["fore_color_custom"] = "#FFFFFF";
            style["fore_color_overlay_path"] = "";
            style["back_color_mode"] = "auto";
            style["back_color_custom"] = "#000000";
            style["back_color_overlay_path"] = "";
            style["use_bar_decoration"] = false;
            style["box_focus_sound"] = new JsonObject { ["mode"] = "none", ["path"] = "" };
            style["bg_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" };
            style["bar_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" };
            style["box_pop_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" };
            style["diff_bg_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" };
            return style;
        }
        JsonObject Category(string name, bool on, string? boxSort, string songSort, JsonObject style)
        {
            var order = new JsonObject();
            if (boxSort is not null) order["box_sort"] = boxSort;
            order["song_sort"] = songSort;
            return new JsonObject
            {
                ["enabled"] = on,
                ["category_name"] = name,
                ["order"] = order,
                ["box_style"] = style,
                ["custom_folders"] = new JsonArray()
            };
        }
        return new JsonObject
        {
            ["paths"] = new JsonObject { ["realm_path"] = realm, ["osu_taiko_path"] = "", ["output_path"] = "" },
            ["general"] = new JsonObject { ["use_osu_taiko_folder_for_title"] = true, ["target_star_rating"] = 5.2, ["delete_disabled_categories"] = false },
            ["categories"] = new JsonObject
            {
                ["title"] = Category("osu!(タイトル順)", true, "gojuon_asc", "difficulty_asc", Style("source", "ranked_status", "auto", true)),
                ["difficulty"] = Category("osu!(難易度順)", true, "difficulty_asc", "difficulty_asc", Style("none", "difficulty_color", "osu")),
                ["status"] = Category("osu!(ステータス別)", false, null, "gojuon_asc", Style("none", "status", "auto")),
                ["collection"] = Category("osu!(コレクション)", true, "collection_order", "collection_order", Style("none", "custom", "auto")),
                ["custom"] = new JsonObject { ["enabled"] = false, ["category_name"] = "osu!(カスタム)", ["custom_folders"] = new JsonArray() }
            }
        };
    }

    /// <summary>旧 Codex 形式（直下の box_sort/song_sort や overlay_image_path）を統一仕様へマイグレーションする。</summary>
    private static void MigrateLegacy(JsonObject root)
    {
        if (root["categories"] is not JsonObject cats) return;
        foreach (string key in new[] { "title", "difficulty", "status", "collection" })
        {
            if (cats[key] is not JsonObject cat) continue;
            JsonObject order = cat["order"] as JsonObject ?? new JsonObject();
            if (cat.Remove("box_sort", out JsonNode? legacyBox) && order["box_sort"] is null && legacyBox is not null)
                order["box_sort"] = legacyBox;
            if (cat.Remove("song_sort", out JsonNode? legacySong) && order["song_sort"] is null && legacySong is not null)
                order["song_sort"] = legacySong;
            cat["order"] = order;
        }
    }

    public static void Normalize(JsonObject root)
    {
        JsonObject paths = root["paths"] as JsonObject ?? new JsonObject();
        root["paths"] = paths;
        if (string.IsNullOrWhiteSpace(paths["realm_path"].Text())) paths["realm_path"] = DefaultRealmPath;
        if (paths["osu_taiko_path"] is null) paths["osu_taiko_path"] = "";
        if (paths["output_path"] is null) paths["output_path"] = "";

        JsonObject general = root["general"] as JsonObject ?? new JsonObject();
        root["general"] = general;
        double targetStar = general["target_star_rating"].Number(5.2);
        if (double.IsNaN(targetStar) || double.IsInfinity(targetStar) || targetStar < 0) targetStar = 5.2;
        general["target_star_rating"] = targetStar;

        if (root["categories"] is not JsonObject cats) return;

        NormalizeCategory(cats["title"] as JsonObject, "title", "gojuon_asc", "difficulty_asc");
        NormalizeCategory(cats["difficulty"] as JsonObject, "difficulty", "difficulty_asc", "difficulty_asc");
        NormalizeCategory(cats["status"] as JsonObject, "status", null, "gojuon_asc");
        NormalizeCategory(cats["collection"] as JsonObject, "collection", "collection_order", "collection_order");

        if (cats["custom"] is JsonObject customCat)
            NormalizeCustomFolders(customCat);
    }

    private static void NormalizeCategory(JsonObject? cat, string key, string? defaultBoxSort, string defaultSongSort)
    {
        if (cat is null) return;

        JsonObject order = cat["order"] as JsonObject ?? new JsonObject();
        if (cat.Remove("box_sort", out JsonNode? legacyBox) && order["box_sort"] is null && legacyBox is not null)
            order["box_sort"] = legacyBox;
        if (cat.Remove("song_sort", out JsonNode? legacySong) && order["song_sort"] is null && legacySong is not null)
            order["song_sort"] = legacySong;

        if (defaultBoxSort is null)
            order.Remove("box_sort");
        else
            order["box_sort"] = NormalizeSortKey(order["box_sort"].Text(), defaultBoxSort);

        order["song_sort"] = NormalizeSortKey(order["song_sort"].Text(), defaultSongSort);
        cat["order"] = order;

        if (cat["box_style"] is JsonObject style)
        {
            if (key == "title")
            {
                style["title_mode"] = NormalizeTitleMode(style["title_mode"].Text("unicode_prefer"));
                style["box_color_mode"] = NormalizeTitleBoxColorMode(style["box_color_mode"].Text("ranked_status"));
            }
            else
            {
                style.Remove("title_mode");
                style.Remove("genre_source_fallback_to_title");
                style.Remove("explanation");
                if (key == "status")
                    style["box_color_mode"] = NormalizeStatusBoxColorMode(style["box_color_mode"].Text("status"));
            }
            NormalizeStyleCommon(style);
        }

        NormalizeCustomFolders(cat);
    }

    private static void NormalizeCustomFolders(JsonObject cat)
    {
        if (cat["custom_folders"] is not JsonArray folders) return;
        foreach (JsonNode? item in folders)
        {
            if (item is not JsonObject folder) continue;
            folder["song_sort"] = NormalizeSortKey(folder["song_sort"].Text(), "difficulty_asc");
            NormalizeStyleCommon(folder);
        }
    }

    private static void NormalizeStyleCommon(JsonObject obj)
    {
        obj["fore_color_mode"] = NormalizeColorMode(obj["fore_color_mode"].Text("auto"));
        obj["back_color_mode"] = NormalizeColorMode(obj["back_color_mode"].Text("auto"));

        string legacyOverlay = "";
        if (obj.Remove("overlay_image_path", out JsonNode? legacyNode))
            legacyOverlay = legacyNode.Text().Trim();

        string foreOverlay = obj["fore_color_overlay_path"].Text().Trim();
        string backOverlay = obj["back_color_overlay_path"].Text().Trim();
        if (string.IsNullOrEmpty(foreOverlay) && !string.IsNullOrEmpty(legacyOverlay)) foreOverlay = legacyOverlay;
        if (string.IsNullOrEmpty(backOverlay) && !string.IsNullOrEmpty(legacyOverlay)) backOverlay = legacyOverlay;

        obj["fore_color_overlay_path"] = foreOverlay;
        obj["back_color_overlay_path"] = backOverlay;
    }

    public static string NormalizeSortKey(string? sort, string fallback)
    {
        if (string.IsNullOrWhiteSpace(sort)) return fallback;
        return sort.Trim().ToLowerInvariant() switch
        {
            "gojuon_english_asc" => "gojuon_en_asc",
            "gojuon_english_desc" => "gojuon_en_desc",
            var s => s
        };
    }

    public static string NormalizeTitleMode(string? mode) =>
        (mode ?? "unicode_prefer").Trim().ToLowerInvariant() switch
        {
            "romaji" or "roman" or "title" => "romaji",
            _ => "unicode_prefer"
        };

    private static string NormalizeTitleBoxColorMode(string? mode) =>
        (mode ?? "ranked_status").Trim().ToLowerInvariant() switch
        {
            "status" or "ranked_status" => "ranked_status",
            "custom" => "custom",
            "none" => "none",
            _ => "ranked_status"
        };

    private static string NormalizeStatusBoxColorMode(string? mode) =>
        (mode ?? "status").Trim().ToLowerInvariant() switch
        {
            "status" or "ranked_status" => "status",
            "custom" => "custom",
            "none" => "none",
            _ => "status"
        };

    public static string NormalizeColorMode(string? mode) =>
        (mode ?? "auto").Trim().ToLowerInvariant() switch
        {
            "overlay_tint" or "frameless" or "borderless" => "borderless",
            var m when !string.IsNullOrEmpty(m) => m,
            _ => "auto"
        };

    private static void Merge(JsonObject target, JsonObject source)
    {
        foreach ((string key, JsonNode? value) in source)
        {
            if (target[key] is JsonObject targetObject && value is JsonObject sourceObject) Merge(targetObject, sourceObject);
            else target[key] = value?.DeepClone();
        }
    }

    private void Write(JsonObject obj)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string temp = FilePath + ".tmp";
        File.WriteAllText(temp, obj.ToJsonString(Options));
        File.Move(temp, FilePath, true);
    }
}
