using System.Text.Json.Serialization;

namespace BeatmapRespacer;

// ============================================================================
// 設定ファイル (BR_config.json) データモデル
// ============================================================================

public class AppConfig
{
    [JsonPropertyName("paths")]
    public PathsConfig Paths { get; set; } = new();

    [JsonPropertyName("general")]
    public GeneralConfig General { get; set; } = new();

    [JsonPropertyName("categories")]
    public CategoriesConfig Categories { get; set; } = new();
}

public class PathsConfig
{
    [JsonPropertyName("realm_path")]
    public string RealmPath { get; set; } = "";

    [JsonPropertyName("osu_taiko_path")]
    public string OsuTaikoPath { get; set; } = "";

    [JsonPropertyName("output_path")]
    public string OutputPath { get; set; } = "";
}

public class GeneralConfig
{
    [JsonPropertyName("use_osu_taiko_folder_for_title")]
    public bool UseOsuTaikoFolderForTitle { get; set; } = true;

    [JsonPropertyName("target_star_rating")]
    public double? TargetStarRating { get; set; } = 5.2;

    [JsonPropertyName("delete_disabled_categories")]
    public bool DeleteDisabledCategories { get; set; } = false;
}

public class CategoriesConfig
{
    [JsonPropertyName("title")]
    public TitleCategoryConfig Title { get; set; } = new();

    [JsonPropertyName("difficulty")]
    public DifficultyCategoryConfig Difficulty { get; set; } = new();

    [JsonPropertyName("status")]
    public StatusCategoryConfig Status { get; set; } = new();

    [JsonPropertyName("collection")]
    public CollectionCategoryConfig Collection { get; set; } = new();

    [JsonPropertyName("custom")]
    public CustomCategoryConfig Custom { get; set; } = new();
}

public class OrderConfig
{
    [JsonPropertyName("box_sort")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BoxSort { get; set; }

    [JsonPropertyName("song_sort")]
    public string SongSort { get; set; } = "difficulty_asc";
}

public class AssetRefConfig
{
    [JsonPropertyName("mode")]
    public string Mode { get; set; } = "none";

    [JsonPropertyName("path")]
    public string Path { get; set; } = "";

    public AssetRefConfig Clone() => new() { Mode = Mode, Path = Path };
}

public class TitleExplanationConfig
{
    [JsonPropertyName("show_artist")]
    public bool ShowArtist { get; set; } = true;

    [JsonPropertyName("artist_unicode_prefer")]
    public bool ArtistUnicodePrefer { get; set; } = true;

    [JsonPropertyName("show_creator")]
    public bool ShowCreator { get; set; } = true;

    [JsonPropertyName("show_source")]
    public bool ShowSource { get; set; } = true;

    [JsonPropertyName("show_status")]
    public bool ShowStatus { get; set; } = true;

    [JsonPropertyName("show_star_rating")]
    public bool ShowStarRating { get; set; } = true;

    [JsonPropertyName("star_rating_max_chars")]
    public int StarRatingMaxChars { get; set; } = 40;
}

public class BoxStyleBaseConfig
{
    [JsonPropertyOrder(10)]
    [JsonPropertyName("genre_mode")]
    public string GenreMode { get; set; } = "none";

    [JsonPropertyOrder(11)]
    [JsonPropertyName("genre_custom")]
    public string GenreCustom { get; set; } = "";

    [JsonPropertyOrder(20)]
    [JsonPropertyName("box_color_mode")]
    public string BoxColorMode { get; set; } = "custom";

    [JsonPropertyOrder(21)]
    [JsonPropertyName("box_color_custom")]
    public string BoxColorCustom { get; set; } = "#ff87c6";

    [JsonPropertyOrder(22)]
    [JsonPropertyName("fore_color_mode")]
    public string ForeColorMode { get; set; } = "auto";

    [JsonPropertyOrder(23)]
    [JsonPropertyName("fore_color_custom")]
    public string ForeColorCustom { get; set; } = "#FFFFFF";

    [JsonPropertyOrder(24)]
    [JsonPropertyName("fore_color_overlay_path")]
    public string ForeColorOverlayPath { get; set; } = "";

