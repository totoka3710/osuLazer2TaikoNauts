using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BeatmapRespacer;

public static class QueryFilterEngine
{
    private static readonly Regex ConditionRegex = new(
        @"^(?<key>[A-Za-z0-9_.]+)(?<op>>=|<=|!=|=|>|<)(?<val>.*)$",
        RegexOptions.Compiled);

    private enum CompareOp
    {
        Eq,
        Neq,
        Gt,
        Gte,
        Lt,
        Lte
    }

    private sealed record RawToken(string Text, bool WasQuotedPhrase);

    private abstract record TermPredicate
    {
        public abstract bool Matches(TaikoBeatmapInfo bm);
        public virtual bool IsStarRatingCondition => false;
    }

    private sealed record FreeWordPredicate(string Word) : TermPredicate
    {
        public override bool Matches(TaikoBeatmapInfo bm)
        {
            if (string.IsNullOrEmpty(Word)) return true;
            return ContainsIgnoreCase(bm.Title, Word)
                   || ContainsIgnoreCase(bm.TitleUnicode, Word)
                   || ContainsIgnoreCase(bm.Artist, Word)
                   || ContainsIgnoreCase(bm.ArtistUnicode, Word)
                   || ContainsIgnoreCase(bm.Source, Word)
                   || ContainsIgnoreCase(bm.Tags, Word)
                   || bm.UserTags.Any(t => ContainsIgnoreCase(t, Word))
                   || ContainsIgnoreCase(bm.Creator, Word)
                   || ContainsIgnoreCase(bm.DifficultyName, Word);
        }
    }

    private sealed record NumericPredicate(
        Func<TaikoBeatmapInfo, double> Selector,
        CompareOp Op,
        double Target,
        bool IsStar) : TermPredicate
    {
        public override bool IsStarRatingCondition => IsStar;

        public override bool Matches(TaikoBeatmapInfo bm)
        {
            double actual = Selector(bm);
            const double eps = 1e-6;
            return Op switch
            {
                CompareOp.Eq => Math.Abs(actual - Target) <= 1e-4,
                CompareOp.Neq => Math.Abs(actual - Target) > 1e-4,
                CompareOp.Gt => actual > Target + eps,
                CompareOp.Gte => actual >= Target - eps,
                CompareOp.Lt => actual < Target - eps,
                CompareOp.Lte => actual <= Target + eps,
                _ => false
            };
        }
    }

    private sealed record StringFieldPredicate(
        Func<TaikoBeatmapInfo, IEnumerable<string>> Selector,
        CompareOp Op,
        string Target) : TermPredicate
    {
        public override bool Matches(TaikoBeatmapInfo bm)
        {
            var values = Selector(bm).Where(v => v != null).ToList();
            if (values.Count == 0)
            {
                return Op == CompareOp.Neq && !string.IsNullOrEmpty(Target);
            }

            return Op switch
            {
                CompareOp.Eq => values.Any(v => ContainsIgnoreCase(v, Target)),
                CompareOp.Neq => values.All(v => !ContainsIgnoreCase(v, Target)),
                CompareOp.Gt => values.Any(v => string.Compare(v, Target, StringComparison.OrdinalIgnoreCase) > 0),
                CompareOp.Gte => values.Any(v => string.Compare(v, Target, StringComparison.OrdinalIgnoreCase) >= 0),
                CompareOp.Lt => values.Any(v => string.Compare(v, Target, StringComparison.OrdinalIgnoreCase) < 0),
                CompareOp.Lte => values.Any(v => string.Compare(v, Target, StringComparison.OrdinalIgnoreCase) <= 0),
                _ => false
            };
        }
    }

    private sealed record StatusPredicate(CompareOp Op, string RawValue) : TermPredicate
    {
        public override bool Matches(TaikoBeatmapInfo bm)
        {
            if (int.TryParse(RawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numTarget))
            {
                return Op switch
                {
                    CompareOp.Eq => bm.Status == numTarget,
                    CompareOp.Neq => bm.Status != numTarget,
                    CompareOp.Gt => bm.Status > numTarget,
                    CompareOp.Gte => bm.Status >= numTarget,
                    CompareOp.Lt => bm.Status < numTarget,
                    CompareOp.Lte => bm.Status <= numTarget,
                    _ => false
                };
            }

            int? mappedTarget = TryParseStatusKeyword(RawValue);
            if (mappedTarget.HasValue)
            {
                if (mappedTarget.Value == -999)
                {
                    bool isUnknown = bm.Status is not (1 or 3 or 4 or 0 or -1 or -2);
                    return Op switch
                    {
                        CompareOp.Eq => isUnknown,
                        CompareOp.Neq => !isUnknown,
                        _ => false
                    };
                }

                return Op switch
                {
                    CompareOp.Eq => bm.Status == mappedTarget.Value,
                    CompareOp.Neq => bm.Status != mappedTarget.Value,
                    CompareOp.Gt => bm.Status > mappedTarget.Value,
                    CompareOp.Gte => bm.Status >= mappedTarget.Value,
                    CompareOp.Lt => bm.Status < mappedTarget.Value,
                    CompareOp.Lte => bm.Status <= mappedTarget.Value,
                    _ => false
                };
            }

            string statusName = ColorAndTextFormatter.GetStatusDisplayName(bm.Status);
            return Op switch
            {
                CompareOp.Eq => ContainsIgnoreCase(statusName, RawValue),
                CompareOp.Neq => !ContainsIgnoreCase(statusName, RawValue),
                _ => false
            };
        }

