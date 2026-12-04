using System.Text;
using System.Text.RegularExpressions;
using BeatmapRespacer.Config;
using BeatmapRespacer.Data;

namespace BeatmapRespacer.Logic;

public sealed class BoxPlan
{
    public string FolderName { get; init; } = "";
    public string Title { get; init; } = "";
    public string BoxDef { get; init; } = "";
    public List<BeatmapRecord> Songs { get; init; } = new();
    public bool IsCustom { get; init; }
}

public sealed class CategoryPlan
{
    public string Key { get; init; } = "";
    public string CategoryName { get; init; } = "";
    public string Dir { get; init; } = "";
    /// <summary>osuTaiko フォルダー内に直接生成するか(タイトル順のみ)</summary>
    public bool InOsuTaiko { get; init; }
    public List<BoxPlan> Boxes { get; init; } = new();
}

public sealed class DeleteTarget
{
    public string DisplayName { get; init; } = "";
    public string Path { get; init; } = "";
    /// <summary>osuTaiko フォルダー内に生成されたタイトル順の定義ファイル群</summary>
    public bool IsOsuTaikoResident { get; init; }
}

public sealed class WriteStats
{
    public int Written { get; set; }
    public int Unchanged { get; set; }
    public int Removed { get; set; }
}

/// <summary>各カテゴリーの category.def / box.def / order.def を組み立て、差分のみ書き出す。</summary>
public sealed class DefGenerator
{
    public const string FolderTitle = "osuTaiko_Title";
    public const string FolderDifficulty = "osuTaiko_Difficulty";
    public const string FolderStatus = "osuTaiko_Status";
    public const string FolderCollection = "osuTaiko_Collection";
    public const string FolderCustom = "osuTaiko_Custom";

    private static readonly Regex CustomDirName = new(@"^Custom_\d+$", RegexOptions.Compiled);
    private static readonly UTF8Encoding Utf8 = new(false);

    private readonly AppConfig _cfg;
    private readonly ResolvedPaths _paths;
    private readonly Library _lib;
    private readonly Action<string> _log;
    private readonly HashSet<string> _warned = new();

    public DefGenerator(AppConfig cfg, ResolvedPaths paths, Library lib, Action<string> log)
    {
        _cfg = cfg;
        _paths = paths;
        _lib = lib;
        _log = log;
    }

    private string TitleDir => _paths.UseOsuTaikoForTitle
        ? _paths.OsuTaikoPath
        : System.IO.Path.Combine(_paths.OutputRoot, FolderTitle);

    // ==================================================================
    // プラン生成
    // ==================================================================

    public List<CategoryPlan> BuildPlans()
    {
        var plans = new List<CategoryPlan>();
        var c = _cfg.Categories;
        if (c.Title.Enabled) AddPlan(plans, BuildTitle());
        if (c.Difficulty.Enabled) AddPlan(plans, BuildDifficulty());
        if (c.Status.Enabled) AddPlan(plans, BuildStatus());
        if (c.Collection.Enabled) AddPlan(plans, BuildCollection());
        if (c.Custom.Enabled) AddPlan(plans, BuildCustomCategory());
        return plans;
    }

    private void AddPlan(List<CategoryPlan> plans, CategoryPlan? plan)
    {
        if (plan == null || plan.Boxes.Count == 0)
        {
            return;
        }
        plans.Add(plan);
    }

    // ---- タイトル順 ----

