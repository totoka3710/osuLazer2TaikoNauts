using System.Globalization;
using System.Text.RegularExpressions;

namespace BeatmapRespacer.Codex;

internal static class Search
{
    private static readonly Regex Comparison = new(@"^(?<field>[A-Za-z][\w.]*)\s*(?<op>>=|<=|!=|=|>|<)\s*(?<value>.*)$", RegexOptions.Compiled);
    private static readonly Regex Tokenizer = new("\\\"([^\\\"]*)\\\"|(\\S+)", RegexOptions.Compiled);

    public static List<Song> Apply(IEnumerable<Song> songs, string query, double? min, double? max)
    {
        var terms = Tokenizer.Matches(query).Select(m => m.Groups[1].Success ? (m.Groups[1].Value, true) : (m.Groups[2].Value, false)).ToList();
        bool queryHasStar = terms.Any(t => !t.Item2 && Comparison.IsMatch(t.Item1) && IsStar(Comparison.Match(t.Item1).Groups["field"].Value));
        List<List<(string Text, bool Phrase)>> groups = [];
        bool joinNext = false;
        foreach (var term in terms)
        {
            if (!term.Item2 && term.Item1 == "OR") { joinNext = true; continue; }
            if (groups.Count == 0 || !joinNext) groups.Add([]);
            groups[^1].Add(term);
            joinNext = false;
        }

        return songs.Where(song =>
        {
            if (!queryHasStar && min.HasValue && song.Stars < min.Value) return false;
            if (!queryHasStar && max.HasValue && song.Stars > max.Value) return false;
            return groups.All(group => group.Any(term => Match(song, term.Text, term.Phrase)));
        }).ToList();
    }

    private static bool Match(Song song, string term, bool phrase)
    {
        if (phrase) return Searchable(song).Contains(term, StringComparison.OrdinalIgnoreCase);
        Match match = Comparison.Match(term);
        if (!match.Success) return Searchable(song).Contains(term, StringComparison.OrdinalIgnoreCase);
        string field = Normalize(match.Groups["field"].Value);
        string op = match.Groups["op"].Value;
        string wanted = match.Groups["value"].Value.Trim().Trim('"');
        if (TryGetNumeric(song, field, out double actual))
        {
            if (field == "status" && !double.TryParse(wanted, NumberStyles.Any, CultureInfo.InvariantCulture, out _) && TryStatus(wanted, out int statusCode)) wanted = statusCode.ToString(CultureInfo.InvariantCulture);
            if (!double.TryParse(wanted, NumberStyles.Any, CultureInfo.InvariantCulture, out double expected)) return false;
            return Compare(actual.CompareTo(expected), op);
        }
        string value = GetText(song, field);
        int cmp = string.Compare(value, wanted, StringComparison.OrdinalIgnoreCase);
        return Compare(cmp, op);
    }

    private static bool Compare(int cmp, string op) => op switch { "=" => cmp == 0, "!=" => cmp != 0, ">" => cmp > 0, ">=" => cmp >= 0, "<" => cmp < 0, "<=" => cmp <= 0, _ => false };
    private static bool IsStar(string field) => Normalize(field) == "stars";
    private static string Normalize(string f) => f.ToLowerInvariant() switch { "star" or "starrating" or "stars" => "stars", "bpm" => "bpm", "length" => "length", "od" or "overalldifficulty" => "od", "status" => "status", "titleunicode" => "titleunicode", "artistunicode" => "artistunicode", "creator" or "mapper" or "author.username" => "mapper", "diff" or "difficultyname" or "version" => "version", "source" => "source", "tag" or "tags" => "tags", "artist" => "artist", "title" => "title", _ => f.ToLowerInvariant() };

    private static bool TryGetNumeric(Song s, string field, out double value)
    {
        value = field switch { "stars" => s.Stars, "bpm" => s.Bpm, "length" => s.LengthMs / 1000, "od" => s.Od, "status" => s.Status, "onlineid" or "id" => s.OnlineId, _ => double.NaN };
        return !double.IsNaN(value);
    }

    private static string GetText(Song s, string f) => f switch { "title" => s.Title, "titleunicode" => s.UnicodeTitle, "artist" => s.Artist, "artistunicode" => s.UnicodeArtist, "source" => s.Source, "tags" => s.Tags, "mapper" => s.Mapper, "version" => s.Version, _ => "" };
    private static string Searchable(Song s) => string.Join(' ', s.Title, s.UnicodeTitle, s.Artist, s.UnicodeArtist, s.Source, s.Tags, s.Mapper, s.Version);

    private static bool TryStatus(string name, out int value)
    {
        (string, int)[] names = [("ranked", 1), ("qualified", 3), ("loved", 4), ("pending", 0), ("wip", -1), ("graveyard", -2), ("unknown", -4)];
        var item = names.FirstOrDefault(x => x.Item1.Equals(name, StringComparison.OrdinalIgnoreCase));
        value = item.Item2;
        return names.Any(x => x.Item1.Equals(name, StringComparison.OrdinalIgnoreCase));
    }
}