    [JsonPropertyOrder(25)]
    [JsonPropertyName("back_color_mode")]
    public string BackColorMode { get; set; } = "auto";

    [JsonPropertyOrder(26)]
    [JsonPropertyName("back_color_custom")]
    public string BackColorCustom { get; set; } = "#000000";

    [JsonPropertyOrder(27)]
    [JsonPropertyName("back_color_overlay_path")]
    public string BackColorOverlayPath { get; set; } = "";

    /// <summary>旧 Codex 形式の overlay_image_path 読み込み互換用（正規化後に破棄）</summary>
    [JsonPropertyName("overlay_image_path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyOverlayImagePath { get; set; }

    [JsonPropertyOrder(28)]
    [JsonPropertyName("use_bar_decoration")]
    public bool UseBarDecoration { get; set; } = false;

    [JsonPropertyOrder(30)]
    [JsonPropertyName("box_focus_sound")]
    public AssetRefConfig BoxFocusSound { get; set; } = new();

    [JsonPropertyOrder(31)]
    [JsonPropertyName("bg_image")]
    public AssetRefConfig BgImage { get; set; } = new();

    [JsonPropertyOrder(32)]
    [JsonPropertyName("bar_image")]
    public AssetRefConfig BarImage { get; set; } = new();

    [JsonPropertyOrder(33)]
    [JsonPropertyName("box_pop_image")]
    public AssetRefConfig BoxPopImage { get; set; } = new();

    [JsonPropertyOrder(34)]
    [JsonPropertyName("diff_bg_image")]
    public AssetRefConfig DiffBgImage { get; set; } = new();
}

public class TitleBoxStyleConfig : BoxStyleBaseConfig
{
    [JsonPropertyOrder(1)]
    [JsonPropertyName("title_mode")]
    public string TitleMode { get; set; } = "unicode_prefer";

    [JsonPropertyOrder(12)]
    [JsonPropertyName("genre_source_fallback_to_title")]
    public bool GenreSourceFallbackToTitle { get; set; } = false;

    [JsonPropertyOrder(13)]
    [JsonPropertyName("explanation")]
    public TitleExplanationConfig Explanation { get; set; } = new();

    public TitleBoxStyleConfig()
    {
        GenreMode = "source";
        BoxColorMode = "ranked_status";
        ForeColorMode = "auto";
        BackColorMode = "auto";
    }
}

public class TitleCategoryConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("category_name")]
    public string CategoryName { get; set; } = "osu!(タイトル順)";

    [JsonPropertyName("order")]
    public OrderConfig Order { get; set; } = new()
    {
        BoxSort = "gojuon_asc",
        SongSort = "difficulty_asc"
    };

    [JsonPropertyName("box_style")]
    public TitleBoxStyleConfig BoxStyle { get; set; } = new();

    [JsonPropertyName("custom_folders")]
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public class DifficultyCategoryConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("category_name")]
    public string CategoryName { get; set; } = "osu!(難易度順)";

    [JsonPropertyName("order")]
    public OrderConfig Order { get; set; } = new()
    {
        BoxSort = "difficulty_asc",
        SongSort = "difficulty_asc"
    };

    [JsonPropertyName("box_style")]
    public BoxStyleBaseConfig BoxStyle { get; set; } = new()
    {
        GenreMode = "none",
        BoxColorMode = "difficulty_color",
        ForeColorMode = "osu",
        BackColorMode = "auto"
    };