    private CategoryPlan? BuildTitle()
    {
        var cfg = _cfg.Categories.Title;
        var st = cfg.BoxStyle;
        var dir = TitleDir;
        var items = new List<(BoxPlan Box, BeatmapRecord Rep)>();

        foreach (var set in _lib.Sets)
        {
            var songs = SortEngine.SortSongs(set.Beatmaps, cfg.Order.SongSort);
            var rep = Representative(set.Beatmaps);
            var boxDir = System.IO.Path.Combine(dir, set.FolderName);
            var title = ColorAndTextFormatter.SanitizeLine(TitleOf(rep, st.TitleMode ?? "unicode_prefer"));
            if (title.Length == 0) title = set.FolderName;

            var f = new BoxFields { Title = title };
            f.Genre = ResolveGenre(st.GenreMode, st.GenreCustom, st.GenreSourceFallbackToTitle ?? false, title, set.Beatmaps, true);
            f.Explanation = TitleExplanation(set.Beatmaps, rep, st.Explanation ?? new ExplanationConfig());

            string? autoBox = null;
            var mode = st.BoxColorMode.ToLowerInvariant();
            if (mode == "ranked_status" || mode == "status")
                autoBox = StatusInfo.Color(SetStatusGroup(set.Beatmaps));
            ApplyColors(f, st, autoBox, null);
            ApplyAssets(f, st, boxDir, set, rep, allowBeatmap: true);

            items.Add((new BoxPlan
            {
                FolderName = set.FolderName,
                Title = title,
                BoxDef = BuildBoxDef(f),
                Songs = songs,
            }, rep));
        }

        var sorted = SortEngine.SortByRepresentative(items, x => x.Rep, cfg.Order.BoxSort ?? "gojuon_asc");
        var boxes = sorted.Select(x => x.Box).ToList();
        boxes.AddRange(BuildCustomBoxes(cfg.CustomFolders, dir));

        return new CategoryPlan
        {
            Key = "title",
            CategoryName = cfg.CategoryName,
            Dir = dir,
            InOsuTaiko = _paths.UseOsuTaikoForTitle,
            Boxes = boxes,
        };
    }

    // ---- 難易度順 ----

    private CategoryPlan? BuildDifficulty()
    {
        var cfg = _cfg.Categories.Difficulty;
        var st = cfg.BoxStyle;
        var dir = System.IO.Path.Combine(_paths.OutputRoot, FolderDifficulty);
        bool desc = (cfg.Order.BoxSort ?? "difficulty_asc").EndsWith("_desc", StringComparison.OrdinalIgnoreCase);

        var groups = _lib.All
            .GroupBy(b => Math.Max(0, (int)Math.Floor(b.StarRating)))
            .OrderBy(g => g.Key)
            .ToList();
        if (desc) groups.Reverse();

        var boxes = new List<BoxPlan>();
        foreach (var g in groups)
        {
            int band = g.Key;
            var title = $"★{band}.00～★{band}.99";
            var f = new BoxFields { Title = title };
            f.Genre = ResolveGenre(st.GenreMode, st.GenreCustom, false, title, g, false);
            f.Explanation = $"{title}の曲をあつめたよ！";

            string? autoBox = null;
            var mode = st.BoxColorMode.ToLowerInvariant();
            if (mode == "difficulty_color") autoBox = ColorAndTextFormatter.DifficultyColor(band);
            ApplyColors(f, st, autoBox, ColorAndTextFormatter.DifficultyForeColor(band));
            var boxDir = System.IO.Path.Combine(dir, $"Star_{band:00}");
            ApplyAssets(f, st, boxDir, null, null, allowBeatmap: false);

            boxes.Add(new BoxPlan
            {
                FolderName = $"Star_{band:00}",
                Title = title,
                BoxDef = BuildBoxDef(f),
                Songs = SortEngine.SortSongs(g, cfg.Order.SongSort),
            });
        }
        boxes.AddRange(BuildCustomBoxes(cfg.CustomFolders, dir));

        return new CategoryPlan { Key = "difficulty", CategoryName = cfg.CategoryName, Dir = dir, Boxes = boxes };
    }

    // ---- ステータス別 ----

    private CategoryPlan? BuildStatus()
    {
        var cfg = _cfg.Categories.Status;
        var st = cfg.BoxStyle;
        var dir = System.IO.Path.Combine(_paths.OutputRoot, FolderStatus);

        var boxes = new List<BoxPlan>();
        foreach (var group in StatusInfo.GroupOrder)
        {
            var songs = _lib.All.Where(b => b.StatusGroup == group).ToList();
            if (songs.Count == 0) continue;

            var f = new BoxFields { Title = group };
            f.Genre = ResolveGenre(st.GenreMode, st.GenreCustom, false, group, songs, false);
            f.Explanation = $"osu!taikoの{group}の曲をあつめたよ！";

            string? autoBox = null;
            var mode = st.BoxColorMode.ToLowerInvariant();
            if (mode == "status" || mode == "ranked_status") autoBox = StatusInfo.Color(group);
            ApplyColors(f, st, autoBox, null);
            var folder = $"Status_{group}";
            ApplyAssets(f, st, System.IO.Path.Combine(dir, folder), null, null, allowBeatmap: false);

            boxes.Add(new BoxPlan
            {
                FolderName = folder,
                Title = group,
                BoxDef = BuildBoxDef(f),
                Songs = SortEngine.SortSongs(songs, cfg.Order.SongSort),
            });
        }
        boxes.AddRange(BuildCustomBoxes(cfg.CustomFolders, dir));

        return new CategoryPlan { Key = "status", CategoryName = cfg.CategoryName, Dir = dir, Boxes = boxes };
    }

