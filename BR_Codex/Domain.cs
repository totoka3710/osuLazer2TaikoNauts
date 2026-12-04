using System.Text.Json.Nodes;

namespace BeatmapRespacer.Codex;

internal sealed class Song
{
    public string SetKey { get; init; } = "";
    public string Folder { get; init; } = "";
    public string OsuPath { get; init; } = "";
    public string AudioPath { get; init; } = "";
    public string BackgroundPath { get; init; } = "";
    public string AudioReference { get; init; } = "";
    public string BackgroundReference { get; init; } = "";
    public string Title { get; init; } = "";
    public string UnicodeTitle { get; init; } = "";
    public string Artist { get; init; } = "";
    public string UnicodeArtist { get; init; } = "";
    public string Source { get; init; } = "";
    public string Tags { get; init; } = "";
    public string Mapper { get; init; } = "";
    public string Version { get; init; } = "";
    public int Status { get; init; }
    public double Stars { get; init; }
    public double Bpm { get; init; }
    public double LengthMs { get; init; }
    public double Od { get; init; }
    public int OnlineId { get; init; }
}

internal sealed class SongSet
{
    public string Key { get; init; } = "";
    public string Folder { get; init; } = "";
    public string Title { get; set; } = "";
    public string UnicodeTitle { get; set; } = "";
    public string Artist { get; set; } = "";
    public int Status { get; set; }
    public List<Song> Songs { get; } = [];
}

internal sealed record SongCollection(string Name, int Order, List<Song> Songs);

internal sealed class Library
{
    public List<SongSet> Sets { get; } = [];
    public List<Song> Songs => Sets.SelectMany(s => s.Songs).ToList();
    public List<SongCollection> Collections { get; } = [];
}

internal sealed class RunStats
{
    public int Categories { get; set; }
    public int Boxes { get; set; }
    public int Written { get; set; }
    public int Unchanged { get; set; }
    public int Deleted { get; set; }
}

internal static class JsonAccess
{
    public static JsonNode? At(this JsonNode? node, params string[] path)
    {
        foreach (string key in path)
        {
            if (node is not JsonObject obj || !obj.TryGetPropertyValue(key, out node)) return null;
        }
        return node;
    }

    public static string Text(this JsonNode? node, string fallback = "")
    {
        try { return node?.GetValue<string>() ?? fallback; }
        catch { return node?.ToJsonString().Trim('"') ?? fallback; }
    }

    public static bool Flag(this JsonNode? node, bool fallback = false)
    {
        try { return node?.GetValue<bool>() ?? fallback; } catch { return fallback; }
    }

    public static double Number(this JsonNode? node, double fallback = 0)
    {
        try { return node?.GetValue<double>() ?? fallback; } catch { return fallback; }
    }

    public static int Integer(this JsonNode? node, int fallback = 0)
    {
        try { return node?.GetValue<int>() ?? fallback; } catch { return (int)node.Number(fallback); }
    }

    public static JsonArray ArrayAt(this JsonNode? node, params string[] path) => node.At(path) as JsonArray ?? [];
}
