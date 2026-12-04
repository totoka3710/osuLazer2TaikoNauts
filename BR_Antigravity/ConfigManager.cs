using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace BeatmapRespacer;

public class ConfigManager
{
    public string ConfigFilePath { get; }
    public AppConfig CurrentConfig { get; private set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public ConfigManager(string? configFilePath = null)
    {
        ConfigFilePath = string.IsNullOrWhiteSpace(configFilePath)
            ? Path.Combine(AppContext.BaseDirectory, "BR_config.json")
            : Path.GetFullPath(configFilePath);

        CurrentConfig = CreateDefaultTemplate();
    }

    /// <summary>
    /// 初期状態のテンプレート設定を生成します。
    /// </summary>
    public static AppConfig CreateDefaultTemplate()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string defaultRealm = Path.Combine(appData, "osu", "client.realm");

        return new AppConfig
        {
            Paths = new PathsConfig
            {
                RealmPath = defaultRealm,
                OsuTaikoPath = "",
                OutputPath = ""
            },
            General = new GeneralConfig
            {
                UseOsuTaikoFolderForTitle = true,
                TargetStarRating = 5.2,
                DeleteDisabledCategories = false
            },
            Categories = new CategoriesConfig()
        };
    }

    public bool ConfigExists() => File.Exists(ConfigFilePath);

    /// <summary>
    /// GUI 用に設定を読み込みます（存在しない場合はメモリ上でテンプレートを保持）。
    /// </summary>
    public void LoadOrInitializeForGui()
    {
        if (!File.Exists(ConfigFilePath))
        {
            CurrentConfig = CreateDefaultTemplate();
            return;
        }

        try
        {
            string json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            CurrentConfig = NormalizeLoadedConfig(loaded);
        }
        catch
        {
            CurrentConfig = CreateDefaultTemplate();
        }
    }

    /// <summary>
    /// CLI 用に設定を読み込みます。
    /// BR_config.json が存在しない場合は未設定テンプレートを出力し false を返します。
    /// </summary>
    public bool TryLoadForCli(out string? errorMessage)
    {
        errorMessage = null;

        if (!File.Exists(ConfigFilePath))
        {
            CurrentConfig = CreateDefaultTemplate();
            SaveConfig();
            errorMessage =
                $"エラー: 設定ファイルが見つかりませんでした。\n" +
                $"テンプレートの BR_config.json を出力しました: {ConfigFilePath}\n" +
                $"BR_config.json の osu_taiko_path 等を設定するか、GUIモード（エクスプローラーから起動）で設定を行ってください。";
            return false;
        }

        try
        {
            string json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            CurrentConfig = NormalizeLoadedConfig(loaded);
            return true;
        }
        catch (Exception ex)
        {
            errorMessage = $"エラー: BR_config.json の読み込みに失敗しました ({ex.Message})。";
            return false;
        }
    }