    // ---- コレクション ----

    private CategoryPlan? BuildCollection()
    {
        var cfg = _cfg.Categories.Collection;
        var st = cfg.BoxStyle;
        var dir = System.IO.Path.Combine(_paths.OutputRoot, FolderCollection);

        var items = new List<BoxPlan>();
        for (int i = 0; i < _lib.Collections.Count; i++)
        {
            var col = _lib.Collections[i];
            var songs = new List<BeatmapRecord>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var md5 in col.Md5Hashes)
            {
                if (_lib.ByMd5.TryGetValue(md5, out var bm) && seen.Add(md5)) songs.Add(bm);
            }
            if (songs.Count == 0) continue;

            var folder = $"Col_{i + 1:00}";
            var title = ColorAndTextFormatter.SanitizeLine(col.Name);
            if (title.Length == 0) title = folder;

            var f = new BoxFields { Title = title };
            f.Genre = ResolveGenre(st.GenreMode, st.GenreCustom, false, title, songs, false);
            f.Explanation = $"osu!taikoの{title}の曲をあつめたよ！";
            ApplyColors(f, st, null, null);
            ApplyAssets(f, st, System.IO.Path.Combine(dir, folder), null, null, allowBeatmap: false);

            items.Add(new BoxPlan
            {
                FolderName = folder,
                Title = title,
                BoxDef = BuildBoxDef(f),
                Songs = SortEngine.SortCollectionSongs(songs, cfg.Order.SongSort),
            });
        }

        var key = cfg.Order.BoxSort ?? "collection_order";
        List<BoxPlan> boxes =
            key.StartsWith("gojuon", StringComparison.OrdinalIgnoreCase) || key.StartsWith("romaji", StringComparison.OrdinalIgnoreCase)
                ? SortEngine.SortByName(items, b => b.Title, key)
                : items;

