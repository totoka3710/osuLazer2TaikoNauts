using System.Text.RegularExpressions;
using Realms;

namespace BeatmapRespacer.Data;

/// <summary>
/// manifest.json と client.realm を照合して譜面メタデータを抽出する。
/// client.realm は一時フォルダーへコピーしたものを開く(元ファイルは変更しない)。
/// スキーマに依存しないよう Realm の Dynamic API を使用する。
/// </summary>
public sealed class RealmMetadataReader
{
    private readonly Action<string> _log;
    private readonly HashSet<string> _warned = new();

    public RealmMetadataReader(Action<string> log) => _log = log;

    public Library Read(string realmPath, string osuTaikoPath, List<ManifestEntry> manifest)
    {
        if (!File.Exists(realmPath))
            throw new FileNotFoundException("client.realm が見つかりません: " + realmPath);

        var temp = Path.Combine(Path.GetTempPath(), "BeatmapRespacer_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var tempRealm = Path.Combine(temp, "client.realm");
            CopyShared(realmPath, tempRealm);
            using var realm = OpenRealm(tempRealm);
            return Extract(realm, osuTaikoPath, manifest);
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { /* 無視 */ }
        }
    }

    private static void CopyShared(string src, string dst)
    {
        using var input = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var output = new FileStream(dst, FileMode.Create, FileAccess.Write, FileShare.None);
        input.CopyTo(output);
    }

    private Realm OpenRealm(string path)
    {
        Exception? last = null;
        var versions = new List<ulong?> { null };
        for (int i = 0; i < versions.Count; i++)
        {
            foreach (var readOnly in new[] { true, false })
            {
                try
                {
                    var cfg = new RealmConfiguration(path) { IsDynamic = true, IsReadOnly = readOnly };
                    if (versions[i] is ulong v) cfg.SchemaVersion = v;
                    return Realm.GetInstance(cfg);
                }
                catch (Exception ex)
                {
                    last = ex;
                    var m = Regex.Match(ex.Message, @"(?:last set version|schema version)\D{0,20}(\d+)", RegexOptions.IgnoreCase);
                    if (m.Success && ulong.TryParse(m.Groups[1].Value, out var nv) && !versions.Contains(nv))
                        versions.Add(nv);
                }
            }
        }
        throw new InvalidOperationException(
            "client.realm を開けませんでした。csproj の Realm パッケージのバージョンを osu!lazer のものに合わせてください。\n" + last?.Message, last);
    }

    // ------------------------------------------------------------------
    // 抽出
    // ------------------------------------------------------------------

    private Library Extract(Realm realm, string osuTaikoPath, List<ManifestEntry> manifest)
    {
        var lib = new Library();
        var bySetId = new Dictionary<Guid, ManifestEntry>();
        foreach (var e in manifest) bySetId.TryAdd(e.SetId, e);

        int skippedFiles = 0;
        int noOsuFile = 0;

        foreach (object setObj in realm.DynamicApi.All("BeatmapSet"))
        {
            var setId = G<Guid>(setObj, "ID");
            if (!bySetId.TryGetValue(setId, out var entry)) continue;

            // .osu ファイル: SHA256 ハッシュ → ファイル名
            var osuByHash = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in ObjList(setObj, "Files"))
            {
                var name = Str(f, "Filename");
                if (!name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)) continue;
                var fileObj = Link(f, "File");
                var hash = fileObj == null ? "" : Str(fileObj, "Hash");
                if (hash.Length > 0) osuByHash.TryAdd(hash, name);
            }

            var set = new SetRecord
            {
                Id = setId,
                FolderName = entry.FolderName,
                FolderPath = Path.Combine(osuTaikoPath, entry.FolderName),
                ManifestFiles = entry.Files,
            };

