using System.Globalization;
using BeatmapRespacer.Data;

namespace BeatmapRespacer.Logic;

public sealed class QueryFilter
{
    public Func<BeatmapRecord, bool> Predicate { get; init; } = _ => true;
    /// <summary>StarRating / star / stars の条件がクエリ内にあるか(あれば UI の最低・最高難易度より優先)</summary>
    public bool HasStarCondition { get; init; }
    public List<string> Warnings { get; } = new();
}

/// <summary>
/// カスタムフォルダー用検索クエリ。
///  ・スペース区切りは AND、大文字 OR で挟まれた隣接条件は OR グループ(AND より強く結合)
///  ・"..." はフレーズ(内部では条件指定無効)
///  ・属性名 + 演算子(= != &gt; &gt;= &lt; &lt;=) + 値(引用符あり/なし)
/// </summary>
public static class QueryFilterEngine
{
    private enum Op { Eq, Ne, Gt, Ge, Lt, Le }

    private static readonly Dictionary<string, Func<BeatmapRecord, double>> Numeric = new(StringComparer.OrdinalIgnoreCase)
    {
        ["starrating"] = b => b.StarRating,
        ["star"] = b => b.StarRating,
        ["stars"] = b => b.StarRating,
        ["bpm"] = b => b.Bpm,
        ["length"] = b => b.LengthMs / 1000.0, // 秒 (s/m/h 接尾辞・mm:ss 可)
        ["overalldifficulty"] = b => b.OverallDifficulty,
        ["od"] = b => b.OverallDifficulty,
        ["approachrate"] = b => b.ApproachRate,
        ["ar"] = b => b.ApproachRate,
        ["circlesize"] = b => b.CircleSize,
        ["cs"] = b => b.CircleSize,
        ["drainrate"] = b => b.DrainRate,
        ["dr"] = b => b.DrainRate,
        ["hp"] = b => b.DrainRate,
    };

    private static readonly HashSet<string> StarAttrs = new(StringComparer.OrdinalIgnoreCase)
        { "starrating", "star", "stars" };

    private static readonly Dictionary<string, Func<BeatmapRecord, string[]>> Text = new(StringComparer.OrdinalIgnoreCase)
    {
        ["title"] = b => new[] { b.Title, b.TitleUnicode },
        ["titleunicode"] = b => new[] { b.TitleUnicode },
        ["artist"] = b => new[] { b.Artist, b.ArtistUnicode },
        ["artistunicode"] = b => new[] { b.ArtistUnicode },
        ["creator"] = b => new[] { b.Author },
        ["mapper"] = b => new[] { b.Author },
        ["author"] = b => new[] { b.Author },
        ["username"] = b => new[] { b.Author },
        ["source"] = b => new[] { b.Source },
        ["tag"] = b => new[] { b.Tags },
        ["tags"] = b => new[] { b.Tags },
        ["difficultyname"] = b => new[] { b.DifficultyName },
        ["difficulty"] = b => new[] { b.DifficultyName },
        ["diff"] = b => new[] { b.DifficultyName },
    };

    private static readonly Dictionary<string, int> StatusValues = new(StringComparer.OrdinalIgnoreCase)
    {
        ["none"] = -3, ["unknown"] = -3, ["graveyard"] = -2, ["wip"] = -1, ["pending"] = 0,
        ["ranked"] = 1, ["approved"] = 2, ["qualified"] = 3, ["loved"] = 4,
    };

    public static QueryFilter Parse(string? query)
    {
        var warnings = new List<string>();
        var items = new List<Func<BeatmapRecord, bool>?>(); // null = OR
        bool hasStar = false;

        var s = query ?? "";
        int i = 0;
        while (true)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            if (i >= s.Length) break;

            if (s[i] == '"')
            {
                var phrase = ReadQuoted(s, ref i);
                items.Add(TextTerm(phrase));
                continue;
            }

            int start = i;
            int j = i;
            while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
            if (j > i && TryReadOp(s, j, out var op, out int opLen))
            {
                var attr = s.Substring(i, j - i);
                int k = j + opLen;
                string value;
                if (k < s.Length && s[k] == '"') value = ReadQuoted(s, ref k);
                else
                {
                    int e = k;
                    while (e < s.Length && !char.IsWhiteSpace(s[e])) e++;
                    value = s.Substring(k, e - k);
                    k = e;
                }
                var cond = BuildCondition(attr, op, value, warnings);
                if (cond != null)
                {
                    if (StarAttrs.Contains(attr)) hasStar = true;
                    items.Add(cond);
                }
                else
                {
                    // 未知の属性名はそのままフリーワードとして扱う
                    items.Add(TextTerm(s.Substring(start, k - start)));
                }
                i = k;
                continue;
            }

            int e2 = i;
            while (e2 < s.Length && !char.IsWhiteSpace(s[e2])) e2++;
            var word = s.Substring(i, e2 - i);
            i = e2;
            if (word == "OR") items.Add(null);
            else items.Add(TextTerm(word));
        }

        // OR グループ化
        var groups = new List<List<Func<BeatmapRecord, bool>>>();
        var cur = new List<Func<BeatmapRecord, bool>>();
        bool pendingOr = false;
        foreach (var it in items)
        {
            if (it == null) { pendingOr = cur.Count > 0; continue; }
            if (pendingOr && cur.Count > 0) cur.Add(it);
            else
            {
                if (cur.Count > 0) groups.Add(cur);
                cur = new List<Func<BeatmapRecord, bool>> { it };
            }
            pendingOr = false;
        }
        if (cur.Count > 0) groups.Add(cur);