    public void SaveConfig(AppConfig? config = null)
    {
        if (config != null)
        {
            CurrentConfig = NormalizeLoadedConfig(config);
        }

        string? dir = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(CurrentConfig, JsonOptions);
        string tempPath = ConfigFilePath + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(false));
        File.Move(tempPath, ConfigFilePath, overwrite: true);
    }

    /// <summary>
    /// 設定の必須入力・数値制約を検証します。
    /// </summary>
    public static bool ValidateConfig(AppConfig config, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(config.Paths.RealmPath))
        {
            errorMessage = "Realm (client.realm) のパスが入力されていません。";
            return false;
        }

        if (!File.Exists(config.Paths.RealmPath))
        {
            errorMessage = $"client.realm が見つかりません:\n{config.Paths.RealmPath}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(config.Paths.OsuTaikoPath))
        {
            errorMessage = "osuTaiko フォルダーのパスが入力されていません。";
            return false;
        }

        if (!Directory.Exists(config.Paths.OsuTaikoPath))
        {
            errorMessage = $"osuTaiko フォルダーが見つかりません:\n{config.Paths.OsuTaikoPath}";
            return false;
        }

        string manifestPath = Path.Combine(config.Paths.OsuTaikoPath, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            errorMessage = $"osuTaiko フォルダー内に manifest.json が見つかりません:\n{manifestPath}\n先に BeatmapLinker で譜面同期を実行してください。";
            return false;
        }

        string resolvedOutput = ResolveOutputPath(config);
        if (string.IsNullOrWhiteSpace(resolvedOutput))
        {
            errorMessage = "output フォルダーのパスを解決できませんでした。output パスを明示的に指定してください。";
            return false;
        }

        if (!config.General.TargetStarRating.HasValue || config.General.TargetStarRating.Value < 0.0)
        {
            errorMessage = "適正難易度には 0.00 以上の数値を指定してください。";
            return false;
        }

        errorMessage = "";
        return true;
    }

    /// <summary>
    /// output_path が空欄の場合は osu_taiko_path の親フォルダーを自動解決します。
    /// </summary>
    public static string ResolveOutputPath(AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.Paths.OutputPath))
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(config.Paths.OutputPath.Trim()));
        }

        if (string.IsNullOrWhiteSpace(config.Paths.OsuTaikoPath))
        {
            return "";
        }

        string trimmedOsuTaiko = Path.TrimEndingDirectorySeparator(Path.GetFullPath(config.Paths.OsuTaikoPath.Trim()));
        DirectoryInfo? parent = Directory.GetParent(trimmedOsuTaiko);
        return parent != null ? Path.TrimEndingDirectorySeparator(parent.FullName) : "";
    }

    /// <summary>
    /// 適正難易度の実効値（空欄・未指定・負数の場合は 5.2）を取得します。
    /// </summary>
    public static double ResolveTargetStarRating(AppConfig config)
    {
        if (config.General.TargetStarRating is double val && !double.IsNaN(val) && !double.IsInfinity(val) && val >= 0.0)
        {
            return val;
        }
        return 5.2;
    }

    private static AppConfig NormalizeLoadedConfig(AppConfig? loaded)
    {
        var template = CreateDefaultTemplate();
        if (loaded == null) return template;

        loaded.Paths ??= template.Paths;
        if (string.IsNullOrWhiteSpace(loaded.Paths.RealmPath))
        {
            loaded.Paths.RealmPath = template.Paths.RealmPath;
        }
        loaded.Paths.OsuTaikoPath ??= "";
        loaded.Paths.OutputPath ??= "";

        loaded.General ??= template.General;
        if (!loaded.General.TargetStarRating.HasValue || loaded.General.TargetStarRating.Value < 0)
        {
            loaded.General.TargetStarRating = 5.2;
        }

        loaded.Categories ??= new CategoriesConfig();
        loaded.Categories.Title ??= new TitleCategoryConfig();
        loaded.Categories.Title.Order ??= new OrderConfig { BoxSort = "gojuon_asc", SongSort = "difficulty_asc" };
        loaded.Categories.Title.Order.BoxSort = NormalizeSortKey(loaded.Categories.Title.Order.BoxSort, "gojuon_asc");
        loaded.Categories.Title.Order.SongSort = NormalizeSortKey(loaded.Categories.Title.Order.SongSort, "difficulty_asc");
        loaded.Categories.Title.BoxStyle ??= new TitleBoxStyleConfig();
        loaded.Categories.Title.BoxStyle.TitleMode = NormalizeTitleMode(loaded.Categories.Title.BoxStyle.TitleMode);
        loaded.Categories.Title.BoxStyle.BoxColorMode = NormalizeTitleBoxColorMode(loaded.Categories.Title.BoxStyle.BoxColorMode);
        loaded.Categories.Title.BoxStyle.Explanation ??= new TitleExplanationConfig();
        NormalizeBoxStyleAssets(loaded.Categories.Title.BoxStyle);
        loaded.Categories.Title.CustomFolders ??= new List<CustomFolderConfig>();
        NormalizeCustomFolders(loaded.Categories.Title.CustomFolders);

        loaded.Categories.Difficulty ??= new DifficultyCategoryConfig();
        loaded.Categories.Difficulty.Order ??= new OrderConfig { BoxSort = "difficulty_asc", SongSort = "difficulty_asc" };
        loaded.Categories.Difficulty.Order.BoxSort = NormalizeSortKey(loaded.Categories.Difficulty.Order.BoxSort, "difficulty_asc");
        loaded.Categories.Difficulty.Order.SongSort = NormalizeSortKey(loaded.Categories.Difficulty.Order.SongSort, "difficulty_asc");
        loaded.Categories.Difficulty.BoxStyle ??= new BoxStyleBaseConfig { GenreMode = "none", BoxColorMode = "difficulty_color", ForeColorMode = "osu", BackColorMode = "auto" };
        NormalizeBoxStyleAssets(loaded.Categories.Difficulty.BoxStyle);
        loaded.Categories.Difficulty.CustomFolders ??= new List<CustomFolderConfig>();
        NormalizeCustomFolders(loaded.Categories.Difficulty.CustomFolders);

        loaded.Categories.Status ??= new StatusCategoryConfig();
        loaded.Categories.Status.Order ??= new OrderConfig { BoxSort = null, SongSort = "gojuon_asc" };
        loaded.Categories.Status.Order.BoxSort = null;
        loaded.Categories.Status.Order.SongSort = NormalizeSortKey(loaded.Categories.Status.Order.SongSort, "gojuon_asc");
        loaded.Categories.Status.BoxStyle ??= new BoxStyleBaseConfig { GenreMode = "none", BoxColorMode = "status", ForeColorMode = "auto", BackColorMode = "auto" };
        loaded.Categories.Status.BoxStyle.BoxColorMode = NormalizeStatusBoxColorMode(loaded.Categories.Status.BoxStyle.BoxColorMode);
        NormalizeBoxStyleAssets(loaded.Categories.Status.BoxStyle);
        loaded.Categories.Status.CustomFolders ??= new List<CustomFolderConfig>();
        NormalizeCustomFolders(loaded.Categories.Status.CustomFolders);

        loaded.Categories.Collection ??= new CollectionCategoryConfig();
        loaded.Categories.Collection.Order ??= new OrderConfig { BoxSort = "collection_order", SongSort = "collection_order" };
        loaded.Categories.Collection.Order.BoxSort = NormalizeSortKey(loaded.Categories.Collection.Order.BoxSort, "collection_order");
        loaded.Categories.Collection.Order.SongSort = NormalizeSortKey(loaded.Categories.Collection.Order.SongSort, "collection_order");
        loaded.Categories.Collection.BoxStyle ??= new BoxStyleBaseConfig { GenreMode = "none", BoxColorMode = "custom", BoxColorCustom = "#ff87c6", ForeColorMode = "auto", BackColorMode = "auto" };
        NormalizeBoxStyleAssets(loaded.Categories.Collection.BoxStyle);
        loaded.Categories.Collection.CustomFolders ??= new List<CustomFolderConfig>();
        NormalizeCustomFolders(loaded.Categories.Collection.CustomFolders);

        loaded.Categories.Custom ??= new CustomCategoryConfig();
        loaded.Categories.Custom.CustomFolders ??= new List<CustomFolderConfig>();
        NormalizeCustomFolders(loaded.Categories.Custom.CustomFolders);

        return loaded;
    }

    private static string NormalizeSortKey(string? sort, string fallback)
    {
        if (string.IsNullOrWhiteSpace(sort)) return fallback;
        return sort.Trim().ToLowerInvariant() switch
        {
            "gojuon_english_asc" => "gojuon_en_asc",
            "gojuon_english_desc" => "gojuon_en_desc",
            var s => s
        };
    }

    private static string NormalizeTitleMode(string? mode) =>
        (mode ?? "unicode_prefer").Trim().ToLowerInvariant() switch
        {
            "romaji" or "title" or "roman" => "romaji",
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

    private static string NormalizeForeColorMode(string? mode) =>
        (mode ?? "auto").Trim().ToLowerInvariant() switch
        {
            "overlay_tint" or "frameless" or "borderless" => "borderless",
            var m when !string.IsNullOrEmpty(m) => m,
            _ => "auto"
        };

    private static string NormalizeBackColorMode(string? mode) =>
        (mode ?? "auto").Trim().ToLowerInvariant() switch
        {
            "frameless" or "overlay_tint" or "borderless" => "borderless",
            var m when !string.IsNullOrEmpty(m) => m,
            _ => "auto"
        };

    private static void NormalizeBoxStyleAssets(BoxStyleBaseConfig style)
    {
        style.ForeColorMode = NormalizeForeColorMode(style.ForeColorMode);
        style.BackColorMode = NormalizeBackColorMode(style.BackColorMode);
        style.ForeColorOverlayPath ??= "";
        style.BackColorOverlayPath ??= "";
        if (!string.IsNullOrWhiteSpace(style.LegacyOverlayImagePath))
        {
            if (string.IsNullOrWhiteSpace(style.ForeColorOverlayPath)) style.ForeColorOverlayPath = style.LegacyOverlayImagePath.Trim();
            if (string.IsNullOrWhiteSpace(style.BackColorOverlayPath)) style.BackColorOverlayPath = style.LegacyOverlayImagePath.Trim();
        }
        style.LegacyOverlayImagePath = null;
        style.BoxFocusSound ??= new AssetRefConfig();
        style.BgImage ??= new AssetRefConfig();
        style.BarImage ??= new AssetRefConfig();
        style.BoxPopImage ??= new AssetRefConfig();
        style.DiffBgImage ??= new AssetRefConfig();
    }

    private static void NormalizeCustomFolders(List<CustomFolderConfig> folders)
    {
        foreach (var f in folders)
        {
            f.Title ??= "";
            f.SearchQuery ??= "";
            f.SongSort = NormalizeSortKey(f.SongSort, "difficulty_asc");
            f.Genre ??= "";
            f.Explanation ??= "";
            f.BoxColorMode = string.IsNullOrWhiteSpace(f.BoxColorMode) ? "custom" : f.BoxColorMode;
            f.BoxColorCustom = string.IsNullOrWhiteSpace(f.BoxColorCustom) ? "#ff87c6" : f.BoxColorCustom;
            f.ForeColorMode = NormalizeForeColorMode(f.ForeColorMode);
            f.ForeColorCustom = string.IsNullOrWhiteSpace(f.ForeColorCustom) ? "#FFFFFF" : f.ForeColorCustom;
            f.ForeColorOverlayPath ??= "";
            f.BackColorMode = NormalizeBackColorMode(f.BackColorMode);
            f.BackColorCustom = string.IsNullOrWhiteSpace(f.BackColorCustom) ? "#000000" : f.BackColorCustom;
            f.BackColorOverlayPath ??= "";
            if (!string.IsNullOrWhiteSpace(f.LegacyOverlayImagePath))
            {
                if (string.IsNullOrWhiteSpace(f.ForeColorOverlayPath)) f.ForeColorOverlayPath = f.LegacyOverlayImagePath.Trim();
                if (string.IsNullOrWhiteSpace(f.BackColorOverlayPath)) f.BackColorOverlayPath = f.LegacyOverlayImagePath.Trim();
            }
            f.LegacyOverlayImagePath = null;
            f.BoxFocusSound ??= new AssetRefConfig();
            f.BgImage ??= new AssetRefConfig();
            f.BarImage ??= new AssetRefConfig();
            f.BoxPopImage ??= new AssetRefConfig();
            f.DiffBgImage ??= new AssetRefConfig();
        }
    }
}
