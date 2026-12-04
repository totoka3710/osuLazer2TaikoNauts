namespace BeatmapRespacer.Config;

/// <summary>config.json のルート。キー名は System.Text.Json の SnakeCaseLower で対応させている。</summary>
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
    public double TargetStarRating { get; set; } = 5.2;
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
    /// <summary>gojuon_asc / gojuon_desc / romaji_asc / romaji_desc / difficulty_asc / difficulty_desc / collection_order</summary>
    public string BoxSort { get; set; } = "difficulty_asc";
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
    public string BoxColorMode { get; set; } = "none";
    public string BoxColorCustom { get; set; } = "#ff87c6";
    public string ForeColorMode { get; set; } = "auto";
    public string ForeColorCustom { get; set; } = "#FFFFFF";
    public string BackColorMode { get; set; } = "auto";
    public string BackColorCustom { get; set; } = "#000000";
    public bool UseBarDecoration { get; set; } = false;
    public AssetConfig BoxFocusSound { get; set; } = new();
    public AssetConfig BgImage { get; set; } = new();
    public AssetConfig BarImage { get; set; } = new();
    public AssetConfig BoxPopImage { get; set; } = new();
    public AssetConfig DiffBgImage { get; set; } = new();
}

public sealed class BoxStyleConfig : StyleBase
{
    /// <summary>unicode_prefer / title (タイトル順のみ)</summary>
    public string TitleMode { get; set; } = "unicode_prefer";
    /// <summary>source(タイトル順のみ) / title / custom / none</summary>
    public string GenreMode { get; set; } = "none";
    public string GenreCustom { get; set; } = "";
    /// <summary>genre_mode が source のとき、ソースが空なら #TITLE を使う</summary>
    public bool GenreSourceFallbackToTitle { get; set; } = false;
    public ExplanationConfig Explanation { get; set; } = new();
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
    public string Title { get; set; } = "";
    public double? MinStar { get; set; }
    public double? MaxStar { get; set; }
    public string SearchQuery { get; set; } = "";
    public string SongSort { get; set; } = "difficulty_asc";
    public string Genre { get; set; } = "";
    public string Explanation { get; set; } = "";

    public CustomFolderConfig()
    {
        BoxColorMode = "none";
    }
}