        private static int? TryParseStatusKeyword(string text)
        {
            return text.Trim().ToLowerInvariant() switch
            {
                "ranked" or "r" => 1,
                "approved" or "a" => 2,
                "qualified" or "q" => 3,
                "loved" or "l" => 4,
                "pending" or "p" => 0,
                "wip" or "w" => -1,
                "graveyard" or "g" => -2,
                "unknown" or "none" or "n" => -999,
                _ => null
            };
        }
    }

    public static List<TaikoBeatmapInfo> FilterBeatmaps(
        IEnumerable<TaikoBeatmapInfo> source,
        CustomFolderConfig folderConfig)
    {
        var andGroups = ParseQueryIntoAndOfOrGroups(folderConfig.SearchQuery ?? "", out bool hasQueryStarCondition);

        // 難易度入力欄とワード入力欄の両方に難易度条件がある場合、ワード入力欄の指定を優先する
        double? effectiveMinStar = hasQueryStarCondition ? null : folderConfig.MinStar;
        double? effectiveMaxStar = hasQueryStarCondition ? null : folderConfig.MaxStar;

        var result = new List<TaikoBeatmapInfo>();
        foreach (var bm in source)
        {
            if (effectiveMinStar.HasValue && bm.StarRating < effectiveMinStar.Value - 1e-6)
            {
                continue;
            }
            if (effectiveMaxStar.HasValue && bm.StarRating > effectiveMaxStar.Value + 1e-6)
            {
                continue;
            }

            bool matchedAllGroups = true;
            foreach (var orGroup in andGroups)
            {
                bool matchedAnyInOr = false;
                foreach (var predicate in orGroup)
                {
                    if (predicate.Matches(bm))
                    {
                        matchedAnyInOr = true;
                        break;
                    }
                }

                if (!matchedAnyInOr)
                {
                    matchedAllGroups = false;
                    break;
                }
            }

            if (matchedAllGroups)
            {
                result.Add(bm);
            }
        }

        return result;
    }

    private static List<List<TermPredicate>> ParseQueryIntoAndOfOrGroups(string query, out bool hasStarRatingCondition)
    {
        hasStarRatingCondition = false;
        var andGroups = new List<List<TermPredicate>>();
        var rawTokens = Tokenize(query);
        if (rawTokens.Count == 0)
        {
            return andGroups;
        }

        List<TermPredicate>? currentOrGroup = null;
        bool expectOrRightOperand = false;

        foreach (var token in rawTokens)
        {
            // ダブルクォーテーション外の大文字 "OR" は論理和演算子（ANDより優先）
            if (!token.WasQuotedPhrase && token.Text == "OR")
            {
                if (currentOrGroup != null && currentOrGroup.Count > 0)
                {
                    expectOrRightOperand = true;
                }
                continue;
            }

            var predicate = BuildPredicate(token);
            if (predicate.IsStarRatingCondition)
            {
                hasStarRatingCondition = true;
            }

            if (expectOrRightOperand && currentOrGroup != null)
            {
                currentOrGroup.Add(predicate);
                expectOrRightOperand = false;
            }
            else
            {
                currentOrGroup = new List<TermPredicate> { predicate };
                andGroups.Add(currentOrGroup);
                expectOrRightOperand = false;
            }
        }

        return andGroups;
    }

