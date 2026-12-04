namespace BeatmapRespacer.Data;

/// <summary>osu!taiko 譜面1つ(=難易度1つ)分のメタデータ。</summary>
public sealed class BeatmapRecord
{
    public Guid Id { get; set; }
    public Guid SetId { get; set; }
    public string FolderName { get; set; } = "";
    public string OsuFileName { get; set; } = "";
    /// <summary>osuTaiko フォルダー内の .osu への絶対パス</summary>
    public string OsuFullPath { get; set; } = "";

    public string Title { get; set; } = "";
    public string TitleUnicode { get; set; } = "";
    public string Artist { get; set; } = "";
    public string ArtistUnicode { get; set; } = "";
    public string Author { get; set; } = "";
    public string Source { get; set; } = "";
    public string Tags { get; set; } = "";
    public string DifficultyName { get; set; } = "";
    public string Md5 { get; set; } = "";
    public string AudioFile { get; set; } = "";
    public string BackgroundFile { get; set; } = "";

    public double StarRating { get; set; }
    public double Bpm { get; set; }
    public double OverallDifficulty { get; set; }
    public double ApproachRate { get; set; }
    public double CircleSize { get; set; }
    public double DrainRate { get; set; }
    public double LengthMs { get; set; }
    public int StatusValue { get; set; }

    /// <summary>五十音ソート用: TitleUnicode 優先</summary>
    public string SortTitleUnicode => !string.IsNullOrEmpty(TitleUnicode) ? TitleUnicode : Title;

    /// <summary>ローマ字ソート用: Title 優先</summary>
    public string SortTitleRomaji => !string.IsNullOrEmpty(Title) ? Title : TitleUnicode;

    public string StatusGroup => StatusInfo.GroupName(StatusValue);
}

/// <summary>ビートマップセット(manifest の1エントリ)</summary>
public sealed class SetRecord
{
    public Guid Id { get; set; }
    public string FolderName { get; set; } = "";
    public string FolderPath { get; set; } = "";
    public HashSet<string>? ManifestFiles { get; set; }
    public List<BeatmapRecord> Beatmaps { get; } = new();
}

public sealed class CollectionRecord
{
    public string Name { get; set; } = "";
    public List<string> Md5Hashes { get; } = new();
}

public sealed class Library
{
    public List<SetRecord> Sets { get; } = new();
    public List<BeatmapRecord> All { get; } = new();
    public List<CollectionRecord> Collections { get; } = new();
    public Dictionary<string, BeatmapRecord> ByMd5 { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class StatusInfo
{
    /// <summary>固定順</summary>
    public static readonly string[] GroupOrder =
        { "Ranked", "Qualified", "Loved", "Pending", "WIP", "Graveyard", "Unknown" };

    public static string GroupName(int status) => status switch
    {
        1 => "Ranked",
        3 => "Qualified",
        4 => "Loved",
        0 => "Pending",
        -1 => "WIP",
        -2 => "Graveyard",
        _ => "Unknown",
    };

    /// <summary>検索クエリ用の生ステータス名</summary>
    public static string RawName(int status) => status switch
    {
        1 => "Ranked",
        2 => "Approved",
        3 => "Qualified",
        4 => "Loved",
        0 => "Pending",
        -1 => "WIP",
        -2 => "Graveyard",
        _ => "None",
    };

    public static string Color(string group) => group switch
    {
        "Ranked" => "#B0FC65",
        "Qualified" => "#64C9FB",
        "Loved" => "#FC65A9",
        "Pending" => "#FCD665",
        "WIP" => "#F69462",
        "Graveyard" => "#59666D",
        _ => "#FFFFFF",
    };
}
