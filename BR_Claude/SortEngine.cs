using System.Text;
using BeatmapRespacer.Data;

namespace BeatmapRespacer.Logic;

/// <summary>五十音 / ローマ字 / 難易度 / コレクション順ソート。</summary>
public static class SortEngine
{
    // ------------------------------------------------------------------
    // ソートキー
    // ------------------------------------------------------------------

    private const int GSymbol = 0, GDigit = 1, GLatin = 2, GKana = 3, GOther = 4;

    /// <summary>五十音順: 記号 → 英数字 → あ〜ん → その他(漢字など)。カタカナはひらがな扱い、濁点・小書きは無視して比較。</summary>
    public static int[] GojuonKey(string? s) => BuildKey(s, true);

    /// <summary>英語も五十音順: 英語・ローマ字部分を発音ベースのひらがな読みに変換した上で五十音比較。</summary>
    public static int[] GojuonEnKey(string? s)
    {
        if (string.IsNullOrEmpty(s)) return Array.Empty<int>();
        string converted = EnglishToKanaConverter.ConvertLatinSegmentsToHiragana(s.Normalize(NormalizationForm.FormKC));
        return BuildKey(converted, true);
    }

    /// <summary>ローマ字順: 記号 → 数字 → A-Z → その他。</summary>
    public static int[] RomajiKey(string? s) => BuildKey(s, false);

    private static int[] BuildKey(string? s, bool kana)
    {
        var list = new List<int>();
        if (string.IsNullOrEmpty(s)) return list.ToArray();
        var norm = s.Normalize(NormalizationForm.FormKC);
        foreach (var raw in norm)
        {
            char ch = raw;
            if (kana)
            {
                if (ch >= '\u30A1' && ch <= '\u30F6') ch = (char)(ch - 0x60); // カタカナ→ひらがな
                if (ch == '\u30FC') continue;                                 // 長音は無視
                if (ch >= '\u3041' && ch <= '\u3096')
                {
                    ch = StripKana(ch);
                    list.Add(Pack(GKana, ch));
                    continue;
                }
            }

            if (char.IsDigit(ch)) list.Add(Pack(GDigit, ch));
            else if (ch < 0x250 && char.IsLetter(ch)) list.Add(Pack(GLatin, char.ToLowerInvariant(ch)));
            else if (char.IsWhiteSpace(ch) || char.IsPunctuation(ch) || char.IsSymbol(ch) || char.IsControl(ch))
                list.Add(Pack(GSymbol, ch));
            else list.Add(Pack(kana ? GOther : GKana, ch));
        }
        return list.ToArray();
    }

    private static int Pack(int group, char c) => (group << 16) | c;

    private static char StripKana(char ch)
    {
        switch (ch)
        {
            case 'ぁ': return 'あ';
            case 'ぃ': return 'い';
            case 'ぅ': return 'う';
            case 'ぇ': return 'え';
            case 'ぉ': return 'お';
            case 'っ': return 'つ';
            case 'ゃ': return 'や';
            case 'ゅ': return 'ゆ';
            case 'ょ': return 'よ';
            case 'ゎ': return 'わ';
        }
        var d = ch.ToString().Normalize(NormalizationForm.FormD);
        return d.Length > 0 ? d[0] : ch;
    }

    private static int CompareKeys(int[] a, int[] b)
    {
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++)
        {
            if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
        }
        return a.Length.CompareTo(b.Length);
    }

    // ------------------------------------------------------------------
    // 譜面ソート
    // ------------------------------------------------------------------

    public static Comparison<BeatmapRecord> Comparer(string key)
    {
        bool desc = key.EndsWith("_desc", StringComparison.OrdinalIgnoreCase);
        string kind = key.Replace("_asc", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("_desc", "", StringComparison.OrdinalIgnoreCase)
                         .ToLowerInvariant();

        Comparison<BeatmapRecord> primary = kind switch
        {
            "gojuon" => (a, b) => CompareKeys(GojuonKey(a.SortTitleUnicode), GojuonKey(b.SortTitleUnicode)),
            "gojuon_en" or "gojuon_english" => (a, b) => CompareKeys(GojuonEnKey(a.SortTitleUnicode), GojuonEnKey(b.SortTitleUnicode)),
            "romaji" => (a, b) => CompareKeys(RomajiKey(a.SortTitleRomaji), RomajiKey(b.SortTitleRomaji)),
            _ => (a, b) => a.StarRating.CompareTo(b.StarRating),
        };

        return (a, b) =>
        {
            int c = primary(a, b);
            if (desc) c = -c;
            if (c != 0) return c;
            // 同順位の安定化: 難易度(昇順) → 難易度名 → ファイル名
            c = a.StarRating.CompareTo(b.StarRating);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.DifficultyName, b.DifficultyName);
            if (c != 0) return c;
            return string.CompareOrdinal(a.OsuFileName, b.OsuFileName);
        };
    }

    /// <summary>collection_order の場合は並びを変えない(呼び出し側がコレクション順に作っている)。</summary>
    public static List<BeatmapRecord> SortSongs(IEnumerable<BeatmapRecord> songs, string key, string fallback = "difficulty_asc")
    {
        if (string.Equals(key, "collection_order", StringComparison.OrdinalIgnoreCase))
            key = fallback; // コレクション以外では使えないため
        var cmp = Comparer(key);
        return songs.OrderBy(x => x, Comparer<BeatmapRecord>.Create(cmp)).ToList();
    }

    /// <summary>コレクション内: collection_order ならそのまま。</summary>
    public static List<BeatmapRecord> SortCollectionSongs(List<BeatmapRecord> songsInCollectionOrder, string key)
    {
        if (string.Equals(key, "collection_order", StringComparison.OrdinalIgnoreCase))
            return songsInCollectionOrder;
        return SortSongs(songsInCollectionOrder, key);
    }

    // ------------------------------------------------------------------
    // ボックスソート
    // ------------------------------------------------------------------

    /// <summary>代表譜面のメタデータでボックスを並べる(タイトル順カテゴリー用)。</summary>
    public static List<T> SortByRepresentative<T>(IEnumerable<T> items, Func<T, BeatmapRecord> rep, string key)
    {
        var cmp = Comparer(key);
        return items.OrderBy(x => rep(x), Comparer<BeatmapRecord>.Create(cmp)).ToList();
    }

    /// <summary>文字列(コレクション名など)を五十音/英語も五十音/ローマ字で並べる。</summary>
    public static List<T> SortByName<T>(IEnumerable<T> items, Func<T, string> name, string key)
    {
        bool desc = key.EndsWith("_desc", StringComparison.OrdinalIgnoreCase);
        Func<string?, int[]> keyFn = key.StartsWith("romaji", StringComparison.OrdinalIgnoreCase)
            ? RomajiKey
            : key.StartsWith("gojuon_en", StringComparison.OrdinalIgnoreCase)
                ? GojuonEnKey
                : GojuonKey;
        var cmp = Comparer<T>.Create((a, b) =>
        {
            int c = CompareKeys(keyFn(name(a)), keyFn(name(b)));
            if (desc) c = -c;
            if (c != 0) return c;
            return string.CompareOrdinal(name(a), name(b));
        });
        return items.OrderBy(x => x, cmp).ToList();
    }
}
