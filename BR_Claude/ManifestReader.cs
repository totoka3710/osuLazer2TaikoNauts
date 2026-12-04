using System.Text.Json;
using System.Text.RegularExpressions;

namespace BeatmapRespacer.Data;

public sealed class ManifestEntry
{
    public string Key { get; set; } = "";
    public string FolderName { get; set; } = "";
    /// <summary>manifest に files が無い場合は null</summary>
    public HashSet<string>? Files { get; set; }
    public Guid SetId { get; set; }
}

/// <summary>
/// BeatmapLinker(旧 osuLazer2TaikoNauts) が出力する manifest.json を読む。
/// キーは folder_name / files。構造差異に強くするため、folder_name を持つオブジェクトを再帰的に探索する。
/// </summary>
public static class ManifestReader
{
    private static readonly Regex TailGuid = new(
        @"([0-9a-fA-F]{8}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{12})$",
        RegexOptions.Compiled);

    public static List<ManifestEntry> Read(string path, Action<string> log)
    {
        using var stream = File.OpenRead(path);
        using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
        });

        var raw = new List<ManifestEntry>();
        Collect(doc.RootElement, null, raw, 0);

        var result = new List<ManifestEntry>();
        int noGuid = 0;
        foreach (var e in raw)
        {
            if (Guid.TryParse(e.Key, out var g) || TryGuidFromFolder(e.FolderName, out g))
            {
                e.SetId = g;
                result.Add(e);
            }
            else noGuid++;
        }
        if (noGuid > 0) log($"警告: UUID を特定できない manifest エントリが {noGuid} 件ありました(無視します)。");
        return result;
    }

    private static bool TryGuidFromFolder(string folder, out Guid guid)
    {
        guid = Guid.Empty;
        var m = TailGuid.Match(folder);
        return m.Success && Guid.TryParse(m.Value, out guid);
    }

    private static void Collect(JsonElement el, string? key, List<ManifestEntry> list, int depth)
    {
        if (depth > 4) return;
        if (el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray()) Collect(item, null, list, depth + 1);
            return;
        }
        if (el.ValueKind != JsonValueKind.Object) return;

        if (TryGetProp(el, out var folderEl, "folder_name", "FolderName", "folderName")
            && folderEl.ValueKind == JsonValueKind.String)
        {
            var entry = new ManifestEntry
            {
                Key = key ?? "",
                FolderName = folderEl.GetString() ?? "",
            };
            if (key == null && TryGetProp(el, out var idEl, "id", "uuid", "key", "set_id") && idEl.ValueKind == JsonValueKind.String)
                entry.Key = idEl.GetString() ?? "";
            if (TryGetProp(el, out var filesEl, "files", "Files"))
                entry.Files = ReadFiles(filesEl);
            if (entry.FolderName.Length > 0) list.Add(entry);
            return;
        }

        foreach (var p in el.EnumerateObject())
            Collect(p.Value, p.Name, list, depth + 1);
    }

    private static HashSet<string>? ReadFiles(JsonElement el)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (el.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in el.EnumerateArray())
            {
                if (f.ValueKind == JsonValueKind.String) set.Add(f.GetString() ?? "");
                else if (f.ValueKind == JsonValueKind.Object
                         && TryGetProp(f, out var n, "name", "filename", "file_name", "file", "path")
                         && n.ValueKind == JsonValueKind.String)
                    set.Add(n.GetString() ?? "");
            }
            return set;
        }
        if (el.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in el.EnumerateObject()) set.Add(p.Name);
            return set;
        }
        return null;
    }

    private static bool TryGetProp(JsonElement el, out JsonElement value, params string[] names)
    {
        foreach (var p in el.EnumerateObject())
        {
            foreach (var n in names)
            {
                if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase))
                {
                    value = p.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }
}
