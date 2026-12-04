using System.Globalization;

namespace BeatmapRespacer.Codex;

internal static class Ordering
{
    private static readonly CompareInfo Japanese = CultureInfo.GetCultureInfo("ja-JP").CompareInfo;

    public static IOrderedEnumerable<T> By<T>(IEnumerable<T> source, string sort, Func<T, string> text, Func<T, double>? number = null)
    {
        bool descending = sort.EndsWith("_desc", StringComparison.OrdinalIgnoreCase);
        if (sort.StartsWith("difficulty", StringComparison.OrdinalIgnoreCase) && number != null)
            return descending ? source.OrderByDescending(number).ThenBy(text, StringComparer.OrdinalIgnoreCase) : source.OrderBy(number).ThenBy(text, StringComparer.OrdinalIgnoreCase);
        if (sort.StartsWith("romaji", StringComparison.OrdinalIgnoreCase))
            return descending ? source.OrderByDescending(text, StringComparer.OrdinalIgnoreCase) : source.OrderBy(text, StringComparer.OrdinalIgnoreCase);
        if (sort.StartsWith("gojuon_english", StringComparison.OrdinalIgnoreCase))
        {
            Func<T, string> reading = item => KanaOrder.EnglishReading(text(item));
            var comparer = Comparer<string>.Create((a, b) => Japanese.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType));
            return descending ? source.OrderByDescending(reading, comparer) : source.OrderBy(reading, comparer);
        }
        return descending
            ? source.OrderByDescending(text, Comparer<string>.Create((a, b) => Japanese.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType)))
            : source.OrderBy(text, Comparer<string>.Create((a, b) => Japanese.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType)));
    }
}