    private static List<RawToken> Tokenize(string input)
    {
        var tokens = new List<RawToken>();
        int i = 0;
        int n = input.Length;

        while (i < n)
        {
            while (i < n && char.IsWhiteSpace(input[i]))
            {
                i++;
            }
            if (i >= n) break;

            // トークン先頭が '"' の場合はフレーズ検索（条件指定検索を無効化）
            if (input[i] == '"')
            {
                i++; // 開き '"' をスキップ
                var sb = new StringBuilder();
                while (i < n && input[i] != '"')
                {
                    sb.Append(input[i++]);
                }
                if (i < n && input[i] == '"')
                {
                    i++; // 閉じ '"' をスキップ
                }
                if (sb.Length > 0)
                {
                    tokens.Add(new RawToken(sb.ToString(), WasQuotedPhrase: true));
                }
            }
            else
            {
                // 通常のトークン（途中に artist="Minato Aqua" や BPM>="200" のような引用符を含む場合に対応）
                var sb = new StringBuilder();
                bool inValueQuotes = false;
                while (i < n)
                {
                    char c = input[i];
                    if (!inValueQuotes && char.IsWhiteSpace(c))
                    {
                        break;
                    }
                    if (c == '"')
                    {
                        inValueQuotes = !inValueQuotes;
                        sb.Append(c);
                        i++;
                        continue;
                    }
                    sb.Append(c);
                    i++;
                }

                if (sb.Length > 0)
                {
                    tokens.Add(new RawToken(sb.ToString(), WasQuotedPhrase: false));
                }
            }
        }

        return tokens;
    }

    private static TermPredicate BuildPredicate(RawToken token)
    {
        // ダブルクォーテーション内では条件指定検索を無効とする
        if (token.WasQuotedPhrase)
        {
            return new FreeWordPredicate(token.Text);
        }

        var match = ConditionRegex.Match(token.Text);
        if (!match.Success)
        {
            return new FreeWordPredicate(Unquote(token.Text));
        }

        string rawKey = match.Groups["key"].Value;
        string opStr = match.Groups["op"].Value;
        string valStr = Unquote(match.Groups["val"].Value);

        CompareOp op = opStr switch
        {
            "=" => CompareOp.Eq,
            "!=" => CompareOp.Neq,
            ">" => CompareOp.Gt,
            ">=" => CompareOp.Gte,
            "<" => CompareOp.Lt,
            "<=" => CompareOp.Lte,
            _ => CompareOp.Eq
        };

        string key = rawKey.ToLowerInvariant();

        switch (key)
        {
            case "starrating":
            case "star":
            case "stars":
            case "sr":
                if (TryParseDouble(valStr, out double starVal))
                {
                    return new NumericPredicate(b => b.StarRating, op, starVal, IsStar: true);
                }
                break;

            case "bpm":
                if (TryParseDouble(valStr, out double bpmVal))
                {
                    return new NumericPredicate(b => b.Bpm, op, bpmVal, IsStar: false);
                }
                break;

            case "overalldifficulty":
            case "difficulty.overalldifficulty":
            case "od":
                if (TryParseDouble(valStr, out double odVal))
                {
                    return new NumericPredicate(b => b.OverallDifficulty, op, odVal, IsStar: false);
                }
                break;

            case "approachrate":
            case "difficulty.approachrate":
            case "ar":
                if (TryParseDouble(valStr, out double arVal))
                {
                    return new NumericPredicate(b => b.ApproachRate, op, arVal, IsStar: false);
                }
                break;

            case "circlesize":
            case "difficulty.circlesize":
            case "cs":
            case "keys":
                if (TryParseDouble(valStr, out double csVal))
                {
                    return new NumericPredicate(b => b.CircleSize, op, csVal, IsStar: false);
                }
                break;

            case "drainrate":
            case "difficulty.drainrate":
            case "hp":
            case "drain":
                if (TryParseDouble(valStr, out double hpVal))
                {
                    return new NumericPredicate(b => b.DrainRate, op, hpVal, IsStar: false);
                }
                break;

            case "slidermultiplier":
            case "difficulty.slidermultiplier":
            case "sv":
                if (TryParseDouble(valStr, out double svVal))
                {
                    return new NumericPredicate(b => b.SliderMultiplier, op, svVal, IsStar: false);
                }
                break;

            case "slidertickrate":
            case "difficulty.slidertickrate":
                if (TryParseDouble(valStr, out double trVal))
                {
                    return new NumericPredicate(b => b.SliderTickRate, op, trVal, IsStar: false);
                }
                break;

            case "length":
                if (TryParseLengthSeconds(valStr, out double lengthSec))
                {
                    return new NumericPredicate(b => b.LengthMs / 1000.0, op, lengthSec, IsStar: false);
                }
                break;

            case "beatdivisor":
            case "divisor":
                if (TryParseDouble(valStr, out double divVal))
                {
                    return new NumericPredicate(b => b.BeatDivisor, op, divVal, IsStar: false);
                }
                break;

            case "previewtime":
            case "metadata.previewtime":
                if (TryParseDouble(valStr, out double prevVal))
                {
                    return new NumericPredicate(b => b.PreviewTime, op, prevVal, IsStar: false);
                }
                break;

            case "onlineid":
            case "id":
                if (TryParseDouble(valStr, out double idVal))
                {
                    return new NumericPredicate(b => b.OnlineId, op, idVal, IsStar: false);
                }
                break;

            case "setonlineid":
            case "beatmapset.onlineid":
            case "setid":
                if (TryParseDouble(valStr, out double setIdVal))
                {
                    return new NumericPredicate(b => b.SetOnlineId, op, setIdVal, IsStar: false);
                }
                break;

            case "totalobjectcount":
            case "objects":
                if (TryParseDouble(valStr, out double objVal))
                {
                    return new NumericPredicate(b => b.TotalObjectCount, op, objVal, IsStar: false);
                }
                break;

            case "endtimeobjectcount":
                if (TryParseDouble(valStr, out double endObjVal))
                {
                    return new NumericPredicate(b => b.EndTimeObjectCount, op, endObjVal, IsStar: false);
                }
                break;

            case "status":
            case "beatmapset.status":
                return new StatusPredicate(op, valStr);

            case "title":
            case "metadata.title":
                return new StringFieldPredicate(b => new[] { b.Title, b.TitleUnicode }, op, valStr);

            case "titleunicode":
            case "metadata.titleunicode":
                return new StringFieldPredicate(b => new[] { b.TitleUnicode }, op, valStr);

            case "artist":
            case "metadata.artist":
                return new StringFieldPredicate(b => new[] { b.Artist, b.ArtistUnicode }, op, valStr);

            case "artistunicode":
            case "metadata.artistunicode":
                return new StringFieldPredicate(b => new[] { b.ArtistUnicode }, op, valStr);

            case "creator":
            case "mapper":
            case "author":
            case "username":
            case "author.username":
            case "metadata.author.username":
                return new StringFieldPredicate(b => new[] { b.Creator }, op, valStr);

            case "source":
            case "metadata.source":
                return new StringFieldPredicate(b => new[] { b.Source }, op, valStr);

            case "tag":
            case "tags":
            case "usertags":
            case "metadata.tags":
                return new StringFieldPredicate(b => b.UserTags.Append(b.Tags), op, valStr);

            case "diff":
            case "difficulty":
            case "difficultyname":
            case "version":
                return new StringFieldPredicate(b => new[] { b.DifficultyName }, op, valStr);
        }

        // 未定義の属性名だった場合はトークン全体をフリーワードとして扱う
        return new FreeWordPredicate(token.Text.Replace("\"", ""));
    }

