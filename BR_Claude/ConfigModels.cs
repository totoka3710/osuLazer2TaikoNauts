using System.Text.Json.Serialization;

namespace BeatmapRespacer.Config;

/// <summary>BR_config.json のルート。キー名は System.Text.Json の SnakeCaseLower で対応させている。</summary>
public sealed class AppConfig
{
    public PathsConfig Paths { get; set; } = new();
    public GeneralConfig General { get; set; } = new();
    public CategoriesConfig Categories { get; set; } = new();
}

public sealed class PathsConfig
{
    public string RealmPath { get; set; } = "";
    public string OsuTaikoPath { get; set; } = "";
    public string OutputPath { get; set; } = "";
}

public sealed class GeneralConfig
{
    public bool UseOsuTaikoFolderForTitle { get; set; } = true;
    public double? TargetStarRating { get; set; } = 5.2;
    public bool DeleteDisabledCategories { get; set; } = false;
}

public sealed class CategoriesConfig
{
    public CategoryConfig Title { get; set; } = new();
    public CategoryConfig Difficulty { get; set; } = new();
    public CategoryConfig Status { get; set; } = new();
    public CategoryConfig Collection { get; set; } = new();
    public CustomCategoryConfig Custom { get; set; } = new();
}

public sealed class CategoryConfig
{
    public bool Enabled { get; set; }
    public string CategoryName { get; set; } = "";
    public OrderConfig Order { get; set; } = new();
    public BoxStyleConfig BoxStyle { get; set; } = new();
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public sealed class CustomCategoryConfig
{
    public bool Enabled { get; set; }
    public string CategoryName { get; set; } = "osu!(カスタム)";
    public List<CustomFolderConfig> CustomFolders { get; set; } = new();
}

public sealed class OrderConfig
{
    /// <summary>gojuon_asc / gojuon_desc / gojuon_en_asc / gojuon_en_desc / romaji_asc / romaji_desc / difficulty_asc / difficulty_desc / collection_order（ステータス別は null で省略）</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BoxSort { get; set; }
    public string SongSort { get; set; } = "difficulty_asc";
}

public sealed class AssetConfig
{
    /// <summary>none / beatmap(タイトル順のみ) / absolute_path</summary>
    public string Mode { get; set; } = "none";
    public string Path { get; set; } = "";
}

/// <summary>カテゴリー共通・カスタムフォルダー共通のスタイル項目</summary>
public abstract class StyleBase
{
    [JsonPropertyOrder(20)]
    public string BoxColorMode { get; set; } = "none";
    [JsonPropertyOrder(21)]
    public string BoxColorCustom { get; set; } = "#ff87c6";
    [JsonPropertyOrder(22)]
    public string ForeColorMode { get; set; } = "auto";
    [JsonPropertyOrder(23)]
    public string ForeColorCustom { get; set; } = "#FFFFFF";
    [JsonPropertyOrder(24)]
    public string ForeColorOverlayPath { get; set; } = "";
    [JsonPropertyOrder(25)]
    public string BackColorMode { get; set; } = "auto";
    [JsonPropertyOrder(26)]
    public string BackColorCustom { get; set; } = "#000000";
    [JsonPropertyOrder(27)]
    public string BackColorOverlayPath { get; set; } = "";
    /// <summary>旧 Codex 形式の overlay_image_path 読み込み互換用（正規化後に破棄）</summary>
    [JsonPropertyName("overlay_image_path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyOverlayImagePath { get; set; }
    [JsonPropertyOrder(28)]
    public bool UseBarDecoration { get; set; } = false;
    [JsonPropertyOrder(30)]
    public AssetConfig BoxFocusSound { get; set; } = new();
    [JsonPropertyOrder(31)]
    public AssetConfig BgImage { get; set; } = new();
    [JsonPropertyOrder(32)]
    public AssetConfig BarImage { get; set; } = new();
    [JsonPropertyOrder(33)]
    public AssetConfig BoxPopImage { get; set; } = new();
    [JsonPropertyOrder(34)]
    public AssetConfig DiffBgImage { get; set; } = new();
}

public sealed class BoxStyleConfig : StyleBase
{
    /// <summary>unicode_prefer / romaji (タイトル順のみ。他カテゴリーでは null で出力省略)</summary>
    [JsonPropertyOrder(1)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TitleMode { get; set; }
    /// <summary>source(タイトル順のみ) / title / custom / none</summary>
    [JsonPropertyOrder(10)]
    public string GenreMode { get; set; } = "none";
    [JsonPropertyOrder(11)]
    public string GenreCustom { get; set; } = "";
    /// <summary>genre_mode が source のとき、ソースが空なら #TITLE を使う (タイトル順のみ)</summary>
    [JsonPropertyOrder(12)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? GenreSourceFallbackToTitle { get; set; }
    [JsonPropertyOrder(13)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ExplanationConfig? Explanation { get; set; }
}

public sealed class ExplanationConfig
{
    public bool ShowArtist { get; set; } = true;
    public bool ArtistUnicodePrefer { get; set; } = true;
    public bool ShowCreator { get; set; } = true;
    public bool ShowSource { get; set; } = true;
    public bool ShowStatus { get; set; } = true;
    public bool ShowStarRating { get; set; } = true;
    public int StarRatingMaxChars { get; set; } = 40;
}

public sealed class CustomFolderConfig : StyleBase
{
    [JsonPropertyOrder(1)]
    public string Title { get; set; } = "";
    [JsonPropertyOrder(2)]
    public double? MinStar { get; set; }
    [JsonPropertyOrder(3)]
    public double? MaxStar { get; set; }
    [JsonPropertyOrder(4)]
    public string SearchQuery { get; set; } = "";
    [JsonPropertyOrder(5)]
    public string SongSort { get; set; } = "difficulty_asc";
    [JsonPropertyOrder(6)]
    public string Genre { get; set; } = "";
    [JsonPropertyOrder(7)]
    public string Explanation { get; set; } = "";

    public CustomFolderConfig()
    {
        BoxColorMode = "custom";
    }
}
