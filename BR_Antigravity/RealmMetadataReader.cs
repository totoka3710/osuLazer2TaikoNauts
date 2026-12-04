using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Realms;

namespace BeatmapRespacer;

public class RealmMetadataReader
{
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Regex InvalidFileChars = new(@"[\\/:*?""<>|\x00-\x1f]", RegexOptions.Compiled);

    private static readonly string[] AudioExtensions = { ".mp3", ".ogg", ".wav", ".flac", ".m4a" };
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".webp" };

    public RealmLibraryData ReadLibrary(string realmPath, string osuTaikoPath)
    {
        string fullRealmPath = Path.GetFullPath(realmPath);
        string fullOsuTaikoPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(osuTaikoPath));
        string manifestPath = Path.Combine(fullOsuTaikoPath, "manifest.json");

        if (!File.Exists(fullRealmPath))
        {
            throw new FileNotFoundException($"client.realm が見つかりません: {fullRealmPath}");
        }

        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException($"manifest.json が見つかりません: {manifestPath}");
        }

        string manifestJson = File.ReadAllText(manifestPath, Encoding.UTF8);
        var manifest = JsonSerializer.Deserialize<ManifestRoot>(manifestJson, ManifestJsonOptions)
                       ?? new ManifestRoot();

        string tempDir = Path.Combine(Path.GetTempPath(), "BeatmapRespacer_" + Guid.NewGuid().ToString("N"));
        string tempRealmPath = Path.Combine(tempDir, "client_copy.realm");

        try
        {
            Directory.CreateDirectory(tempDir);
            CopyFileReadShared(fullRealmPath, tempRealmPath);

            var realmConfig = new RealmConfiguration(tempRealmPath)
            {
                IsReadOnly = true,
                IsDynamic = true
            };

            using var realm = Realm.GetInstance(realmConfig);
            return ExtractDataFromRealm(realm, manifest, fullOsuTaikoPath);
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch
            {
                // 一時ファイル削除失敗は無視
            }
        }
    }

    private static void CopyFileReadShared(string sourcePath, string destPath)
    {
        using var srcStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var dstStream = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
        srcStream.CopyTo(dstStream);
    }

    private sealed class RawRealmBeatmap
    {
        public string BeatmapId { get; init; } = "";
        public int OnlineId { get; init; }
        public string SetId { get; init; } = "";
        public int SetOnlineId { get; init; }
        public int SetStatus { get; init; }
        public string Sha256Hash { get; init; } = "";
        public string Md5Hash { get; init; } = "";
        public string OnlineMd5Hash { get; init; } = "";
        public string Title { get; init; } = "";
        public string TitleUnicode { get; init; } = "";
        public string Artist { get; init; } = "";
        public string ArtistUnicode { get; init; } = "";
        public string Creator { get; init; } = "";
        public string Source { get; init; } = "";
        public string Tags { get; init; } = "";
        public List<string> UserTags { get; init; } = new();
        public string DifficultyName { get; init; } = "";
        public string AudioFile { get; init; } = "";
        public string BackgroundFile { get; init; } = "";
        public double StarRating { get; init; }
        public double Bpm { get; init; }
        public double LengthMs { get; init; }
        public double OverallDifficulty { get; init; }
        public double ApproachRate { get; init; }
        public double CircleSize { get; init; }
        public double DrainRate { get; init; }
        public double SliderMultiplier { get; init; }
        public double SliderTickRate { get; init; }
        public int BeatDivisor { get; init; }
        public int PreviewTime { get; init; }
        public int TotalObjectCount { get; init; }
        public int EndTimeObjectCount { get; init; }
        public int Status { get; init; }
    }

    private sealed class RawRealmSet
    {
        public string SetId { get; init; } = "";
        public int OnlineId { get; init; }
        public int Status { get; init; }
        public Dictionary<string, RawRealmBeatmap> TaikoByHash { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> RealmFilesToHash { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static RealmLibraryData ExtractDataFromRealm(Realm realm, ManifestRoot manifest, string osuTaikoPath)
    {
        var setsByGuid = new Dictionary<string, RawRealmSet>(StringComparer.OrdinalIgnoreCase);
        var setsByOnlineId = new Dictionary<string, RawRealmSet>(StringComparer.OrdinalIgnoreCase);
        var globalTaikoByHash = new Dictionary<string, RawRealmBeatmap>(StringComparer.OrdinalIgnoreCase);

        foreach (dynamic set in realm.DynamicApi.All("BeatmapSet"))
        {
            if (SafeGetBool(set, "DeletePending"))
            {
                continue;
            }

            string setId = SafeGetGuidString(set, "ID");
            int setOnlineId = SafeGetInt(set, "OnlineID");
            int setStatus = SafeGetInt(set, "Status");

            var rawSet = new RawRealmSet
            {
                SetId = setId,
                OnlineId = setOnlineId,
                Status = setStatus
            };

            try
            {
                foreach (dynamic usage in set.Files)
                {
                    string? filename = SafeGetString(usage, "Filename");
                    dynamic? fileObj = usage.File;
                    string? hash = fileObj != null ? SafeGetString(fileObj, "Hash") : null;
                    if (!string.IsNullOrWhiteSpace(filename) && !string.IsNullOrWhiteSpace(hash))
                    {
                        rawSet.RealmFilesToHash[filename] = hash;
                    }
                }
            }
            catch
            {
                // ファイル一覧取得失敗時はスキップ
            }

            try
            {
                foreach (dynamic bm in set.Beatmaps)
                {
                    dynamic? ruleset = bm.Ruleset;
                    string shortName = ruleset != null ? SafeGetString(ruleset, "ShortName") : "";
                    if (!string.Equals(shortName, "taiko", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (SafeGetBool(bm, "Hidden"))
                    {
                        continue;
                    }

                    string sha256 = SafeGetString(bm, "Hash");
                    if (string.IsNullOrWhiteSpace(sha256))
                    {
                        continue;
                    }

                    dynamic? meta = bm.Metadata;
                    dynamic? diff = bm.Difficulty;
                    dynamic? author = meta != null ? SafeGetDynamic(meta, "Author") : null;

                    var userTags = new List<string>();
                    if (meta != null)
                    {
                        try
                        {
                            foreach (var tag in meta.UserTags)
                            {
                                if (tag is string s && !string.IsNullOrWhiteSpace(s))
                                {
                                    userTags.Add(s);
                                }
                            }
                        }
                        catch { }
                    }

                    var rawBm = new RawRealmBeatmap
                    {
                        BeatmapId = SafeGetGuidString(bm, "ID"),
                        OnlineId = SafeGetInt(bm, "OnlineID"),
                        SetId = setId,
                        SetOnlineId = setOnlineId,
                        SetStatus = setStatus,
                        Sha256Hash = sha256,
                        Md5Hash = SafeGetString(bm, "MD5Hash"),
                        OnlineMd5Hash = SafeGetString(bm, "OnlineMD5Hash"),
                        Title = meta != null ? SafeGetString(meta, "Title") : "",
                        TitleUnicode = meta != null ? SafeGetString(meta, "TitleUnicode") : "",
                        Artist = meta != null ? SafeGetString(meta, "Artist") : "",
                        ArtistUnicode = meta != null ? SafeGetString(meta, "ArtistUnicode") : "",
                        Creator = author != null ? SafeGetString(author, "Username") : "",
                        Source = meta != null ? SafeGetString(meta, "Source") : "",
                        Tags = meta != null ? SafeGetString(meta, "Tags") : "",
                        UserTags = userTags,
                        DifficultyName = SafeGetString(bm, "DifficultyName"),
                        AudioFile = meta != null ? SafeGetString(meta, "AudioFile") : "",
                        BackgroundFile = meta != null ? SafeGetString(meta, "BackgroundFile") : "",
                        StarRating = SafeGetDouble(bm, "StarRating"),
                        Bpm = SafeGetDouble(bm, "BPM"),
                        LengthMs = SafeGetDouble(bm, "Length"),
                        OverallDifficulty = diff != null ? SafeGetDouble(diff, "OverallDifficulty") : 0.0,
                        ApproachRate = diff != null ? SafeGetDouble(diff, "ApproachRate") : 0.0,
                        CircleSize = diff != null ? SafeGetDouble(diff, "CircleSize") : 0.0,
                        DrainRate = diff != null ? SafeGetDouble(diff, "DrainRate") : 0.0,
                        SliderMultiplier = diff != null ? SafeGetDouble(diff, "SliderMultiplier") : 0.0,
                        SliderTickRate = diff != null ? SafeGetDouble(diff, "SliderTickRate") : 0.0,
                        BeatDivisor = SafeGetInt(bm, "BeatDivisor"),
                        PreviewTime = meta != null ? SafeGetInt(meta, "PreviewTime") : -1,
                        TotalObjectCount = SafeGetInt(bm, "TotalObjectCount"),
                        EndTimeObjectCount = SafeGetInt(bm, "EndTimeObjectCount"),
                        Status = SafeGetInt(bm, "Status")
                    };

                    rawSet.TaikoByHash[sha256] = rawBm;
                    globalTaikoByHash.TryAdd(sha256, rawBm);
                }
            }
            catch
            {
                continue;
            }

            if (rawSet.TaikoByHash.Count > 0)
            {
                if (!string.IsNullOrEmpty(setId))
                {
                    setsByGuid[setId] = rawSet;
                }
                if (setOnlineId > 0)
                {
                    setsByOnlineId.TryAdd(setOnlineId.ToString(), rawSet);
                }
            }
        }

        var library = new RealmLibraryData();
        var beatmapsByMd5 = new Dictionary<string, List<TaikoBeatmapInfo>>(StringComparer.OrdinalIgnoreCase);

        if (manifest.BeatmapSets != null)
        {
            foreach (var (manifestKey, manifestSet) in manifest.BeatmapSets)
            {
                if (manifestSet == null || string.IsNullOrWhiteSpace(manifestSet.FolderName) || manifestSet.Files == null)
                {
                    continue;
                }

                string setFolderPath = Path.Combine(osuTaikoPath, manifestSet.FolderName);
                if (!Directory.Exists(setFolderPath))
                {
                    continue;
                }

                RawRealmSet? matchedSet = null;
                if (Guid.TryParse(manifestKey, out Guid parsedGuid))
                {
                    setsByGuid.TryGetValue(parsedGuid.ToString("D"), out matchedSet);
                }
                matchedSet ??= setsByGuid.GetValueOrDefault(manifestKey)
                               ?? setsByOnlineId.GetValueOrDefault(manifestKey);

                var setInfo = new TaikoBeatmapSetInfo
                {
                    SetId = matchedSet?.SetId ?? manifestKey,
                    OnlineId = matchedSet?.OnlineId ?? 0,
                    FolderName = manifestSet.FolderName,
                    FullFolderPath = setFolderPath,
                    Status = matchedSet?.Status ?? -4
                };

                foreach (var (relFileName, fileHash) in manifestSet.Files)
                {
                    if (!relFileName.EndsWith(".osu", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(fileHash))
                    {
                        continue;
                    }

                    RawRealmBeatmap? rawBm = null;
                    if (matchedSet != null)
                    {
                        matchedSet.TaikoByHash.TryGetValue(fileHash, out rawBm);
                    }
                    rawBm ??= globalTaikoByHash.GetValueOrDefault(fileHash);

                    if (rawBm == null)
                    {
                        continue;
                    }

                    string normalizedRelOsu = relFileName.Replace('/', Path.DirectorySeparatorChar);
                    string fullOsuPath = Path.Combine(setFolderPath, normalizedRelOsu);

                    string? resolvedAudio = ResolveAssetPath(
                        rawBm.AudioFile,
                        matchedSet?.RealmFilesToHash,
                        manifestSet.Files,
                        setFolderPath,
                        AudioExtensions,
                        allowFallbackExtensionScan: true);

                    string? resolvedBg = ResolveAssetPath(
                        rawBm.BackgroundFile,
                        matchedSet?.RealmFilesToHash,
                        manifestSet.Files,
                        setFolderPath,
                        ImageExtensions,
                        allowFallbackExtensionScan: false);

                    var bmInfo = new TaikoBeatmapInfo
                    {
                        BeatmapId = rawBm.BeatmapId,
                        OnlineId = rawBm.OnlineId,
                        SetId = rawBm.SetId,
                        SetOnlineId = rawBm.SetOnlineId,
                        FolderName = manifestSet.FolderName,
                        OsuFileName = relFileName,
                        FullOsuPath = fullOsuPath,
                        Sha256Hash = rawBm.Sha256Hash,
                        Md5Hash = rawBm.Md5Hash,
                        OnlineMd5Hash = rawBm.OnlineMd5Hash,
                        Title = rawBm.Title,
                        TitleUnicode = rawBm.TitleUnicode,
                        Artist = rawBm.Artist,
                        ArtistUnicode = rawBm.ArtistUnicode,
                        Creator = rawBm.Creator,
                        Source = rawBm.Source,
                        Tags = rawBm.Tags,
                        UserTags = rawBm.UserTags,
                        DifficultyName = rawBm.DifficultyName,
                        ResolvedAudioPath = resolvedAudio,
                        ResolvedBackgroundPath = resolvedBg,
                        StarRating = rawBm.StarRating,
                        Bpm = rawBm.Bpm,
                        LengthMs = rawBm.LengthMs,
                        OverallDifficulty = rawBm.OverallDifficulty,
                        ApproachRate = rawBm.ApproachRate,
                        CircleSize = rawBm.CircleSize,
                        DrainRate = rawBm.DrainRate,
                        SliderMultiplier = rawBm.SliderMultiplier,
                        SliderTickRate = rawBm.SliderTickRate,
                        BeatDivisor = rawBm.BeatDivisor,
                        PreviewTime = rawBm.PreviewTime,
                        TotalObjectCount = rawBm.TotalObjectCount,
                        EndTimeObjectCount = rawBm.EndTimeObjectCount,
                        Status = rawBm.Status,
                        SetStatus = rawBm.SetStatus
                    };

                    if (matchedSet == null)
                    {
                        setInfo.Status = rawBm.SetStatus;
                        setInfo.OnlineId = rawBm.SetOnlineId;
                    }

                    setInfo.Beatmaps.Add(bmInfo);
                    library.AllBeatmaps.Add(bmInfo);

                    RegisterMd5(beatmapsByMd5, bmInfo.Md5Hash, bmInfo);
                    if (!string.Equals(bmInfo.OnlineMd5Hash, bmInfo.Md5Hash, StringComparison.OrdinalIgnoreCase))
                    {
                        RegisterMd5(beatmapsByMd5, bmInfo.OnlineMd5Hash, bmInfo);
                    }
                }

                if (setInfo.Beatmaps.Count > 0)
                {
                    library.BeatmapSets.Add(setInfo);
                }
            }
        }

        // BeatmapCollection の抽出（client.realm 内の順序を保持）
        int colOrder = 0;
        try
        {
            foreach (dynamic col in realm.DynamicApi.All("BeatmapCollection"))
            {
                library.RawCollectionCount++;
                string colName = SafeGetString(col, "Name");
                if (string.IsNullOrWhiteSpace(colName))
                {
                    colName = $"Collection_{colOrder + 1:D2}";
                }

                var colInfo = new OsuCollectionInfo
                {
                    OrderIndex = colOrder++,
                    Name = colName
                };

                var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (var md5Item in col.BeatmapMD5Hashes)
                    {
                        if (md5Item is string md5 && !string.IsNullOrWhiteSpace(md5)
                            && beatmapsByMd5.TryGetValue(md5, out var matchedBeatmaps))
                        {
                            foreach (var bm in matchedBeatmaps)
                            {
                                if (seenPaths.Add(bm.FullOsuPath))
                                {
                                    colInfo.Beatmaps.Add(bm);
                                }
                            }
                        }
                    }
                }
                catch { }

                if (colInfo.Beatmaps.Count > 0)
                {
                    library.Collections.Add(colInfo);
                }
            }
        }
        catch
        {
            // BeatmapCollection が存在しないスキーマでも安全に継続
        }

        return library;
    }

    private static void RegisterMd5(Dictionary<string, List<TaikoBeatmapInfo>> dict, string md5, TaikoBeatmapInfo bm)
    {
        if (string.IsNullOrWhiteSpace(md5)) return;
        if (!dict.TryGetValue(md5, out var list))
        {
            list = new List<TaikoBeatmapInfo>();
            dict[md5] = list;
        }
        list.Add(bm);
    }

    private static string? ResolveAssetPath(
        string metadataRelativeName,
        Dictionary<string, string>? realmFilesToHash,
        Dictionary<string, string> manifestFiles,
        string setFolderPath,
        string[] allowedExtensions,
        bool allowFallbackExtensionScan)
    {
        if (!string.IsNullOrWhiteSpace(metadataRelativeName))
        {
            string normalizedMeta = metadataRelativeName.Replace('\\', '/');
            string sanitizedMeta = SanitizeRelativeFileName(normalizedMeta);

            // 1. manifest.Files のキーと直接照合 / サニタイズ名照合
            foreach (var key in manifestFiles.Keys)
            {
                string normKey = key.Replace('\\', '/');
                if (string.Equals(normKey, normalizedMeta, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(normKey, sanitizedMeta, StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = Path.Combine(setFolderPath, key.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            // 2. Realm 側の SHA256 ハッシュ経由で manifest.Files と照合
            if (realmFilesToHash != null && realmFilesToHash.TryGetValue(metadataRelativeName, out string? targetHash)
                && !string.IsNullOrWhiteSpace(targetHash))
            {
                foreach (var (key, hash) in manifestFiles)
                {
                    if (string.Equals(hash, targetHash, StringComparison.OrdinalIgnoreCase)
                        && !key.EndsWith(".osu", StringComparison.OrdinalIgnoreCase))
                    {
                        string candidate = Path.Combine(setFolderPath, key.Replace('/', Path.DirectorySeparatorChar));
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }
            }
        }

        // 3. 音源などでメタデータが空欄の場合のフォールバック検索
        if (allowFallbackExtensionScan)
        {
            foreach (var key in manifestFiles.Keys)
            {
                string ext = Path.GetExtension(key);
                if (allowedExtensions.Any(a => string.Equals(a, ext, StringComparison.OrdinalIgnoreCase)))
                {
                    string candidate = Path.Combine(setFolderPath, key.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    private static string SanitizeRelativeFileName(string path)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries)
                        .Select(p => InvalidFileChars.Replace(p, "_"));
        return string.Join('/', parts);
    }

    private static dynamic? SafeGetDynamic(dynamic obj, string propName)
    {
        try
        {
            RealmValue rv = obj.DynamicApi.Get<RealmValue>(propName);
            if (rv.Type == RealmValueType.Null) return null;
            return rv.AsIRealmObject();
        }
        catch
        {
            return null;
        }
    }

    private static string SafeGetGuidString(dynamic obj, string propName)
    {
        try
        {
            RealmValue rv = obj.DynamicApi.Get<RealmValue>(propName);
            if (rv.Type == RealmValueType.Guid) return rv.AsGuid().ToString("D");
            return rv.ToString() ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static string SafeGetString(dynamic obj, string propName)
    {
        try
        {
            RealmValue rv = obj.DynamicApi.Get<RealmValue>(propName);
            return rv.Type == RealmValueType.String ? rv.AsString() : "";
        }
        catch
        {
            return "";
        }
    }

    private static int SafeGetInt(dynamic obj, string propName)
    {
        try
        {
            RealmValue rv = obj.DynamicApi.Get<RealmValue>(propName);
            return rv.Type switch
            {
                RealmValueType.Int => (int)rv.AsInt64(),
                RealmValueType.Double => (int)rv.AsDouble(),
                RealmValueType.Float => (int)rv.AsFloat(),
                _ => 0
            };
        }
        catch
        {
            return 0;
        }
    }

    private static double SafeGetDouble(dynamic obj, string propName)
    {
        try
        {
            RealmValue rv = obj.DynamicApi.Get<RealmValue>(propName);
            return rv.Type switch
            {
                RealmValueType.Double => rv.AsDouble(),
                RealmValueType.Float => rv.AsFloat(),
                RealmValueType.Int => rv.AsInt64(),
                _ => 0.0
            };
        }
        catch
        {
            return 0.0;
        }
    }

    private static bool SafeGetBool(dynamic obj, string propName)
    {
        try
        {
            RealmValue rv = obj.DynamicApi.Get<RealmValue>(propName);
            return rv.Type == RealmValueType.Bool && rv.AsBool();
        }
        catch
        {
            return false;
        }
    }
}