        boxes = new List<BoxPlan>(boxes);
        boxes.AddRange(BuildCustomBoxes(cfg.CustomFolders, dir));
        return new CategoryPlan { Key = "collection", CategoryName = cfg.CategoryName, Dir = dir, Boxes = boxes };
    }

    // ---- カスタム ----

    private CategoryPlan? BuildCustomCategory()
    {
        var cfg = _cfg.Categories.Custom;
        var dir = System.IO.Path.Combine(_paths.OutputRoot, FolderCustom);
        var boxes = BuildCustomBoxes(cfg.CustomFolders, dir);
        return new CategoryPlan { Key = "custom", CategoryName = cfg.CategoryName, Dir = dir, Boxes = boxes };
    }

    // ---- カスタムフォルダー (全カテゴリー共通) ----

    private List<BoxPlan> BuildCustomBoxes(List<CustomFolderConfig> folders, string categoryDir)
    {
        var result = new List<BoxPlan>();
        for (int idx = 0; idx < folders.Count; idx++)
        {
            var cf = folders[idx];
            var folder = $"Custom_{idx + 1:00}";
            var title = ColorAndTextFormatter.SanitizeLine(cf.Title);
            if (title.Length == 0) title = folder;

            var q = QueryFilterEngine.Parse(cf.SearchQuery);
            foreach (var w in q.Warnings) _log($"警告: カスタムフォルダー「{title}」: {w}");

            IEnumerable<BeatmapRecord> src = _lib.All;
            if (!q.HasStarCondition)
            {
                if (cf.MinStar.HasValue) src = src.Where(b => b.StarRating >= cf.MinStar.Value - 1e-9);
                if (cf.MaxStar.HasValue) src = src.Where(b => b.StarRating <= cf.MaxStar.Value + 1e-9);
            }
            src = src.Where(q.Predicate);
            var songs = SortEngine.SortSongs(src, cf.SongSort);
            if (songs.Count == 0)
            {
                _log($"警告: カスタムフォルダー「{title}」に該当する譜面がないため出力しません。");
                continue;
            }

            var f = new BoxFields { Title = title };
            f.Genre = string.IsNullOrWhiteSpace(cf.Genre) ? null : ColorAndTextFormatter.SanitizeLine(cf.Genre);
            f.Explanation = string.IsNullOrWhiteSpace(cf.Explanation) ? null : ColorAndTextFormatter.SanitizeLine(cf.Explanation);

            string? autoBox = null;
            string? osuFore = null;
            if (cf.BoxColorMode.Equals("average_difficulty", StringComparison.OrdinalIgnoreCase))
            {
                if (cf.MinStar.HasValue && cf.MaxStar.HasValue)
                {
                    // フィルタが検索クエリで上書きされても、UI の最低/最高難易度の平均を使う
                    var avg = (cf.MinStar.Value + cf.MaxStar.Value) / 2.0;
                    autoBox = ColorAndTextFormatter.DifficultyColor(avg);
                    osuFore = ColorAndTextFormatter.DifficultyForeColor(avg);
                }
                else
                {
                    _log($"警告: カスタムフォルダー「{title}」は最低/最高難易度が揃っていないため「難易度の平均値の色」を使えません(#BOXCOLOR 非出力)。");
                }
            }
            ApplyColors(f, cf, autoBox, osuFore);
            ApplyAssets(f, cf, System.IO.Path.Combine(categoryDir, folder), null, null, allowBeatmap: false);

            result.Add(new BoxPlan
            {
                FolderName = folder,
                Title = title,
                BoxDef = BuildBoxDef(f),
                Songs = songs,
                IsCustom = true,
            });
        }
        return result;
    }

    // ==================================================================
    // box.def フィールド解決
    // ==================================================================

    private sealed class BoxFields
    {
        public string Title = "";
        public string? Genre, Explanation, BoxColor, ForeColor, BackColor;
        public bool UseBarDecoration;
        public string? BoxFocusSound, BgImage, BarImage, BoxPopImage, DiffBgImage;
    }

    private static string BuildBoxDef(BoxFields f)
    {
        var sb = new StringBuilder();
        void Line(string key, string? v)
        {
            if (v == null) return;
            sb.Append('#').Append(key).Append(':').Append(ColorAndTextFormatter.SanitizeLine(v)).Append('\n');
        }
        Line("TITLE", f.Title);
        Line("GENRE", f.Genre);
        Line("EXPLANATION", f.Explanation);
        Line("BOXCOLOR", f.BoxColor);
        Line("FORECOLOR", f.ForeColor);
        Line("BACKCOLOR", f.BackColor);
        Line("USEBARDECORATION", f.UseBarDecoration ? "true" : "false");
        Line("BOXFOCUSSOUND", f.BoxFocusSound);
        Line("BGIMAGE", f.BgImage);
        Line("BARIMAGE", f.BarImage);
        Line("BOXPOPIMAGE", f.BoxPopImage);
        Line("DIFFBGIMAGE", f.DiffBgImage);
        return sb.ToString();
    }

    private static string Prefer(string? a, string? b) =>
        !string.IsNullOrWhiteSpace(a) ? a! : (b ?? "");

    private static string TitleOf(BeatmapRecord r, string mode) =>
        mode.Equals("romaji", StringComparison.OrdinalIgnoreCase)
            || mode.Equals("title", StringComparison.OrdinalIgnoreCase)
            || mode.Equals("roman", StringComparison.OrdinalIgnoreCase)
            ? Prefer(r.Title, r.TitleUnicode)
            : Prefer(r.TitleUnicode, r.Title);

    private BeatmapRecord Representative(IEnumerable<BeatmapRecord> list) =>
        list.OrderBy(b => Math.Abs(b.StarRating - _paths.TargetStar))
            .ThenBy(b => b.StarRating)
            .ThenBy(b => b.DifficultyName, StringComparer.Ordinal)
            .First();

    private static string SetStatusGroup(IEnumerable<BeatmapRecord> list)
    {
        var groups = list.Select(b => b.StatusGroup).ToHashSet();
        foreach (var g in StatusInfo.GroupOrder) if (groups.Contains(g)) return g;
        return "Unknown";
    }

    private static string? ResolveGenre(string mode, string custom, bool fallbackToTitle, string boxTitle,
        IEnumerable<BeatmapRecord> songs, bool allowSource)
    {
        switch (mode.ToLowerInvariant())
        {
            case "title":
                return boxTitle;
            case "custom":
                return string.IsNullOrWhiteSpace(custom) ? null : ColorAndTextFormatter.SanitizeLine(custom);
            case "source" when allowSource:
                var sources = songs.Select(b => b.Source?.Trim() ?? "")
                    .Where(s => s.Length > 0)
                    .Distinct(StringComparer.Ordinal)
                    .Select(ColorAndTextFormatter.SanitizeLine)
                    .ToList();
                if (sources.Count > 0) return string.Join("、", sources);
                return fallbackToTitle ? boxTitle : "osu!taiko";
            default:
                return null;
        }
    }

    private static string? TitleExplanation(List<BeatmapRecord> beatmaps, BeatmapRecord rep, ExplanationConfig e)
    {
        var lines = new List<string>();
        if (e.ShowArtist)
        {
            var artist = e.ArtistUnicodePrefer
                ? Prefer(rep.ArtistUnicode, rep.Artist)
                : Prefer(rep.Artist, rep.ArtistUnicode);
            if (!string.IsNullOrWhiteSpace(artist)) lines.Add(artist);
        }
        if (e.ShowCreator && !string.IsNullOrWhiteSpace(rep.Author)) lines.Add(rep.Author);
        if (e.ShowSource)
        {
            var src = beatmaps.Select(b => b.Source?.Trim() ?? "").Where(s => s.Length > 0).Distinct().ToList();
            if (src.Count > 0) lines.Add(string.Join("、", src));
        }
        if (e.ShowStatus)
        {
            var groups = beatmaps.Select(b => b.StatusGroup).ToHashSet();
            var ordered = StatusInfo.GroupOrder.Where(g => groups.Contains(g)).ToList();
            if (ordered.Count > 0) lines.Add(string.Join("、", ordered));
        }
        if (e.ShowStarRating)
            lines.AddRange(ColorAndTextFormatter.WrapStars(beatmaps.Select(b => b.StarRating), e.StarRatingMaxChars));

        if (lines.Count == 0) return null;
        // box.def では改行は「\n」(バックスラッシュ + n) の2文字で表す
        return string.Join("\\n", lines.Select(ColorAndTextFormatter.SanitizeLine));
    }

    private void ApplyColors(BoxFields f, StyleBase s, string? autoBox, string? osuFore)
    {
        string? box = s.BoxColorMode.ToLowerInvariant() switch
        {
            "none" => null,
            "custom" => CustomColor(s.BoxColorCustom, "#BOXCOLOR"),
            _ => autoBox,
        };
        f.BoxColor = box;

        f.ForeColor = s.ForeColorMode.ToLowerInvariant() switch
        {
            "none" => null,
            "custom" => CustomColor(s.ForeColorCustom, "#FORECOLOR"),
            "osu" => osuFore ?? ColorAndTextFormatter.AutoForeColor(box),
            "box_color" => ColorAndTextFormatter.SameAsBoxColor(box, "#FFFFFF"),
            "borderless" or "overlay_tint" or "frameless" => ResolveBorderlessColor(box, s.ForeColorOverlayPath, "#FFFFFF", "#FORECOLOR"),
            _ => ColorAndTextFormatter.AutoForeColor(box),
        };

        f.BackColor = s.BackColorMode.ToLowerInvariant() switch
        {
            "none" => null,
            "custom" => CustomColor(s.BackColorCustom, "#BACKCOLOR"),
            "box_color" => ColorAndTextFormatter.SameAsBoxColor(box, "#620616"),
            "borderless" or "frameless" or "overlay_tint" => ResolveBorderlessColor(box, s.BackColorOverlayPath, "#620616", "#BACKCOLOR"),
            _ => ColorAndTextFormatter.AutoBackColor(box),
        };

        f.UseBarDecoration = s.UseBarDecoration;
    }

    private string ResolveBorderlessColor(string? boxHex, string? overlayPath, string fallback, string what)
    {
        var result = ColorAndTextFormatter.BorderlessColor(boxHex, overlayPath, fallback, out bool usedOverlay);
        if (!usedOverlay)
            WarnOnce($"overlay:{what}:{overlayPath}", $"警告: {what} のオーバーレイ画像が読み込めないためベースカラーを使用します: {overlayPath}");
        return result;
    }

    private string? CustomColor(string text, string what)
    {
        var hex = ColorAndTextFormatter.NormalizeHex(text);
        if (hex == null) WarnOnce($"color:{what}:{text}", $"警告: {what} のカスタム色 '{text}' が不正なため出力しません。");
        return hex;
    }

    private void ApplyAssets(BoxFields f, StyleBase s, string boxDir, SetRecord? set, BeatmapRecord? rep, bool allowBeatmap)
    {
        f.BoxFocusSound = Asset(s.BoxFocusSound, "#BOXFOCUSSOUND", true, boxDir, set, rep, allowBeatmap);
        f.BgImage = Asset(s.BgImage, "#BGIMAGE", false, boxDir, set, rep, allowBeatmap);
        f.BarImage = Asset(s.BarImage, "#BARIMAGE", false, boxDir, set, rep, allowBeatmap);
        f.BoxPopImage = Asset(s.BoxPopImage, "#BOXPOPIMAGE", false, boxDir, set, rep, allowBeatmap);
        f.DiffBgImage = Asset(s.DiffBgImage, "#DIFFBGIMAGE", false, boxDir, set, rep, allowBeatmap);
    }

    private string? Asset(AssetConfig a, string what, bool isSound, string boxDir, SetRecord? set, BeatmapRecord? rep, bool allowBeatmap)
    {
        switch ((a.Mode ?? "none").ToLowerInvariant())
        {
            case "beatmap":
                if (!allowBeatmap || set == null || rep == null)
                {
                    WarnOnce("beatmapmode:" + what, $"警告: {what} の Beatmap モードはタイトル順のみ対応です(非出力にします)。");
                    return null;
                }
                var file = isSound ? rep.AudioFile : rep.BackgroundFile;
                if (string.IsNullOrWhiteSpace(file)) return null;
                if (set.ManifestFiles != null && !set.ManifestFiles.Contains(file)) return null;
                return Rel(boxDir, System.IO.Path.Combine(set.FolderPath, file));

            case "absolute_path":
                var path = ConfigManager.CleanPath(a.Path);
                if (path.Length == 0) return null;
                if (!System.IO.Path.IsPathRooted(path))
                {
                    WarnOnce($"abs:{what}:{path}", $"警告: {what} は絶対パスで指定してください: {path}");
                    return null;
                }
                return Rel(boxDir, System.IO.Path.GetFullPath(path));

            default:
                return null;
        }
    }

    private static string Rel(string fromDir, string target) =>
        System.IO.Path.GetRelativePath(fromDir, target).Replace('\\', '/');

    private void WarnOnce(string key, string message)
    {
        if (_warned.Add(key)) _log(message);
    }

    // ==================================================================
    // 出力
    // ==================================================================

    public WriteStats Write(CategoryPlan plan)
    {
        var stats = new WriteStats();
        Directory.CreateDirectory(plan.Dir);

        Put(stats, System.IO.Path.Combine(plan.Dir, "category.def"),
            "#TITLE:" + ColorAndTextFormatter.SanitizeLine(plan.CategoryName) + "\n");

        var boxBlocks = plan.Boxes.Select(b => "[BoxInfo]\nTITLE:" + b.Title + "\n");
        Put(stats, System.IO.Path.Combine(plan.Dir, "order.def"), string.Join("\n", boxBlocks));

        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var box in plan.Boxes)
        {
            known.Add(box.FolderName);
            var boxDir = System.IO.Path.Combine(plan.Dir, box.FolderName);
            if (plan.InOsuTaiko && !box.IsCustom && !Directory.Exists(boxDir))
            {
                _log($"警告: osuTaiko 内にフォルダーがないためスキップ: {box.FolderName}");
                continue;
            }
            Directory.CreateDirectory(boxDir);
            Put(stats, System.IO.Path.Combine(boxDir, "box.def"), box.BoxDef);

            var songBlocks = box.Songs.Select(s => "[SongInfo]\nPATH:" + Rel(boxDir, s.OsuFullPath) + "\n");
            Put(stats, System.IO.Path.Combine(boxDir, "order.def"), string.Join("\n", songBlocks));
        }

        CleanupStale(plan, known, stats);
        return stats;
    }

    private void Put(WriteStats stats, string path, string content)
    {
        try
        {
            if (File.Exists(path))
            {
                var existing = File.ReadAllText(path, Utf8);
                if (existing == content) { stats.Unchanged++; return; }
            }
            File.WriteAllText(path, content, Utf8);
            stats.Written++;
        }
        catch (Exception ex)
        {
            _log($"エラー: 書き込みに失敗しました: {path} ({ex.Message})");
            throw;
        }
    }

    /// <summary>今回のプランに無くなったボックスフォルダー(定義ファイルのみのもの)を掃除する。</summary>
    private void CleanupStale(CategoryPlan plan, HashSet<string> known, WriteStats stats)
    {
        foreach (var d in Directory.EnumerateDirectories(plan.Dir))
        {
            var name = System.IO.Path.GetFileName(d);
            if (known.Contains(name)) continue;
            if (plan.InOsuTaiko && !CustomDirName.IsMatch(name)) continue; // osuTaiko 内の曲フォルダーには触れない
            if (!OnlyDefFiles(d)) continue;
            try
            {
                Directory.Delete(d, true);
                stats.Removed++;
            }
            catch (Exception ex)
            {
                _log($"警告: 不要フォルダーを削除できませんでした: {d} ({ex.Message})");
            }
        }
    }

    private static bool OnlyDefFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .All(f => f.EndsWith(".def", StringComparison.OrdinalIgnoreCase));

    // ==================================================================
    // 無効カテゴリーの削除
    // ==================================================================

    public List<DeleteTarget> FindDeleteTargets(List<CategoryPlan> activePlans)
    {
        var targets = new List<DeleteTarget>();
        var c = _cfg.Categories;

        void Check(string key, string display, string folder)
        {
            var dir = System.IO.Path.Combine(_paths.OutputRoot, folder);
            if (activePlans.Any(p => p.Key == key && SamePath(p.Dir, dir))) return;
            if (Directory.Exists(dir) && File.Exists(System.IO.Path.Combine(dir, "category.def")))
                targets.Add(new DeleteTarget { DisplayName = display, Path = dir });
        }

        Check("title", c.Title.CategoryName, FolderTitle);
        Check("difficulty", c.Difficulty.CategoryName, FolderDifficulty);
        Check("status", c.Status.CategoryName, FolderStatus);
        Check("collection", c.Collection.CategoryName, FolderCollection);
        Check("custom", c.Custom.CategoryName, FolderCustom);

        // osuTaiko フォルダー内に残っているタイトル順の定義
        bool titleResidentActive = activePlans.Any(p => p.Key == "title" && p.InOsuTaiko);
        if (!titleResidentActive
            && File.Exists(System.IO.Path.Combine(_paths.OsuTaikoPath, "category.def")))
        {
            targets.Add(new DeleteTarget
            {
                DisplayName = c.Title.CategoryName + " (osuTaiko フォルダー内)",
                Path = _paths.OsuTaikoPath,
                IsOsuTaikoResident = true,
            });
        }
        return targets;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(
            System.IO.Path.GetFullPath(a).TrimEnd('\\', '/'),
            System.IO.Path.GetFullPath(b).TrimEnd('\\', '/'),
            StringComparison.OrdinalIgnoreCase);

    public void Delete(DeleteTarget t)
    {
        try
        {
            if (t.IsOsuTaikoResident) DeleteResident(t.Path);
            else SafeDeleteDir(t.Path);
        }
        catch (Exception ex)
        {
            _log($"警告: 削除に失敗しました: {t.Path} ({ex.Message})");
        }
    }

    private void DeleteResident(string taikoDir)
    {
        TryDeleteFile(System.IO.Path.Combine(taikoDir, "category.def"));
        TryDeleteFile(System.IO.Path.Combine(taikoDir, "order.def"));
        foreach (var d in Directory.EnumerateDirectories(taikoDir))
        {
            var name = System.IO.Path.GetFileName(d);
            if (CustomDirName.IsMatch(name)) SafeDeleteDir(d);
            else
            {
                TryDeleteFile(System.IO.Path.Combine(d, "box.def"));
                TryDeleteFile(System.IO.Path.Combine(d, "order.def"));
            }
        }
        _log($"削除: osuTaiko フォルダー内のタイトル順定義ファイル ({taikoDir})");
    }

    private void SafeDeleteDir(string dir)
    {
        if (!Directory.Exists(dir)) return;
        if (OnlyDefFiles(dir))
        {
            Directory.Delete(dir, true);
            _log($"削除: {dir}");
            return;
        }
        // 定義ファイル以外が含まれる場合は .def のみ削除して空フォルダーを片付ける
        foreach (var f in Directory.EnumerateFiles(dir, "*.def", SearchOption.AllDirectories).ToList())
            TryDeleteFile(f);
        foreach (var d in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories)
                     .OrderByDescending(x => x.Length).ToList())
        {
            if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        }
        _log($"削除(定義ファイルのみ・その他のファイルは残しました): {dir}");
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { /* 無視 */ }
    }
}