        var result = new QueryFilter
        {
            HasStarCondition = hasStar,
            Predicate = b =>
            {
                foreach (var g in groups)
                {
                    bool any = false;
                    foreach (var t in g) if (t(b)) { any = true; break; }
                    if (!any) return false;
                }
                return true;
            },
        };
        result.Warnings.AddRange(warnings);
        return result;
    }

    private static string ReadQuoted(string s, ref int i)
    {
        i++; // 開始の "
        int end = s.IndexOf('"', i);
        string value;
        if (end < 0) { value = s.Substring(i); i = s.Length; }
        else { value = s.Substring(i, end - i); i = end + 1; }
        return value;
    }

    private static bool TryReadOp(string s, int pos, out Op op, out int len)
    {
        op = Op.Eq; len = 0;
        if (pos >= s.Length) return false;
        char c = s[pos];
        char n = pos + 1 < s.Length ? s[pos + 1] : '\0';
        if (c == '>' && n == '=') { op = Op.Ge; len = 2; return true; }
        if (c == '<' && n == '=') { op = Op.Le; len = 2; return true; }
        if (c == '!' && n == '=') { op = Op.Ne; len = 2; return true; }
        if (c == '>') { op = Op.Gt; len = 1; return true; }
        if (c == '<') { op = Op.Lt; len = 1; return true; }
        if (c == '=') { op = Op.Eq; len = n == '=' ? 2 : 1; return true; }
        return false;
    }

    private static Func<BeatmapRecord, bool> TextTerm(string text)
    {
        return b =>
            Contains(b.Title, text) || Contains(b.TitleUnicode, text)
            || Contains(b.Artist, text) || Contains(b.ArtistUnicode, text)
            || Contains(b.Source, text) || Contains(b.Tags, text)
            || Contains(b.Author, text) || Contains(b.DifficultyName, text);
    }

    private static bool Contains(string? hay, string needle) =>
        !string.IsNullOrEmpty(hay) && hay.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private static Func<BeatmapRecord, bool>? BuildCondition(string attr, Op op, string value, List<string> warn)
    {
        if (Numeric.TryGetValue(attr, out var getter))
        {
            if (!TryParseNumber(attr, value, out var num))
            {
                warn.Add($"数値として解釈できない条件値: {attr}{OpText(op)}{value}(この条件は常に不一致)");
                return _ => false;
            }
            return b => CompareNum(getter(b), op, num);
        }

        if (Text.TryGetValue(attr, out var tget))
        {
            return b =>
            {
                var fields = tget(b);
                switch (op)
                {
                    case Op.Eq: return fields.Any(f => Contains(f, value));
                    case Op.Ne: return !fields.Any(f => Contains(f, value));
                    default:
                        return fields.Any(f =>
                        {
                            int c = string.Compare(f ?? "", value, StringComparison.OrdinalIgnoreCase);
                            return op switch { Op.Gt => c > 0, Op.Ge => c >= 0, Op.Lt => c < 0, _ => c <= 0 };
                        });
                }
            };
        }

        if (attr.Equals("status", StringComparison.OrdinalIgnoreCase))
        {
            int target;
            bool known = StatusValues.TryGetValue(value.Trim(), out target) || int.TryParse(value, out target);
            if (!known)
            {
                warn.Add($"未知のステータス値: {value}(この条件は常に不一致)");
                return _ => false;
            }
            return b =>
            {
                int v = b.StatusValue < -3 ? -3 : b.StatusValue;
                if (op == Op.Eq || op == Op.Ne)
                {
                    bool eq = v == target
                        || (target == -3 && StatusInfo.GroupName(v) == "Unknown" && v != 2); // unknown/none
                    return op == Op.Eq ? eq : !eq;
                }
                return op switch { Op.Gt => v > target, Op.Ge => v >= target, Op.Lt => v < target, _ => v <= target };
            };
        }

        return null;
    }

    private static string OpText(Op op) => op switch
    {
        Op.Eq => "=", Op.Ne => "!=", Op.Gt => ">", Op.Ge => ">=", Op.Lt => "<", _ => "<=",
    };

    private static bool CompareNum(double a, Op op, double b)
    {
        const double eps = 0.005;
        return op switch
        {
            Op.Eq => Math.Abs(a - b) < eps,
            Op.Ne => Math.Abs(a - b) >= eps,
            Op.Gt => a > b,
            Op.Ge => a >= b - 1e-9,
            Op.Lt => a < b,
            _ => a <= b + 1e-9,
        };
    }

    private static bool TryParseNumber(string attr, string raw, out double value)
    {
        value = 0;
        var v = raw.Trim();
        if (v.Length == 0) return false;

        if (attr.Equals("length", StringComparison.OrdinalIgnoreCase))
        {
            // mm:ss
            if (v.Contains(':'))
            {
                var parts = v.Split(':');
                double total = 0;
                foreach (var p in parts)
                {
                    if (!double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) return false;
                    total = total * 60 + x;
                }
                value = total;
                return true;
            }
            double mul = 1;
            char last = char.ToLowerInvariant(v[^1]);
            if (last == 's') { v = v[..^1]; }
            else if (last == 'm') { mul = 60; v = v[..^1]; }
            else if (last == 'h') { mul = 3600; v = v[..^1]; }
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return false;
            value = n * mul;
            return true;
        }
        return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
