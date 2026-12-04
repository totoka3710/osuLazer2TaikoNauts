using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BeatmapRespacer;

public class DefGenerator
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly Regex CustomFolderDirRegex = new(@"^Custom_\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] FixedStatusBuckets =
    {
        "Ranked",
        "Qualified",
        "Loved",
        "Pending",
        "WIP",
        "Graveyard",
        "Unknown"
    };

    /// <summary>
    /// 「無効のカテゴリーを消去」が ON のときに削除対象となるカテゴリーの一覧を抽出します。
    /// </summary>
    public static List<DisabledCategoryTarget> GetDisabledCategoryCleanupTargets(
        AppConfig config,
        RealmLibraryData? library = null)
    {
        var targets = new List<DisabledCategoryTarget>();
        string osuTaikoPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(config.Paths.OsuTaikoPath));
        string outputPath = ConfigManager.ResolveOutputPath(config);
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            return targets;
        }

        // 1. タイトル順
        string titleStandaloneDir = Path.Combine(outputPath, "osuTaiko_Title");
        if (!config.Categories.Title.Enabled)
        {
            if (Directory.Exists(titleStandaloneDir))
            {
                targets.Add(new DisabledCategoryTarget
                {
                    Key = "title_standalone",
                    CategoryName = GetDisplayName(config.Categories.Title.CategoryName, "osu!(タイトル順)"),
                    TargetPath = titleStandaloneDir,
                    IsOsuTaikoInPlace = false
                });
            }

            if (HasInPlaceTitleArtifacts(osuTaikoPath))
            {
                targets.Add(new DisabledCategoryTarget
                {
                    Key = "title_inplace",
                    CategoryName = $"{GetDisplayName(config.Categories.Title.CategoryName, "osu!(タイトル順)")} (osuTaiko 内定義ファイルのみ)",
                    TargetPath = osuTaikoPath,
                    IsOsuTaikoInPlace = true
                });
            }
        }
        else if (config.General.UseOsuTaikoFolderForTitle && Directory.Exists(titleStandaloneDir))
        {
            // トグル ON への切り替え後に残存している旧 osuTaiko_Title フォルダー
            targets.Add(new DisabledCategoryTarget
            {
                Key = "title_old_standalone",
                CategoryName = $"{GetDisplayName(config.Categories.Title.CategoryName, "osu!(タイトル順)")} (旧 osuTaiko_Title フォルダー)",
                TargetPath = titleStandaloneDir,
                IsOsuTaikoInPlace = false
            });
        }
        else if (!config.General.UseOsuTaikoFolderForTitle && HasInPlaceTitleArtifacts(osuTaikoPath))
        {
            // トグル OFF への切り替え後に osuTaiko 内に残存している旧定義ファイル・Custom_* のみ安全に削除
            targets.Add(new DisabledCategoryTarget
            {
                Key = "title_old_inplace",
                CategoryName = $"{GetDisplayName(config.Categories.Title.CategoryName, "osu!(タイトル順)")} (osuTaiko 内の旧定義ファイルのみ)",
                TargetPath = osuTaikoPath,
                IsOsuTaikoInPlace = true
            });
        }

        // 2. 難易度順
        string diffDir = Path.Combine(outputPath, "osuTaiko_Difficulty");
        if (!config.Categories.Difficulty.Enabled && Directory.Exists(diffDir))
        {
            targets.Add(new DisabledCategoryTarget
            {
                Key = "difficulty",
                CategoryName = GetDisplayName(config.Categories.Difficulty.CategoryName, "osu!(難易度順)"),
                TargetPath = diffDir
            });
        }

        // 3. ステータス別
        string statusDir = Path.Combine(outputPath, "osuTaiko_Status");
        if (!config.Categories.Status.Enabled && Directory.Exists(statusDir))
        {
            targets.Add(new DisabledCategoryTarget
            {
                Key = "status",
                CategoryName = GetDisplayName(config.Categories.Status.CategoryName, "osu!(ステータス別)"),
                TargetPath = statusDir
            });
        }

        // 4. コレクション（無効、またはコレクション0件＆カスタムフォルダー0件で非出力の場合）
        string colDir = Path.Combine(outputPath, "osuTaiko_Collection");
        bool collectionWillOutput = config.Categories.Collection.Enabled
            && (library == null
                ? true
                : (library.Collections.Count > 0 || config.Categories.Collection.CustomFolders.Count > 0));
        if (!collectionWillOutput && Directory.Exists(colDir))
        {
            targets.Add(new DisabledCategoryTarget
            {
                Key = "collection",
                CategoryName = GetDisplayName(config.Categories.Collection.CategoryName, "osu!(コレクション)"),
                TargetPath = colDir
            });
        }

        // 5. カスタム（無効、またはカスタムフォルダー0件で非出力の場合）
        string customDir = Path.Combine(outputPath, "osuTaiko_Custom");
        bool customWillOutput = config.Categories.Custom.Enabled
            && config.Categories.Custom.CustomFolders.Count > 0;
        if (!customWillOutput && Directory.Exists(customDir))
        {
            targets.Add(new DisabledCategoryTarget
            {
                Key = "custom",
                CategoryName = GetDisplayName(config.Categories.Custom.CategoryName, "osu!(カスタム)"),
                TargetPath = customDir
            });
        }

        return targets;
    }

    /// <summary>
    /// 承認済みの無効カテゴリー群を安全にクリーンアップします。
    /// osu_taiko_path 本体のシンボリックリンクや manifest.json は絶対に削除しません。
    /// </summary>
    public static int DeleteDisabledCategories(IEnumerable<DisabledCategoryTarget> targets)
    {
        int count = 0;
        foreach (var target in targets)
        {
            if (target.IsOsuTaikoInPlace)
            {
                CleanupInPlaceTitleArtifacts(target.TargetPath);
                count++;
            }
            else if (Directory.Exists(target.TargetPath))
            {
                Directory.Delete(target.TargetPath, recursive: true);
                count++;
            }
        }
        return count;
    }

    public GenerationSummary GenerateAll(AppConfig config, RealmLibraryData library)
    {
        var summary = new GenerationSummary();
        string osuTaikoPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(config.Paths.OsuTaikoPath));
        string outputPath = ConfigManager.ResolveOutputPath(config);
        double targetStar = ConfigManager.ResolveTargetStarRating(config);

        Directory.CreateDirectory(outputPath);

        // 1. タイトル順カテゴリー
        if (config.Categories.Title.Enabled)
        {
            GenerateTitleCategory(config, library, osuTaikoPath, outputPath, targetStar, summary);
        }

        // 2. 難易度順カテゴリー
        if (config.Categories.Difficulty.Enabled)
        {
            GenerateDifficultyCategory(config.Categories.Difficulty, library, outputPath, summary);
        }

        // 3. ステータス別カテゴリー
        if (config.Categories.Status.Enabled)
        {
            GenerateStatusCategory(config.Categories.Status, library, outputPath, summary);
        }

        // 4. コレクションカテゴリー
        // osu!側にコレクションが1つも存在せず、カスタムフォルダーも未設定の場合は出力しない
        if (config.Categories.Collection.Enabled
            && (library.Collections.Count > 0 || config.Categories.Collection.CustomFolders.Count > 0))
        {
            GenerateCollectionCategory(config.Categories.Collection, library, outputPath, summary);
        }

        // 5. カスタムカテゴリー
        // カスタムフォルダーが未設定の場合は出力しない
        if (config.Categories.Custom.Enabled && config.Categories.Custom.CustomFolders.Count > 0)
        {
            GenerateCustomCategory(config.Categories.Custom, library, outputPath, summary);
        }

        return summary;
    }

    // ========================================================================
    // 1. タイトル順カテゴリー生成
    // ========================================================================

    private static void GenerateTitleCategory(
        AppConfig config,
        RealmLibraryData library,
        string osuTaikoPath,
        string outputPath,
        double targetStar,
        GenerationSummary summary)
    {
        var cat = config.Categories.Title;
        bool inPlace = config.General.UseOsuTaikoFolderForTitle;
        string categoryDir = inPlace ? osuTaikoPath : Path.Combine(outputPath, "osuTaiko_Title");
        Directory.CreateDirectory(categoryDir);

        var sortedSets = SortEngine.SortTitleSets(library.BeatmapSets, cat.Order.BoxSort);
        var boxTitles = new List<string>();
        var activeSubDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var set in sortedSets)
        {
            string boxDir = inPlace ? set.FullFolderPath : Path.Combine(categoryDir, set.FolderName);
            Directory.CreateDirectory(boxDir);
            activeSubDirs.Add(Path.GetFileName(boxDir));

            string boxTitle = ResolveTitleCategoryBoxTitle(set, cat.BoxStyle.TitleMode);
            boxTitles.Add(boxTitle);

            string boxDefContent = BuildTitleBoxDefContent(set, boxDir, boxTitle, cat.BoxStyle, targetStar);
            WriteFileIfChanged(Path.Combine(boxDir, "box.def"), boxDefContent, summary);

            var sortedSongs = SortEngine.SortBeatmaps(set.Beatmaps, cat.Order.SongSort);
            string songOrderContent = BuildSongOrderDefContent(boxDir, sortedSongs);
            WriteFileIfChanged(Path.Combine(boxDir, "order.def"), songOrderContent, summary);

            summary.BoxesGenerated++;
        }

        // カスタムフォルダーを末尾に追加
        GenerateCustomFoldersIntoCategory(
            categoryDir,
            cat.CustomFolders,
            library.AllBeatmaps,
            boxTitles,
            activeSubDirs,
            summary);

        // カテゴリー直下の category.def / order.def
        WriteFileIfChanged(
            Path.Combine(categoryDir, "category.def"),
            BuildCategoryDefContent(GetDisplayName(cat.CategoryName, "osu!(タイトル順)")),
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "order.def"),
            BuildBoxOrderDefContent(boxTitles),
            summary);

        // 不要になったサブフォルダーのクリーンアップ
        if (inPlace)
        {
            CleanupStaleInPlaceTitleSubfolders(osuTaikoPath, activeSubDirs, summary);
        }
        else
        {
            CleanupStaleDedicatedSubfolders(categoryDir, activeSubDirs, summary);
        }

        summary.CategoriesGenerated++;
    }

    private static string ResolveTitleCategoryBoxTitle(TaikoBeatmapSetInfo set, string? titleMode)
    {
        bool preferUnicode = !string.Equals(titleMode, "romaji", StringComparison.OrdinalIgnoreCase)
                             && !string.Equals(titleMode, "title", StringComparison.OrdinalIgnoreCase)
                             && !string.Equals(titleMode, "roman", StringComparison.OrdinalIgnoreCase);

        string unicode = set.Beatmaps.Select(b => b.TitleUnicode).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "";
        string ascii = set.Beatmaps.Select(b => b.Title).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "";

        if (preferUnicode)
        {
            if (!string.IsNullOrWhiteSpace(unicode)) return unicode.Trim();
            if (!string.IsNullOrWhiteSpace(ascii)) return ascii.Trim();
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(ascii)) return ascii.Trim();
            if (!string.IsNullOrWhiteSpace(unicode)) return unicode.Trim();
        }

        return set.FolderName;
    }

    private static string BuildTitleBoxDefContent(
        TaikoBeatmapSetInfo set,
        string boxDir,
        string boxTitle,
        TitleBoxStyleConfig style,
        double targetStar)
    {
        var lines = new List<string>
        {
            $"#TITLE:{SanitizeSingleLine(boxTitle)}"
        };

        // #GENRE
        string? genre = ResolveTitleGenre(set, boxTitle, style);
        if (!string.IsNullOrEmpty(genre))
        {
            lines.Add($"#GENRE:{SanitizeSingleLine(genre)}");
        }

        // #EXPLANATION
        string? explanation = BuildTitleExplanation(set, style.Explanation);
        if (!string.IsNullOrEmpty(explanation))
        {
            lines.Add($"#EXPLANATION:{explanation}");
        }

        // #BOXCOLOR / #FORECOLOR / #BACKCOLOR
        string? boxColor = (style.BoxColorMode ?? "ranked_status").ToLowerInvariant() switch
        {
            "ranked_status" or "status" => ColorAndTextFormatter.GetStatusBoxColorHex(set.Status),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(style.BoxColorCustom, "#FF87C6"),
            _ => null // none
        };
        AppendColorAndBarDirectives(lines, boxColor, style, starForOsuForeColor: null);

        // 素材5項目（適正難易度に最も近い譜面の素材を優先）
        var orderedByTargetStar = set.Beatmaps
            .OrderBy(b => Math.Abs(b.StarRating - targetStar))
            .ThenBy(b => b.StarRating)
            .ToList();

        string? repAudio = orderedByTargetStar.Select(b => b.ResolvedAudioPath).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p));
        string? repBg = orderedByTargetStar.Select(b => b.ResolvedBackgroundPath).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p));

        AppendAssetDirective(lines, "#BOXFOCUSSOUND", style.BoxFocusSound, boxDir, repAudio);
        AppendAssetDirective(lines, "#BGIMAGE", style.BgImage, boxDir, repBg);
        AppendAssetDirective(lines, "#BARIMAGE", style.BarImage, boxDir, repBg);
        AppendAssetDirective(lines, "#BOXPOPIMAGE", style.BoxPopImage, boxDir, repBg);
        AppendAssetDirective(lines, "#DIFFBGIMAGE", style.DiffBgImage, boxDir, repBg);

        return string.Join("\r\n", lines) + "\r\n";
    }

    private static string? ResolveTitleGenre(TaikoBeatmapSetInfo set, string boxTitle, TitleBoxStyleConfig style)
    {
        string mode = (style.GenreMode ?? "source").ToLowerInvariant();
        return mode switch
        {
            "source" => ResolveSourceGenre(set, boxTitle, style.GenreSourceFallbackToTitle),
            "title" => boxTitle,
            "custom" => string.IsNullOrWhiteSpace(style.GenreCustom) ? null : style.GenreCustom.Trim(),
            _ => null
        };
    }

    private static string ResolveSourceGenre(TaikoBeatmapSetInfo set, string boxTitle, bool fallbackToTitle)
    {
        var distinctSources = DistinctNonEmpty(set.Beatmaps.Select(b => b.Source));
        if (distinctSources.Count > 0)
        {
            return string.Join("、", distinctSources);
        }
        return fallbackToTitle ? boxTitle : "osu!taiko";
    }

    private static string? BuildTitleExplanation(TaikoBeatmapSetInfo set, TitleExplanationConfig exp)
    {
        var parts = new List<string>();

        if (exp.ShowArtist)
        {
            var artists = DistinctNonEmpty(set.Beatmaps.Select(b =>
                exp.ArtistUnicodePrefer
                    ? (!string.IsNullOrWhiteSpace(b.ArtistUnicode) ? b.ArtistUnicode : b.Artist)
                    : (!string.IsNullOrWhiteSpace(b.Artist) ? b.Artist : b.ArtistUnicode)));
            if (artists.Count > 0)
            {
                parts.Add(SanitizeSingleLine(string.Join("、", artists)));
            }
        }

        if (exp.ShowCreator)
        {
            var creators = DistinctNonEmpty(set.Beatmaps.Select(b => b.Creator));
            if (creators.Count > 0)
            {
                parts.Add(SanitizeSingleLine(string.Join("、", creators)));
            }
        }

        if (exp.ShowSource)
        {
            var sources = DistinctNonEmpty(set.Beatmaps.Select(b => b.Source));
            if (sources.Count > 0)
            {
                parts.Add(SanitizeSingleLine(string.Join("、", sources)));
            }
        }

        if (exp.ShowStatus)
        {
            parts.Add(ColorAndTextFormatter.GetStatusDisplayName(set.Status));
        }

        if (exp.ShowStarRating && set.Beatmaps.Count > 0)
        {
            string formattedStars = ColorAndTextFormatter.FormatBalancedStarRatings(
                set.Beatmaps.Select(b => b.StarRating),
                exp.StarRatingMaxChars);
            if (!string.IsNullOrEmpty(formattedStars))
            {
                parts.Add(formattedStars);
            }
        }

        return parts.Count > 0 ? string.Join(@"\n", parts) : null;
    }

    // ========================================================================
    // 2. 難易度順カテゴリー生成
    // ========================================================================

    private static void GenerateDifficultyCategory(
        DifficultyCategoryConfig cat,
        RealmLibraryData library,
        string outputPath,
        GenerationSummary summary)
    {
        string categoryDir = Path.Combine(outputPath, "osuTaiko_Difficulty");
        Directory.CreateDirectory(categoryDir);

        var grouped = library.AllBeatmaps
            .GroupBy(b => Math.Max(0, (int)Math.Floor(b.StarRating)))
            .ToList();

        bool desc = string.Equals(cat.Order.BoxSort, "difficulty_desc", StringComparison.OrdinalIgnoreCase);
        var orderedBands = desc
            ? grouped.OrderByDescending(g => g.Key).ToList()
            : grouped.OrderBy(g => g.Key).ToList();

        var boxTitles = new List<string>();
        var activeSubDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in orderedBands)
        {
            int band = group.Key;
            string subDirName = string.Create(CultureInfo.InvariantCulture, $"Star_{band:D2}");
            string boxDir = Path.Combine(categoryDir, subDirName);
            Directory.CreateDirectory(boxDir);
            activeSubDirs.Add(subDirName);

            string boxTitle = string.Create(CultureInfo.InvariantCulture, $"★{band}.00～★{band}.99");
            string explanation = string.Create(CultureInfo.InvariantCulture, $"★{band}.00～★{band}.99の曲をあつめたよ！");
            boxTitles.Add(boxTitle);

            double baseStar = band;
            string? boxColor = (cat.BoxStyle.BoxColorMode ?? "difficulty_color").ToLowerInvariant() switch
            {
                "difficulty_color" => ColorAndTextFormatter.GetStarRatingBoxColorHex(baseStar),
                "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(cat.BoxStyle.BoxColorCustom, "#FF87C6"),
                _ => null
            };

            string boxDefContent = BuildStandardBoxDefContent(
                boxDir,
                boxTitle,
                explanation,
                boxColor,
                cat.BoxStyle,
                starForOsuForeColor: baseStar);

            WriteFileIfChanged(Path.Combine(boxDir, "box.def"), boxDefContent, summary);

            var sortedSongs = SortEngine.SortBeatmaps(group, cat.Order.SongSort);
            WriteFileIfChanged(Path.Combine(boxDir, "order.def"), BuildSongOrderDefContent(boxDir, sortedSongs), summary);
            summary.BoxesGenerated++;
        }

        GenerateCustomFoldersIntoCategory(
            categoryDir,
            cat.CustomFolders,
            library.AllBeatmaps,
            boxTitles,
            activeSubDirs,
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "category.def"),
            BuildCategoryDefContent(GetDisplayName(cat.CategoryName, "osu!(難易度順)")),
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "order.def"),
            BuildBoxOrderDefContent(boxTitles),
            summary);

        CleanupStaleDedicatedSubfolders(categoryDir, activeSubDirs, summary);
        summary.CategoriesGenerated++;
    }

    // ========================================================================
    // 3. ステータス別カテゴリー生成
    // ========================================================================

    private static void GenerateStatusCategory(
        StatusCategoryConfig cat,
        RealmLibraryData library,
        string outputPath,
        GenerationSummary summary)
    {
        string categoryDir = Path.Combine(outputPath, "osuTaiko_Status");
        Directory.CreateDirectory(categoryDir);

        var byBucket = library.AllBeatmaps
            .GroupBy(b => ColorAndTextFormatter.GetStatusCategoryBucketName(b.Status))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var boxTitles = new List<string>();
        var activeSubDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string bucketName in FixedStatusBuckets)
        {
            if (!byBucket.TryGetValue(bucketName, out var songs) || songs.Count == 0)
            {
                continue;
            }

            string subDirName = $"Status_{bucketName}";
            string boxDir = Path.Combine(categoryDir, subDirName);
            Directory.CreateDirectory(boxDir);
            activeSubDirs.Add(subDirName);

            string boxTitle = bucketName;
            string explanation = $"osu!taikoの{bucketName}の曲をあつめたよ！";
            boxTitles.Add(boxTitle);

            int repStatus = BucketNameToStatusCode(bucketName);
            string? boxColor = (cat.BoxStyle.BoxColorMode ?? "status").ToLowerInvariant() switch
            {
                "status" or "ranked_status" => ColorAndTextFormatter.GetStatusBoxColorHex(repStatus),
                "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(cat.BoxStyle.BoxColorCustom, "#FF87C6"),
                _ => null
            };

            string boxDefContent = BuildStandardBoxDefContent(
                boxDir,
                boxTitle,
                explanation,
                boxColor,
                cat.BoxStyle,
                starForOsuForeColor: null);

            WriteFileIfChanged(Path.Combine(boxDir, "box.def"), boxDefContent, summary);

            var sortedSongs = SortEngine.SortBeatmaps(songs, cat.Order.SongSort);
            WriteFileIfChanged(Path.Combine(boxDir, "order.def"), BuildSongOrderDefContent(boxDir, sortedSongs), summary);
            summary.BoxesGenerated++;
        }

        GenerateCustomFoldersIntoCategory(
            categoryDir,
            cat.CustomFolders,
            library.AllBeatmaps,
            boxTitles,
            activeSubDirs,
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "category.def"),
            BuildCategoryDefContent(GetDisplayName(cat.CategoryName, "osu!(ステータス別)")),
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "order.def"),
            BuildBoxOrderDefContent(boxTitles),
            summary);

        CleanupStaleDedicatedSubfolders(categoryDir, activeSubDirs, summary);
        summary.CategoriesGenerated++;
    }

    private static int BucketNameToStatusCode(string bucket) => bucket switch
    {
        "Ranked" => 1,
        "Qualified" => 3,
        "Loved" => 4,
        "Pending" => 0,
        "WIP" => -1,
        "Graveyard" => -2,
        _ => -4
    };

    // ========================================================================
    // 4. コレクションカテゴリー生成
    // ========================================================================

    private static void GenerateCollectionCategory(
        CollectionCategoryConfig cat,
        RealmLibraryData library,
        string outputPath,
        GenerationSummary summary)
    {
        string categoryDir = Path.Combine(outputPath, "osuTaiko_Collection");
        Directory.CreateDirectory(categoryDir);

        var sortedCollections = SortEngine.SortCollections(library.Collections, cat.Order.BoxSort);
        var boxTitles = new List<string>();
        var activeSubDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < sortedCollections.Count; i++)
        {
            var col = sortedCollections[i];
            string subDirName = string.Create(CultureInfo.InvariantCulture, $"Col_{i + 1:D2}");
            string boxDir = Path.Combine(categoryDir, subDirName);
            Directory.CreateDirectory(boxDir);
            activeSubDirs.Add(subDirName);

            string boxTitle = col.Name;
            string explanation = $"osu!taikoの{col.Name}の曲をあつめたよ！";
            boxTitles.Add(boxTitle);

            string? boxColor = (cat.BoxStyle.BoxColorMode ?? "custom").ToLowerInvariant() switch
            {
                "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(cat.BoxStyle.BoxColorCustom, "#FF87C6"),
                _ => null
            };

            string boxDefContent = BuildStandardBoxDefContent(
                boxDir,
                boxTitle,
                explanation,
                boxColor,
                cat.BoxStyle,
                starForOsuForeColor: null);

            WriteFileIfChanged(Path.Combine(boxDir, "box.def"), boxDefContent, summary);

            var sortedSongs = SortEngine.SortBeatmaps(col.Beatmaps, cat.Order.SongSort);
            WriteFileIfChanged(Path.Combine(boxDir, "order.def"), BuildSongOrderDefContent(boxDir, sortedSongs), summary);
            summary.BoxesGenerated++;
        }

        GenerateCustomFoldersIntoCategory(
            categoryDir,
            cat.CustomFolders,
            library.AllBeatmaps,
            boxTitles,
            activeSubDirs,
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "category.def"),
            BuildCategoryDefContent(GetDisplayName(cat.CategoryName, "osu!(コレクション)")),
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "order.def"),
            BuildBoxOrderDefContent(boxTitles),
            summary);

        CleanupStaleDedicatedSubfolders(categoryDir, activeSubDirs, summary);
        summary.CategoriesGenerated++;
    }

    // ========================================================================
    // 5. カスタムカテゴリー生成
    // ========================================================================

    private static void GenerateCustomCategory(
        CustomCategoryConfig cat,
        RealmLibraryData library,
        string outputPath,
        GenerationSummary summary)
    {
        string categoryDir = Path.Combine(outputPath, "osuTaiko_Custom");
        Directory.CreateDirectory(categoryDir);

        var boxTitles = new List<string>();
        var activeSubDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        GenerateCustomFoldersIntoCategory(
            categoryDir,
            cat.CustomFolders,
            library.AllBeatmaps,
            boxTitles,
            activeSubDirs,
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "category.def"),
            BuildCategoryDefContent(GetDisplayName(cat.CategoryName, "osu!(カスタム)")),
            summary);

        WriteFileIfChanged(
            Path.Combine(categoryDir, "order.def"),
            BuildBoxOrderDefContent(boxTitles),
            summary);

        CleanupStaleDedicatedSubfolders(categoryDir, activeSubDirs, summary);
        summary.CategoriesGenerated++;
    }

    // ========================================================================
    // カスタムフォルダー共通生成
    // ========================================================================

    private static void GenerateCustomFoldersIntoCategory(
        string categoryDir,
        List<CustomFolderConfig> customFolders,
        List<TaikoBeatmapInfo> allBeatmaps,
        List<string> boxTitles,
        HashSet<string> activeSubDirs,
        GenerationSummary summary)
    {
        for (int i = 0; i < customFolders.Count; i++)
        {
            var folder = customFolders[i];
            string subDirName = string.Create(CultureInfo.InvariantCulture, $"Custom_{i + 1:D2}");
            string boxDir = Path.Combine(categoryDir, subDirName);
            Directory.CreateDirectory(boxDir);
            activeSubDirs.Add(subDirName);

            string boxTitle = string.IsNullOrWhiteSpace(folder.Title) ? subDirName : folder.Title;
            boxTitles.Add(boxTitle);

            string boxDefContent = BuildCustomFolderBoxDefContent(boxDir, boxTitle, folder);
            WriteFileIfChanged(Path.Combine(boxDir, "box.def"), boxDefContent, summary);

            var filtered = QueryFilterEngine.FilterBeatmaps(allBeatmaps, folder);
            var sortedSongs = SortEngine.SortBeatmaps(filtered, folder.SongSort);
            WriteFileIfChanged(Path.Combine(boxDir, "order.def"), BuildSongOrderDefContent(boxDir, sortedSongs), summary);

            summary.BoxesGenerated++;
        }
    }

    private static string BuildCustomFolderBoxDefContent(
        string boxDir,
        string boxTitle,
        CustomFolderConfig folder)
    {
        var lines = new List<string>
        {
            $"#TITLE:{SanitizeSingleLine(boxTitle)}"
        };

        if (!string.IsNullOrEmpty(folder.Genre))
        {
            lines.Add($"#GENRE:{SanitizeSingleLine(folder.Genre)}");
        }

        if (!string.IsNullOrEmpty(folder.Explanation))
        {
            string normalizedExp = folder.Explanation
                .Replace("\r\n", @"\n")
                .Replace("\n", @"\n")
                .Replace("\r", @"\n");
            lines.Add($"#EXPLANATION:{normalizedExp}");
        }

        // #BOXCOLOR: 難易度の平均値の色（最低・最高の両方が入力されている場合） / カスタム / なし
        double? avgStar = (folder.MinStar.HasValue && folder.MaxStar.HasValue)
            ? (folder.MinStar.Value + folder.MaxStar.Value) / 2.0
            : null;

        bool isAvgDiffMode = string.Equals(folder.BoxColorMode, "average_difficulty", StringComparison.OrdinalIgnoreCase);
        string? boxColor = (folder.BoxColorMode ?? "custom").ToLowerInvariant() switch
        {
            "average_difficulty" when avgStar.HasValue => ColorAndTextFormatter.GetStarRatingBoxColorHex(avgStar.Value),
            "average_difficulty" => ColorAndTextFormatter.NormalizeHexOrFallback(folder.BoxColorCustom, "#FF87C6"),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(folder.BoxColorCustom, "#FF87C6"),
            _ => null // none
        };

        var tempStyle = new BoxStyleBaseConfig
        {
            ForeColorMode = folder.ForeColorMode,
            ForeColorCustom = folder.ForeColorCustom,
            ForeColorOverlayPath = folder.ForeColorOverlayPath,
            BackColorMode = folder.BackColorMode,
            BackColorCustom = folder.BackColorCustom,
            BackColorOverlayPath = folder.BackColorOverlayPath,
            UseBarDecoration = folder.UseBarDecoration
        };

        AppendColorAndBarDirectives(
            lines,
            boxColor,
            tempStyle,
            starForOsuForeColor: isAvgDiffMode ? avgStar : null);

        AppendAssetDirective(lines, "#BOXFOCUSSOUND", folder.BoxFocusSound, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#BGIMAGE", folder.BgImage, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#BARIMAGE", folder.BarImage, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#BOXPOPIMAGE", folder.BoxPopImage, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#DIFFBGIMAGE", folder.DiffBgImage, boxDir, beatmapAssetPath: null);

        return string.Join("\r\n", lines) + "\r\n";
    }

    // ========================================================================
    // 共通フォーマット・差分書き込み・クリーンアップ
    // ========================================================================

    private static string BuildStandardBoxDefContent(
        string boxDir,
        string boxTitle,
        string explanation,
        string? boxColor,
        BoxStyleBaseConfig style,
        double? starForOsuForeColor)
    {
        var lines = new List<string>
        {
            $"#TITLE:{SanitizeSingleLine(boxTitle)}"
        };

        string? genre = (style.GenreMode ?? "none").ToLowerInvariant() switch
        {
            "title" => boxTitle,
            "custom" => string.IsNullOrWhiteSpace(style.GenreCustom) ? null : style.GenreCustom.Trim(),
            _ => null
        };
        if (!string.IsNullOrEmpty(genre))
        {
            lines.Add($"#GENRE:{SanitizeSingleLine(genre)}");
        }

        if (!string.IsNullOrEmpty(explanation))
        {
            lines.Add($"#EXPLANATION:{SanitizeSingleLine(explanation)}");
        }

        AppendColorAndBarDirectives(lines, boxColor, style, starForOsuForeColor);

        AppendAssetDirective(lines, "#BOXFOCUSSOUND", style.BoxFocusSound, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#BGIMAGE", style.BgImage, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#BARIMAGE", style.BarImage, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#BOXPOPIMAGE", style.BoxPopImage, boxDir, beatmapAssetPath: null);
        AppendAssetDirective(lines, "#DIFFBGIMAGE", style.DiffBgImage, boxDir, beatmapAssetPath: null);

        return string.Join("\r\n", lines) + "\r\n";
    }

    private static void AppendColorAndBarDirectives(
        List<string> lines,
        string? resolvedBoxColor,
        BoxStyleBaseConfig style,
        double? starForOsuForeColor)
    {
        if (!string.IsNullOrEmpty(resolvedBoxColor))
        {
            lines.Add($"#BOXCOLOR:{resolvedBoxColor}");
        }

        string foreMode = (style.ForeColorMode ?? "auto").ToLowerInvariant();
        string? foreColor = foreMode switch
        {
            "auto" => ColorAndTextFormatter.ComputeAutoForeColorHex(resolvedBoxColor),
            "osu" when starForOsuForeColor.HasValue => ColorAndTextFormatter.GetOsuStarForeColorHex(starForOsuForeColor.Value),
            "osu" => ColorAndTextFormatter.ComputeAutoForeColorHex(resolvedBoxColor),
            "box_color" => ColorAndTextFormatter.ComputeSameAsBoxColorHex(resolvedBoxColor, "#FFFFFF"),
            "borderless" or "overlay_tint" or "frameless" => ColorAndTextFormatter.ComputeBorderlessColorHex(resolvedBoxColor, style.ForeColorOverlayPath, "#FFFFFF"),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(style.ForeColorCustom, "#FFFFFF"),
            _ => null // none
        };
        if (!string.IsNullOrEmpty(foreColor))
        {
            lines.Add($"#FORECOLOR:{foreColor}");
        }

        string backMode = (style.BackColorMode ?? "auto").ToLowerInvariant();
        string? backColor = backMode switch
        {
            "auto" => ColorAndTextFormatter.ComputeAutoBackColorHex(resolvedBoxColor),
            "box_color" => ColorAndTextFormatter.ComputeSameAsBoxColorHex(resolvedBoxColor, "#620616"),
            "borderless" or "frameless" or "overlay_tint" => ColorAndTextFormatter.ComputeBorderlessColorHex(resolvedBoxColor, style.BackColorOverlayPath, "#620616"),
            "custom" => ColorAndTextFormatter.NormalizeHexOrFallback(style.BackColorCustom, "#000000"),
            _ => null // none
        };
        if (!string.IsNullOrEmpty(backColor))
        {
            lines.Add($"#BACKCOLOR:{backColor}");
        }

        lines.Add($"#USEBARDECORATION:{(style.UseBarDecoration ? "true" : "false")}");
    }

    private static void AppendAssetDirective(
        List<string> lines,
        string directiveName,
        AssetRefConfig? asset,
        string boxDir,
        string? beatmapAssetPath)
    {
        if (asset == null) return;

        string mode = (asset.Mode ?? "none").ToLowerInvariant();
        string? targetAbsPath = mode switch
        {
            "beatmap" => beatmapAssetPath,
            "absolute_path" when !string.IsNullOrWhiteSpace(asset.Path) && Path.IsPathRooted(asset.Path.Trim())
                => Path.GetFullPath(asset.Path.Trim()),
            _ => null
        };

        if (string.IsNullOrWhiteSpace(targetAbsPath))
        {
            return;
        }

        string relPath = ToForwardSlashRelativePath(boxDir, targetAbsPath);
        lines.Add($"{directiveName}:{relPath}");
    }

    private static string BuildCategoryDefContent(string categoryName) =>
        $"#TITLE:{SanitizeSingleLine(categoryName)}\r\n";

    private static string BuildBoxOrderDefContent(List<string> boxTitles)
    {
        if (boxTitles.Count == 0) return "";
        var blocks = boxTitles.Select(t => $"[BoxInfo]\r\nTITLE:{SanitizeSingleLine(t)}");
        return string.Join("\r\n\r\n", blocks) + "\r\n";
    }

    private static string BuildSongOrderDefContent(string boxDir, List<TaikoBeatmapInfo> songs)
    {
        if (songs.Count == 0) return "";
        var blocks = songs.Select(s => $"[SongInfo]\r\nPATH:{ToForwardSlashRelativePath(boxDir, s.FullOsuPath)}");
        return string.Join("\r\n\r\n", blocks) + "\r\n";
    }

    private static string ToForwardSlashRelativePath(string fromDir, string toFullPath)
    {
        string rel = Path.GetRelativePath(fromDir, toFullPath);
        return rel.Replace('\\', '/');
    }

    private static void WriteFileIfChanged(string filePath, string content, GenerationSummary summary)
    {
        if (File.Exists(filePath))
        {
            try
            {
                string existing = File.ReadAllText(filePath, Encoding.UTF8);
                if (string.Equals(existing, content, StringComparison.Ordinal))
                {
                    summary.FilesUnchanged++;
                    return;
                }
            }
            catch
            {
                // 読み取り失敗時は上書きを試行
            }
        }

        File.WriteAllText(filePath, content, Utf8NoBom);
        summary.FilesWritten++;
    }

    private static void CleanupStaleDedicatedSubfolders(
        string categoryDir,
        HashSet<string> activeSubDirs,
        GenerationSummary summary)
    {
        if (!Directory.Exists(categoryDir)) return;

        foreach (string subDir in Directory.GetDirectories(categoryDir))
        {
            string name = Path.GetFileName(subDir);
            if (!activeSubDirs.Contains(name))
            {
                try
                {
                    Directory.Delete(subDir, recursive: true);
                    summary.StaleItemsRemoved++;
                }
                catch { }
            }
        }
    }

    private static void CleanupStaleInPlaceTitleSubfolders(
        string osuTaikoPath,
        HashSet<string> activeSubDirs,
        GenerationSummary summary)
    {
        if (!Directory.Exists(osuTaikoPath)) return;

        foreach (string subDir in Directory.GetDirectories(osuTaikoPath))
        {
            string name = Path.GetFileName(subDir);
            if (activeSubDirs.Contains(name))
            {
                continue;
            }

            // Custom_XX フォルダーで .def のみを含む場合は削除
            if (CustomFolderDirRegex.IsMatch(name) && ContainsOnlyDefFiles(subDir))
            {
                try
                {
                    Directory.Delete(subDir, recursive: true);
                    summary.StaleItemsRemoved++;
                }
                catch { }
            }
        }
    }

    private static bool HasInPlaceTitleArtifacts(string osuTaikoPath)
    {
        if (!Directory.Exists(osuTaikoPath)) return false;

        if (File.Exists(Path.Combine(osuTaikoPath, "category.def"))
            || File.Exists(Path.Combine(osuTaikoPath, "order.def")))
        {
            return true;
        }

        foreach (string subDir in Directory.GetDirectories(osuTaikoPath))
        {
            string name = Path.GetFileName(subDir);
            if (CustomFolderDirRegex.IsMatch(name) && ContainsOnlyDefFiles(subDir))
            {
                return true;
            }
            if (File.Exists(Path.Combine(subDir, "box.def"))
                || File.Exists(Path.Combine(subDir, "order.def")))
            {
                return true;
            }
        }

        return false;
    }

    private static void CleanupInPlaceTitleArtifacts(string osuTaikoPath)
    {
        if (!Directory.Exists(osuTaikoPath)) return;

        SafeDeleteFile(Path.Combine(osuTaikoPath, "category.def"));
        SafeDeleteFile(Path.Combine(osuTaikoPath, "order.def"));

        foreach (string subDir in Directory.GetDirectories(osuTaikoPath))
        {
            string name = Path.GetFileName(subDir);
            if (CustomFolderDirRegex.IsMatch(name) && ContainsOnlyDefFiles(subDir))
            {
                try { Directory.Delete(subDir, recursive: true); } catch { }
                continue;
            }

            SafeDeleteFile(Path.Combine(subDir, "box.def"));
            SafeDeleteFile(Path.Combine(subDir, "order.def"));
        }
    }

    private static bool ContainsOnlyDefFiles(string dirPath)
    {
        try
        {
            if (Directory.GetDirectories(dirPath).Length > 0) return false;
            foreach (string file in Directory.GetFiles(dirPath))
            {
                var info = new FileInfo(file);
                if (info.LinkTarget != null) return false;
                if (!file.EndsWith(".def", StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void SafeDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var info = new FileInfo(path);
                if (info.LinkTarget == null)
                {
                    File.Delete(path);
                }
            }
        }
        catch { }
    }

    private static List<string> DistinctNonEmpty(IEnumerable<string?> items)
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in items)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string trimmed = raw.Trim();
            if (seen.Add(trimmed))
            {
                list.Add(trimmed);
            }
        }
        return list;
    }

    private static string SanitizeSingleLine(string text) =>
        text.Replace("\r", " ").Replace("\n", " ").Trim();

    private static string GetDisplayName(string? configured, string fallback) =>
        string.IsNullOrWhiteSpace(configured) ? fallback : configured.Trim();
}
