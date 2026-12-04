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

    public string FilePath { get; }
    public JsonObject Data { get; set; }

    public Configuration(string? filePath = null)
    {
        FilePath = Path.GetFullPath(filePath ?? Path.Combine(AppContext.BaseDirectory, "config.json"));
        Data = Defaults();
    }

    public string RealmPath => Data.At("paths", "realm_path").Text();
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
        JsonNode? parsed = JsonNode.Parse(File.ReadAllText(FilePath));
        if (parsed is not JsonObject obj) throw new InvalidDataException("config.json のルートはJSONオブジェクトである必要があります。");
        Data = Defaults();
        Merge(Data, obj);
    }

    public void Save() => Write(Data);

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
        string realm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "osu", "client.realm");
        JsonObject Style(string genre, string colorMode, string foreMode, bool title = false)
        {
            var style = new JsonObject
            {
                ["genre_mode"] = genre, ["genre_custom"] = "", ["box_color_mode"] = colorMode, ["box_color_custom"] = "#ff87c6",
                ["fore_color_mode"] = foreMode, ["fore_color_custom"] = "#FFFFFF", ["back_color_mode"] = "auto", ["back_color_custom"] = "#000000",
                ["use_bar_decoration"] = false,
                ["overlay_image_path"] = "",
                ["box_focus_sound"] = new JsonObject { ["mode"] = "none", ["path"] = "" },
                ["bg_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" },
                ["bar_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" },
                ["box_pop_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" },
                ["diff_bg_image"] = new JsonObject { ["mode"] = "none", ["path"] = "" }
            };
            if (title)
            {
                style["title_mode"] = "unicode_prefer";
                style["genre_source_fallback_to_title"] = false;
                style["explanation"] = new JsonObject { ["show_artist"] = true, ["artist_unicode_prefer"] = true, ["show_creator"] = true, ["show_source"] = true, ["show_status"] = true, ["show_star_rating"] = true, ["star_rating_max_chars"] = 40 };
            }
            return style;
        }
        JsonObject Category(string name, bool on, string boxSort, string songSort, JsonObject style) => new()
        {
            ["enabled"] = on, ["category_name"] = name, ["box_sort"] = boxSort, ["song_sort"] = songSort,
            ["box_style"] = style, ["custom_folders"] = new JsonArray()
        };
        return new JsonObject
        {
            ["paths"] = new JsonObject { ["realm_path"] = realm, ["osu_taiko_path"] = "", ["output_path"] = "" },
            ["general"] = new JsonObject { ["use_osu_taiko_folder_for_title"] = true, ["target_star_rating"] = 5.2, ["delete_disabled_categories"] = false },
            ["categories"] = new JsonObject
            {
                ["title"] = Category("osu!(タイトル順)", true, "gojuon_asc", "difficulty_asc", Style("source", "ranked_status", "auto", true)),
                ["difficulty"] = Category("osu!(難易度順)", true, "difficulty_asc", "difficulty_asc", Style("none", "difficulty_color", "osu")),
                ["status"] = Category("osu!(ステータス別)", false, "fixed", "gojuon_asc", Style("none", "status", "auto")),
                ["collection"] = Category("osu!(コレクション)", true, "collection_order", "collection_order", Style("none", "custom", "auto")),
                ["custom"] = new JsonObject { ["enabled"] = false, ["category_name"] = "osu!(カスタム)", ["custom_folders"] = new JsonArray() }
            }
        };
    }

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