    private static string Unquote(string s)
    {
        if (s.Length >= 2 && s[0] == '"' && s[^1] == '"')
        {
            return s[1..^1];
        }
        return s;
    }

    private static bool TryParseDouble(string s, out double value) =>
        double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static bool TryParseLengthSeconds(string s, out double seconds)
    {
        seconds = 0;
        string text = s.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(text)) return false;

        // mm:ss または hh:mm:ss 形式
        if (text.Contains(':'))
        {
            var parts = text.Split(':');
            if (parts.Length == 2
                && TryParseDouble(parts[0], out double mm)
                && TryParseDouble(parts[1], out double ss))
            {
                seconds = mm * 60.0 + ss;
                return true;
            }
            if (parts.Length == 3
                && TryParseDouble(parts[0], out double hh)
                && TryParseDouble(parts[1], out double m2)
                && TryParseDouble(parts[2], out double s2))
            {
                seconds = hh * 3600.0 + m2 * 60.0 + s2;
                return true;
            }
            return false;
        }

        if (text.EndsWith("ms", StringComparison.Ordinal) && TryParseDouble(text[..^2], out double ms))
        {
            seconds = ms / 1000.0;
            return true;
        }
        if (text.EndsWith('s') && TryParseDouble(text[..^1], out double sec))
        {
            seconds = sec;
            return true;
        }
        if (text.EndsWith('m') && TryParseDouble(text[..^1], out double min))
        {
            seconds = min * 60.0;
            return true;
        }
        if (text.EndsWith('h') && TryParseDouble(text[..^1], out double hr))
        {
            seconds = hr * 3600.0;
            return true;
        }

        return TryParseDouble(text, out seconds);
    }

    private static bool ContainsIgnoreCase(string? haystack, string needle)
    {
        if (string.IsNullOrEmpty(haystack)) return false;
        return haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }
}