    [JsonPropertyName("custom_folders")]
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public class StatusCategoryConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("category_name")]
    public string CategoryName { get; set; } = "osu!(ステータス別)";

    [JsonPropertyName("order")]
    public OrderConfig Order { get; set; } = new()
    {
        BoxSort = null,
        SongSort = "gojuon_asc"
    };

    [JsonPropertyName("box_style")]
    public BoxStyleBaseConfig BoxStyle { get; set; } = new()
    {
        GenreMode = "none",
        BoxColorMode = "status",
        ForeColorMode = "auto",
        BackColorMode = "auto"
    };

    [JsonPropertyName("custom_folders")]
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public class CollectionCategoryConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("category_name")]
    public string CategoryName { get; set; } = "osu!(コレクション)";

    [JsonPropertyName("order")]
    public OrderConfig Order { get; set; } = new()
    {
        BoxSort = "collection_order",
        SongSort = "collection_order"
    };

    [JsonPropertyName("box_style")]
    public BoxStyleBaseConfig BoxStyle { get; set; } = new()
    {
        GenreMode = "none",
        BoxColorMode = "custom",
        BoxColorCustom = "#ff87c6",
        ForeColorMode = "auto",
        BackColorMode = "auto"
    };

    [JsonPropertyName("custom_folders")]
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public class CustomCategoryConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("category_name")]
    public string CategoryName { get; set; } = "osu!(カスタム)";

    [JsonPropertyName("custom_folders")]
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public class CustomFolderConfig
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("min_star")]
    public double? MinStar { get; set; }

    [JsonPropertyName("max_star")]
    public double? MaxStar { get; set; }

    [JsonPropertyName("search_query")]
    public string SearchQuery { get; set; } = "";

    [JsonPropertyName("song_sort")]
    public string SongSort { get; set; } = "difficulty_asc";

    [JsonPropertyName("genre")]
    public string Genre { get; set; } = "";

    [JsonPropertyName("explanation")]
    public string Explanation { get; set; } = "";

    [JsonPropertyName("box_color_mode")]
    public string BoxColorMode { get; set; } = "custom";

    [JsonPropertyName("box_color_custom")]
    public string BoxColorCustom { get; set; } = "#ff87c6";

    [JsonPropertyName("fore_color_mode")]
    public string ForeColorMode { get; set; } = "auto";

    [JsonPropertyName("fore_color_custom")]
    public string ForeColorCustom { get; set; } = "#FFFFFF";

    [JsonPropertyName("fore_color_overlay_path")]
    public string ForeColorOverlayPath { get; set; } = "";

    [JsonPropertyName("back_color_mode")]
    public string BackColorMode { get; set; } = "auto";

    [JsonPropertyName("back_color_custom")]
    public string BackColorCustom { get; set; } = "#000000";

    [JsonPropertyName("back_color_overlay_path")]
    public string BackColorOverlayPath { get; set; } = "";

    /// <summary>旧 Codex 形式の overlay_image_path 読み込み互換用（正規化後に破棄）</summary>
    [JsonPropertyName("overlay_image_path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyOverlayImagePath { get; set; }

    [JsonPropertyName("use_bar_decoration")]
    public bool UseBarDecoration { get; set; } = false;

    [JsonPropertyName("box_focus_sound")]
    public AssetRefConfig BoxFocusSound { get; set; } = new();

    [JsonPropertyName("bg_image")]
    public AssetRefConfig BgImage { get; set; } = new();

    [JsonPropertyName("bar_image")]
    public AssetRefConfig BarImage { get; set; } = new();

    [JsonPropertyName("box_pop_image")]
    public AssetRefConfig BoxPopImage { get; set; } = new();

    [JsonPropertyName("diff_bg_image")]
    public AssetRefConfig DiffBgImage { get; set; } = new();

    public CustomFolderConfig Clone()
    {
        return new CustomFolderConfig
        {
            Title = Title,
            MinStar = MinStar,
            MaxStar = MaxStar,
            SearchQuery = SearchQuery,
            SongSort = SongSort,
            Genre = Genre,
            Explanation = Explanation,
            BoxColorMode = BoxColorMode,
            BoxColorCustom = BoxColorCustom,
            ForeColorMode = ForeColorMode,
            ForeColorCustom = ForeColorCustom,
            ForeColorOverlayPath = ForeColorOverlayPath,
            BackColorMode = BackColorMode,
            BackColorCustom = BackColorCustom,
            BackColorOverlayPath = BackColorOverlayPath,
            UseBarDecoration = UseBarDecoration,
            BoxFocusSound = BoxFocusSound.Clone(),
            BgImage = BgImage.Clone(),
            BarImage = BarImage.Clone(),
            BoxPopImage = BoxPopImage.Clone(),
            DiffBgImage = DiffBgImage.Clone()
        };
    }
}

// ============================================================================
// manifest.json / Realm 抽出データモデル
// ============================================================================

public class ManifestRoot
{
    [JsonPropertyName("last_synced")]
    public string LastSynced { get; set; } = "";

    [JsonPropertyName("beatmap_sets")]
    public Dictionary<string, ManifestBeatmapSet> BeatmapSets { get; set; } = new();
}

public class ManifestBeatmapSet
{
    [JsonPropertyName("folder_name")]
    public string FolderName { get; set; } = "";

    [JsonPropertyName("files")]
    public Dictionary<string, string> Files { get; set; } = new();
}

public class TaikoBeatmapInfo
{
    public string BeatmapId { get; set; } = "";
    public int OnlineId { get; set; }
    public string SetId { get; set; } = "";
    public int SetOnlineId { get; set; }
    public string FolderName { get; set; } = "";
    public string OsuFileName { get; set; } = "";
    public string FullOsuPath { get; set; } = "";
    public string Sha256Hash { get; set; } = "";
    public string Md5Hash { get; set; } = "";
    public string OnlineMd5Hash { get; set; } = "";

    // メタデータ
    public string Title { get; set; } = "";
    public string TitleUnicode { get; set; } = "";
    public string Artist { get; set; } = "";
    public string ArtistUnicode { get; set; } = "";
    public string Creator { get; set; } = "";
    public string Source { get; set; } = "";
    public string Tags { get; set; } = "";
    public List<string> UserTags { get; set; } = new();
    public string DifficultyName { get; set; } = "";
    public string? ResolvedAudioPath { get; set; }
    public string? ResolvedBackgroundPath { get; set; }

    // 数値・ステータス属性
    public double StarRating { get; set; }
    public double Bpm { get; set; }
    public double LengthMs { get; set; }
    public double OverallDifficulty { get; set; }
    public double ApproachRate { get; set; }
    public double CircleSize { get; set; }
    public double DrainRate { get; set; }
    public double SliderMultiplier { get; set; }
    public double SliderTickRate { get; set; }
    public int BeatDivisor { get; set; }
    public int PreviewTime { get; set; }
    public int TotalObjectCount { get; set; }
    public int EndTimeObjectCount { get; set; }
    public int Status { get; set; }
    public int SetStatus { get; set; }
}

public class TaikoBeatmapSetInfo
{
    public string SetId { get; set; } = "";
    public int OnlineId { get; set; }
    public string FolderName { get; set; } = "";
    public string FullFolderPath { get; set; } = "";
    public int Status { get; set; }
    public List<TaikoBeatmapInfo> Beatmaps { get; set; } = new();

    public string PrimaryTitle =>
        Beatmaps.Select(b => b.Title).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? Beatmaps.Select(b => b.TitleUnicode).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? FolderName;

    public string PrimaryTitleUnicode =>
        Beatmaps.Select(b => b.TitleUnicode).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? Beatmaps.Select(b => b.Title).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))
        ?? FolderName;
}

public class OsuCollectionInfo
{
    public int OrderIndex { get; set; }
    public string Name { get; set; } = "";
    public List<TaikoBeatmapInfo> Beatmaps { get; set; } = new();
}

public class RealmLibraryData
{
    public List<TaikoBeatmapSetInfo> BeatmapSets { get; set; } = new();
    public List<TaikoBeatmapInfo> AllBeatmaps { get; set; } = new();
    public List<OsuCollectionInfo> Collections { get; set; } = new();
    public int RawCollectionCount { get; set; }
}

public class DisabledCategoryTarget
{
    public string Key { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public bool IsOsuTaikoInPlace { get; set; }
}

public class GenerationSummary
{
    public int CategoriesGenerated { get; set; }
    public int BoxesGenerated { get; set; }
    public int FilesWritten { get; set; }
    public int FilesUnchanged { get; set; }
    public int StaleItemsRemoved { get; set; }
    public int DisabledCategoriesDeleted { get; set; }
}