            foreach (var b in ObjList(setObj, "Beatmaps"))
            {
                var ruleset = Link(b, "Ruleset");
                var shortName = ruleset == null ? "" : Str(ruleset, "ShortName");
                if (!shortName.Equals("taiko", StringComparison.OrdinalIgnoreCase)) continue;

                var hash = Str(b, "Hash");
                var diffName = Str(b, "DifficultyName");
                string? fileName = osuByHash.TryGetValue(hash, out var fn) ? fn : null;
                if (fileName == null && entry.Files != null)
                {
                    var suffix = "[" + diffName + "].osu";
                    fileName = entry.Files.FirstOrDefault(x => x.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                }
                if (fileName == null) { noOsuFile++; continue; }
                if (entry.Files != null && !entry.Files.Contains(fileName)) { skippedFiles++; continue; }

                var meta = Link(b, "Metadata");
                var author = meta == null ? null : Link(meta, "Author");
                var diff = Link(b, "Difficulty");

                var rec = new BeatmapRecord
                {
                    Id = G<Guid>(b, "ID"),
                    SetId = setId,
                    FolderName = entry.FolderName,
                    OsuFileName = fileName,
                    OsuFullPath = Path.Combine(set.FolderPath, fileName),
                    DifficultyName = diffName,
                    Md5 = Str(b, "MD5Hash"),
                    StarRating = G<double>(b, "StarRating"),
                    Bpm = G<double>(b, "BPM"),
                    LengthMs = G<double>(b, "Length"),
                    StatusValue = G<int>(b, "Status"),
                };
                if (meta != null)
                {
                    rec.Title = Str(meta, "Title");
                    rec.TitleUnicode = Str(meta, "TitleUnicode");
                    rec.Artist = Str(meta, "Artist");
                    rec.ArtistUnicode = Str(meta, "ArtistUnicode");
                    rec.Source = Str(meta, "Source");
                    rec.Tags = Str(meta, "Tags");
                    rec.AudioFile = Str(meta, "AudioFile");
                    rec.BackgroundFile = Str(meta, "BackgroundFile");
                }
                if (author != null) rec.Author = Str(author, "Username");
                if (diff != null)
                {
                    rec.OverallDifficulty = G<double>(diff, "OverallDifficulty");
                    rec.ApproachRate = G<double>(diff, "ApproachRate");
                    rec.CircleSize = G<double>(diff, "CircleSize");
                    rec.DrainRate = G<double>(diff, "DrainRate");
                }

                set.Beatmaps.Add(rec);
            }

            if (set.Beatmaps.Count == 0) continue;
            lib.Sets.Add(set);
            foreach (var bm in set.Beatmaps)
            {
                lib.All.Add(bm);
                if (bm.Md5.Length > 0) lib.ByMd5.TryAdd(bm.Md5, bm);
            }
        }

        if (noOsuFile > 0) _log($"警告: .osu ファイル名を特定できない譜面が {noOsuFile} 件ありました(スキップ)。");
        if (skippedFiles > 0) _log($"警告: manifest の files に無い .osu を持つ譜面が {skippedFiles} 件ありました(スキップ)。");

        // コレクション (Realm 上の並び順 = osu!コレクション順)
        foreach (object c in realm.DynamicApi.All("BeatmapCollection"))
        {
            var col = new CollectionRecord { Name = Str(c, "Name") };
            foreach (var h in StrList(c, "BeatmapMD5Hashes")) col.Md5Hashes.Add(h);
            lib.Collections.Add(col);
        }

        _log($"読み込み完了: セット {lib.Sets.Count} 件 / osu!taiko 譜面 {lib.All.Count} 件 / コレクション {lib.Collections.Count} 件");
        return lib;
    }

    // ------------------------------------------------------------------
    // Dynamic API ヘルパー (Realm 依存部分はここに集約)
    // ------------------------------------------------------------------

    private T G<T>(object o, string name, T def = default!)
    {
        try
        {
            var api = ((IRealmObjectBase)o).DynamicApi;
            return api.Get<T>(name);
        }
        catch (Exception ex)
        {
            Warn(name, ex);
            return def;
        }
    }

    private string Str(object o, string name) => G<string?>(o, name, "") ?? "";

    private object? Link(object o, string name)
    {
        var api = ((IRealmObjectBase)o).DynamicApi;
        try
        {
            return api.Get<IRealmObjectBase>(name);
        }
        catch (Exception)
        {
            // 埋め込みオブジェクトなど: RealmValue 経由で再試行
        }
        try
        {
            var rv = api.Get<RealmValue>(name);
            return rv.Type == RealmValueType.Object ? rv.AsIRealmObject() : null;
        }
        catch (Exception ex)
        {
            Warn(name, ex);
            return null;
        }
    }

    private List<object> ObjList(object o, string name)
    {
        var api = ((IRealmObjectBase)o).DynamicApi;
        var result = new List<object>();
        try
        {
            foreach (var x in api.GetList<IRealmObjectBase>(name)) result.Add(x);
            return result;
        }
        catch (Exception)
        {
            result.Clear();
        }
        try
        {
            foreach (var x in api.GetList<RealmValue>(name))
                if (x.Type == RealmValueType.Object) result.Add(x.AsIRealmObject());
        }
        catch (Exception ex)
        {
            Warn(name, ex);
        }
        return result;
    }

    private List<string> StrList(object o, string name)
    {
        var result = new List<string>();
        try
        {
            var api = ((IRealmObjectBase)o).DynamicApi;
            foreach (var s in api.GetList<string>(name)) if (s != null) result.Add(s);
        }
        catch (Exception ex)
        {
            Warn(name, ex);
        }
        return result;
    }

    private void Warn(string prop, Exception ex)
    {
        if (_warned.Add(prop))
            _log($"警告: Realm プロパティ '{prop}' を読み取れませんでした ({ex.GetType().Name}: {ex.Message})");
    }
}
