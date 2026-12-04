using System.Text.Encodings.Web;
using System.Text.Json;

namespace BeatmapRespacer.Config;

public sealed class ResolvedPaths
{
    public string RealmPath { get; init; } = "";
    public string OsuTaikoPath { get; init; } = "";
    public string OutputRoot { get; init; } = "";
    public bool UseOsuTaikoForTitle { get; init; }
    public double TargetStar { get; init; } = 5.2;
}

public static class ConfigManager
{
    public const double DefaultTargetStar = 5.2;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>exe と同じフォルダー。</summary>
    public static string AppDirectory
    {
        get
        {
            var p = Environment.ProcessPath;
            var dir = string.IsNullOrEmpty(p) ? null : Path.GetDirectoryName(p);
            return string.IsNullOrEmpty(dir) ? AppContext.BaseDirectory : dir;
        }
    }

    public static string DefaultConfigPath => Path.Combine(AppDirectory, "config.json");

    public static string DefaultRealmPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "osu", "client.realm");

    public static AppConfig Load(string path)
    {
        var json = File.ReadAllText(path);
        var cfg = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
        Normalize(cfg);
        return cfg;
    }

    public static void Save(AppConfig cfg, string path)
    {
        Normalize(cfg);
        var json = JsonSerializer.Serialize(cfg, JsonOptions);
        File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
    }

    /// <summary>null などの欠損値を埋める。</summary>
    public static void Normalize(AppConfig cfg)
    {
        cfg.Paths ??= new PathsConfig();
        cfg.General ??= new GeneralConfig();
        cfg.Categories ??= new CategoriesConfig();
        cfg.Paths.RealmPath ??= "";
        cfg.Paths.OsuTaikoPath ??= "";
        cfg.Paths.OutputPath ??= "";
        if (double.IsNaN(cfg.General.TargetStarRating) || cfg.General.TargetStarRating < 0)
            cfg.General.TargetStarRating = DefaultTargetStar;

        var c = cfg.Categories;
        c.Title ??= DefaultTitle();
        c.Difficulty ??= DefaultDifficulty();
        c.Status ??= DefaultStatus();
        c.Collection ??= DefaultCollection();
        c.Custom ??= new CustomCategoryConfig();
        foreach (var cat in new[] { c.Title, c.Difficulty, c.Status, c.Collection })
        {
            cat.CategoryName ??= "";
            cat.Order ??= new OrderConfig();
            cat.BoxStyle ??= new BoxStyleConfig();
            cat.BoxStyle.Explanation ??= new ExplanationConfig();
            cat.CustomFolders ??= new List<CustomFolderConfig>();
            NormalizeStyle(cat.BoxStyle);
            foreach (var f in cat.CustomFolders) NormalizeCustom(f);
        }
        c.Custom.CustomFolders ??= new List<CustomFolderConfig>();
        foreach (var f in c.Custom.CustomFolders) NormalizeCustom(f);
    }

    private static void NormalizeStyle(StyleBase s)
    {
        s.BoxColorMode ??= "none";
        s.BoxColorCustom ??= "#ff87c6";
        s.ForeColorMode ??= "auto";
        s.ForeColorCustom ??= "#FFFFFF";
        s.BackColorMode ??= "auto";
        s.BackColorCustom ??= "#000000";
        s.BoxFocusSound ??= new AssetConfig();
        s.BgImage ??= new AssetConfig();
        s.BarImage ??= new AssetConfig();
        s.BoxPopImage ??= new AssetConfig();
        s.DiffBgImage ??= new AssetConfig();
    }

    private static void NormalizeCustom(CustomFolderConfig f)
    {
        NormalizeStyle(f);
        f.Title ??= "";
        f.SearchQuery ??= "";
        f.SongSort ??= "difficulty_asc";
        f.Genre ??= "";
        f.Explanation ??= "";
    }

    // ------------------------------------------------------------------
    // テンプレート
    // ------------------------------------------------------------------

    public static AppConfig CreateTemplate()
    {
        var cfg = new AppConfig
        {
            Paths = new PathsConfig { RealmPath = DefaultRealmPath, OsuTaikoPath = "", OutputPath = "" },
            General = new GeneralConfig
            {
                UseOsuTaikoFolderForTitle = true,
                TargetStarRating = DefaultTargetStar,
                DeleteDisabledCategories = false,
            },
            Categories = new CategoriesConfig
            {
                Title = DefaultTitle(),
                Difficulty = DefaultDifficulty(),
                Status = DefaultStatus(),
                Collection = DefaultCollection(),
                Custom = new CustomCategoryConfig(),
            },
        };
        return cfg;
    }

    public static CategoryConfig DefaultTitle() => new()
    {
        Enabled = true,
        CategoryName = "osu!(タイトル順)",
        Order = new OrderConfig { BoxSort = "gojuon_asc", SongSort = "difficulty_asc" },
        BoxStyle = new BoxStyleConfig
        {
            TitleMode = "unicode_prefer",
            GenreMode = "source",
            BoxColorMode = "ranked_status",
            ForeColorMode = "auto",
            BackColorMode = "auto",
        },
    };

    public static CategoryConfig DefaultDifficulty() => new()
    {
        Enabled = true,
        CategoryName = "osu!(難易度順)",
        Order = new OrderConfig { BoxSort = "difficulty_asc", SongSort = "difficulty_asc" },
        BoxStyle = new BoxStyleConfig
        {
            GenreMode = "none",
            BoxColorMode = "difficulty_color",
            ForeColorMode = "osu",
            BackColorMode = "auto",
        },
        CustomFolders =
        {
            new CustomFolderConfig
            {
                Title = "適正難易度 (★4.80～5.20)",
                MinStar = 4.80,
                MaxStar = 5.20,
                SongSort = "difficulty_asc",
                Genre = "osu!taiko",
                Explanation = "適正難易度帯の譜面を集めたよ！",
                BoxColorMode = "average_difficulty",
                ForeColorMode = "auto",
                BackColorMode = "auto",
            },
        },
    };

    public static CategoryConfig DefaultStatus() => new()
    {
        Enabled = false,
        CategoryName = "osu!(ステータス別)",
        Order = new OrderConfig { BoxSort = "status_fixed", SongSort = "gojuon_asc" },
        BoxStyle = new BoxStyleConfig
        {
            GenreMode = "none",
            BoxColorMode = "status",
            ForeColorMode = "auto",
            BackColorMode = "auto",
        },
    };

    public static CategoryConfig DefaultCollection() => new()
    {
        Enabled = true,
        CategoryName = "osu!(コレクション)",
        Order = new OrderConfig { BoxSort = "collection_order", SongSort = "collection_order" },
        BoxStyle = new BoxStyleConfig
        {
            GenreMode = "none",
            BoxColorMode = "custom",
            ForeColorMode = "auto",
            BackColorMode = "auto",
        },
    };

    // ------------------------------------------------------------------
    // パス解決
    // ------------------------------------------------------------------

    public static string CleanPath(string? p)
    {
        if (string.IsNullOrWhiteSpace(p)) return "";
        p = p.Trim().Trim('"');
        p = Environment.ExpandEnvironmentVariables(p);
        return p;
    }

    /// <summary>空値フォールバックを適用したパスを返す。検証エラーは例外。</summary>
    public static ResolvedPaths Resolve(AppConfig cfg)
    {
        var realm = CleanPath(cfg.Paths.RealmPath);
        if (realm.Length == 0) realm = DefaultRealmPath;
        var taiko = CleanPath(cfg.Paths.OsuTaikoPath);
        if (taiko.Length == 0)
            throw new InvalidOperationException("osu_taiko_path が未設定です。");

        taiko = Path.GetFullPath(taiko).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var output = CleanPath(cfg.Paths.OutputPath);
        if (output.Length == 0)
        {
            var parent = Directory.GetParent(taiko);
            if (parent == null)
                throw new InvalidOperationException("osu_taiko_path の親フォルダーを特定できません。output_path を指定してください。");
            output = parent.FullName;
        }
        output = Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var star = cfg.General.TargetStarRating;
        if (double.IsNaN(star) || star < 0) star = DefaultTargetStar;

        return new ResolvedPaths
        {
            RealmPath = Path.GetFullPath(realm),
            OsuTaikoPath = taiko,
            OutputRoot = output,
            UseOsuTaikoForTitle = cfg.General.UseOsuTaikoFolderForTitle,
            TargetStar = star,
        };
    }
}
