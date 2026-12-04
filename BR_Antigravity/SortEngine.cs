using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace BeatmapRespacer;

public static class SortEngine
{
    private static readonly CompareInfo JaCompare = CultureInfo.GetCultureInfo("ja-JP").CompareInfo;
    private const CompareOptions JaOptions =
        CompareOptions.IgnoreCase | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    public static List<TaikoBeatmapSetInfo> SortTitleSets(
        IEnumerable<TaikoBeatmapSetInfo> sets,
        string? boxSort)
    {
        string mode = (boxSort ?? "gojuon_asc").ToLowerInvariant();
        var list = sets.ToList();

        return mode switch
        {
            "gojuon_desc" => list
                .OrderByDescending(s => BuildGojuonKey(GetGojuonSource(s.PrimaryTitleUnicode, s.PrimaryTitle)), GojuonKeyComparer.Instance)
                .ThenBy(s => s.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "gojuon_en_asc" or "gojuon_english_asc" => list
                .OrderBy(s => BuildGojuonKey(GetGojuonSource(s.PrimaryTitleUnicode, s.PrimaryTitle), convertEnglishToKana: true), GojuonKeyComparer.Instance)
                .ThenBy(s => s.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "gojuon_en_desc" or "gojuon_english_desc" => list
                .OrderByDescending(s => BuildGojuonKey(GetGojuonSource(s.PrimaryTitleUnicode, s.PrimaryTitle), convertEnglishToKana: true), GojuonKeyComparer.Instance)
                .ThenBy(s => s.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "romaji_asc" => list
                .OrderBy(s => BuildRomajiKey(GetRomajiSource(s.PrimaryTitle, s.PrimaryTitleUnicode)), RomajiKeyComparer.Instance)
                .ThenBy(s => s.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "romaji_desc" => list
                .OrderByDescending(s => BuildRomajiKey(GetRomajiSource(s.PrimaryTitle, s.PrimaryTitleUnicode)), RomajiKeyComparer.Instance)
                .ThenBy(s => s.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            _ => list // gojuon_asc
                .OrderBy(s => BuildGojuonKey(GetGojuonSource(s.PrimaryTitleUnicode, s.PrimaryTitle)), GojuonKeyComparer.Instance)
                .ThenBy(s => s.FolderName, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    public static List<OsuCollectionInfo> SortCollections(
        IEnumerable<OsuCollectionInfo> collections,
        string? boxSort)
    {
        string mode = (boxSort ?? "collection_order").ToLowerInvariant();
        var list = collections.ToList();

        return mode switch
        {
            "gojuon_asc" => list
                .OrderBy(c => BuildGojuonKey(c.Name), GojuonKeyComparer.Instance)
                .ThenBy(c => c.OrderIndex)
                .ToList(),

            "gojuon_desc" => list
                .OrderByDescending(c => BuildGojuonKey(c.Name), GojuonKeyComparer.Instance)
                .ThenBy(c => c.OrderIndex)
                .ToList(),

            "gojuon_en_asc" or "gojuon_english_asc" => list
                .OrderBy(c => BuildGojuonKey(c.Name, convertEnglishToKana: true), GojuonKeyComparer.Instance)
                .ThenBy(c => c.OrderIndex)
                .ToList(),

            "gojuon_en_desc" or "gojuon_english_desc" => list
                .OrderByDescending(c => BuildGojuonKey(c.Name, convertEnglishToKana: true), GojuonKeyComparer.Instance)
                .ThenBy(c => c.OrderIndex)
                .ToList(),

            "romaji_asc" => list
                .OrderBy(c => BuildRomajiKey(c.Name), RomajiKeyComparer.Instance)
                .ThenBy(c => c.OrderIndex)
                .ToList(),

            "romaji_desc" => list
                .OrderByDescending(c => BuildRomajiKey(c.Name), RomajiKeyComparer.Instance)
                .ThenBy(c => c.OrderIndex)
                .ToList(),

            _ => list.OrderBy(c => c.OrderIndex).ToList() // collection_order
        };
    }

    public static List<TaikoBeatmapInfo> SortBeatmaps(
        IEnumerable<TaikoBeatmapInfo> beatmaps,
        string? songSort)
    {
        string mode = (songSort ?? "difficulty_asc").ToLowerInvariant();
        var list = beatmaps.ToList();

        return mode switch
        {
            "collection_order" => list, // 呼び出し元で既にコレクション順に並んでいる前提

            "difficulty_desc" => list
                .OrderByDescending(b => b.StarRating)
                .ThenBy(b => BuildGojuonKey(GetGojuonSource(b.TitleUnicode, b.Title)), GojuonKeyComparer.Instance)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "gojuon_asc" => list
                .OrderBy(b => BuildGojuonKey(GetGojuonSource(b.TitleUnicode, b.Title)), GojuonKeyComparer.Instance)
                .ThenBy(b => b.StarRating)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "gojuon_desc" => list
                .OrderByDescending(b => BuildGojuonKey(GetGojuonSource(b.TitleUnicode, b.Title)), GojuonKeyComparer.Instance)
                .ThenBy(b => b.StarRating)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "gojuon_en_asc" or "gojuon_english_asc" => list
                .OrderBy(b => BuildGojuonKey(GetGojuonSource(b.TitleUnicode, b.Title), convertEnglishToKana: true), GojuonKeyComparer.Instance)
                .ThenBy(b => b.StarRating)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "gojuon_en_desc" or "gojuon_english_desc" => list
                .OrderByDescending(b => BuildGojuonKey(GetGojuonSource(b.TitleUnicode, b.Title), convertEnglishToKana: true), GojuonKeyComparer.Instance)
                .ThenBy(b => b.StarRating)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "romaji_asc" => list
                .OrderBy(b => BuildRomajiKey(GetRomajiSource(b.Title, b.TitleUnicode)), RomajiKeyComparer.Instance)
                .ThenBy(b => b.StarRating)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            "romaji_desc" => list
                .OrderByDescending(b => BuildRomajiKey(GetRomajiSource(b.Title, b.TitleUnicode)), RomajiKeyComparer.Instance)
                .ThenBy(b => b.StarRating)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            _ => list // difficulty_asc
                .OrderBy(b => b.StarRating)
                .ThenBy(b => BuildGojuonKey(GetGojuonSource(b.TitleUnicode, b.Title)), GojuonKeyComparer.Instance)
                .ThenBy(b => b.OsuFileName, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    private static string GetGojuonSource(string? titleUnicode, string? title) =>
        !string.IsNullOrWhiteSpace(titleUnicode) ? titleUnicode.Trim() : (title?.Trim() ?? "");

    private static string GetRomajiSource(string? title, string? titleUnicode) =>
        !string.IsNullOrWhiteSpace(title) ? title.Trim() : (titleUnicode?.Trim() ?? "");

    // ========================================================================
    // 五十音順キー: 記号 (0) → 英数字 [0-9, A-Z] (1, 2) → あ〜ん (3) → その他 (4)
    // ========================================================================

    private readonly record struct GojuonKey(int FirstBucket, string PhoneticNormalized, string OriginalNormalized);

    private static GojuonKey BuildGojuonKey(string raw, bool convertEnglishToKana = false)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new GojuonKey(5, "", "");
        }

        string widthNorm = NormalizeHalfWidthAscii(raw);
        string phonetic = NormalizeHalfWidthAscii(JapanesePhoneticHelper.ToHiraganaReading(widthNorm));
        if (convertEnglishToKana)
        {
            phonetic = EnglishToKanaConverter.ConvertLatinSegmentsToHiragana(phonetic);
        }
        string hiraNorm = KatakanaToHiragana(phonetic);

        int bucket = ClassifyGojuonChar(hiraNorm[0]);
        return new GojuonKey(bucket, hiraNorm, widthNorm);
    }

    private static int ClassifyGojuonChar(char c)
    {
        if (c is >= '0' and <= '9') return 1; // 数字
        if (c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')) return 2; // 英字
        if (IsKanaOrChoon(c)) return 3; // あ〜ん
        if (IsSymbolOrPunctuation(c)) return 0; // 記号
        return 4; // その他文字
    }

    private sealed class GojuonKeyComparer : IComparer<GojuonKey>
    {
        public static readonly GojuonKeyComparer Instance = new();

        public int Compare(GojuonKey x, GojuonKey y)
        {
            int cmpBucket = x.FirstBucket.CompareTo(y.FirstBucket);
            if (cmpBucket != 0) return cmpBucket;

            int minLen = Math.Min(x.PhoneticNormalized.Length, y.PhoneticNormalized.Length);
            for (int i = 0; i < minLen; i++)
            {
                char cx = x.PhoneticNormalized[i];
                char cy = y.PhoneticNormalized[i];
                if (cx == cy) continue;

                int bx = ClassifyGojuonChar(cx);
                int by = ClassifyGojuonChar(cy);
                if (bx != by) return bx.CompareTo(by);

                if (bx is 0 or 1 or 2)
                {
                    int ci = char.ToUpperInvariant(cx).CompareTo(char.ToUpperInvariant(cy));
                    if (ci != 0) return ci;
                }
                else
                {
                    int cj = JaCompare.Compare(
                        x.PhoneticNormalized, i, 1,
                        y.PhoneticNormalized, i, 1,
                        JaOptions);
                    if (cj != 0) return cj;
                }
            }

            int cmpAll = JaCompare.Compare(x.PhoneticNormalized, y.PhoneticNormalized, JaOptions);
            if (cmpAll != 0) return cmpAll;

            return JaCompare.Compare(x.OriginalNormalized, y.OriginalNormalized, JaOptions);
        }
    }

    // ========================================================================
    // ローマ字順キー: 記号 (0) → 数字 [0-9] (1) → A-Z (2) → その他 (3)
    // ========================================================================

    private readonly record struct RomajiKey(int FirstBucket, string Normalized);

    private static RomajiKey BuildRomajiKey(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new RomajiKey(4, "");
        }

        string norm = NormalizeHalfWidthAscii(raw);
        int bucket = ClassifyRomajiChar(norm[0]);
        return new RomajiKey(bucket, norm);
    }

    private static int ClassifyRomajiChar(char c)
    {
        if (c is >= '0' and <= '9') return 1; // 数字
        if (c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z')) return 2; // A-Z
        if (IsSymbolOrPunctuation(c)) return 0; // 記号
        return 3; // その他
    }

    private sealed class RomajiKeyComparer : IComparer<RomajiKey>
    {
        public static readonly RomajiKeyComparer Instance = new();

        public int Compare(RomajiKey x, RomajiKey y)
        {
            int cmpBucket = x.FirstBucket.CompareTo(y.FirstBucket);
            if (cmpBucket != 0) return cmpBucket;

            int minLen = Math.Min(x.Normalized.Length, y.Normalized.Length);
            for (int i = 0; i < minLen; i++)
            {
                char cx = x.Normalized[i];
                char cy = y.Normalized[i];
                if (cx == cy) continue;

                int bx = ClassifyRomajiChar(cx);
                int by = ClassifyRomajiChar(cy);
                if (bx != by) return bx.CompareTo(by);

                char ux = char.ToUpperInvariant(cx);
                char uy = char.ToUpperInvariant(cy);
                if (ux != uy) return ux.CompareTo(uy);
            }

            return x.Normalized.Length.CompareTo(y.Normalized.Length);
        }
    }

    private static bool IsKanaOrChoon(char c) =>
        (c >= '\u3041' && c <= '\u309F') || // ひらがな
        (c >= '\u30A1' && c <= '\u30FF') || // カタカナ
        c == '\u30FC';                      // 長音符 ー

    private static bool IsSymbolOrPunctuation(char c)
    {
        if (c <= 0x7F)
        {
            return !char.IsLetterOrDigit(c);
        }
        if (IsKanaOrChoon(c)) return false;
        var cat = CharUnicodeInfo.GetUnicodeCategory(c);
        return cat is UnicodeCategory.ConnectorPunctuation
            or UnicodeCategory.DashPunctuation
            or UnicodeCategory.OpenPunctuation
            or UnicodeCategory.ClosePunctuation
            or UnicodeCategory.InitialQuotePunctuation
            or UnicodeCategory.FinalQuotePunctuation
            or UnicodeCategory.OtherPunctuation
            or UnicodeCategory.MathSymbol
            or UnicodeCategory.CurrencySymbol
            or UnicodeCategory.ModifierSymbol
            or UnicodeCategory.OtherSymbol
            or UnicodeCategory.SpaceSeparator;
    }

    private static string NormalizeHalfWidthAscii(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            // 全角ASCII (！〜～) を半角に変換、全角スペースを半角スペースに変換
            if (c >= '\uFF01' && c <= '\uFF5E')
            {
                sb.Append((char)(c - 0xFEE0));
            }
            else if (c == '\u3000')
            {
                sb.Append(' ');
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private static string KatakanaToHiragana(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            if (c >= '\u30A1' && c <= '\u30F6')
            {
                sb.Append((char)(c - 0x0060));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    // ========================================================================
    // Windows MSIME.Japan (IFELanguage) による漢字→ひらがな読み取得ヘルパー
    // ========================================================================

    private static class JapanesePhoneticHelper
    {
        private static readonly ConcurrentDictionary<string, string> ReadingCache = new(StringComparer.Ordinal);
        private static readonly BlockingCollection<(string Input, TaskCompletionSource<string> Tcs)> Queue = new();
        private static readonly Lazy<bool> WorkerInitialized = new(StartStaWorker, isThreadSafe: true);

        public static string ToHiraganaReading(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || !ContainsCjkIdeograph(text))
            {
                return text;
            }

            if (ReadingCache.TryGetValue(text, out string? cached))
            {
                return cached;
            }

            if (!WorkerInitialized.Value)
            {
                return text;
            }

            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Queue.Add((text, tcs));
            string resolved = tcs.Task.GetAwaiter().GetResult();
            ReadingCache.TryAdd(text, resolved);
            return resolved;
        }

        private static bool ContainsCjkIdeograph(string s)
        {
            foreach (char c in s)
            {
                if ((c >= '\u4E00' && c <= '\u9FFF') ||
                    (c >= '\u3400' && c <= '\u4DBF') ||
                    c == '\u3005') // 々
                {
                    return true;
                }
            }
            return false;
        }

        private static bool StartStaWorker()
        {
            var readyTcs = new TaskCompletionSource<bool>();
            var thread = new Thread(() =>
            {
                IFELanguage? ime = null;
                bool opened = false;
                try
                {
                    Type? imeType = Type.GetTypeFromProgID("MSIME.Japan");
                    if (imeType != null)
                    {
                        ime = Activator.CreateInstance(imeType) as IFELanguage;
                        if (ime != null && ime.Open() == 0)
                        {
                            opened = true;
                        }
                    }
                }
                catch
                {
                    opened = false;
                }

                readyTcs.TrySetResult(opened);
                if (!opened || ime == null)
                {
                    return;
                }

                try
                {
                    const uint FELANG_REQ_REV = 0x00030000;
                    const uint FELANG_CMODE_HIRAGANAOUT = 0x00000000;

                    foreach (var (input, tcs) in Queue.GetConsumingEnumerable())
                    {
                        string output = input;
                        try
                        {
                            int hr = ime.GetJMorphResult(
                                FELANG_REQ_REV,
                                FELANG_CMODE_HIRAGANAOUT,
                                input.Length,
                                input,
                                IntPtr.Zero,
                                out IntPtr pResult);

                            if (hr == 0 && pResult != IntPtr.Zero)
                            {
                                try
                                {
                                    MORRSLT morph = Marshal.PtrToStructure<MORRSLT>(pResult);
                                    if (morph.pwchOutput != IntPtr.Zero && morph.cchOutput > 0)
                                    {
                                        string? converted = Marshal.PtrToStringUni(morph.pwchOutput, morph.cchOutput);
                                        if (!string.IsNullOrEmpty(converted))
                                        {
                                            output = converted;
                                        }
                                    }
                                }
                                finally
                                {
                                    Marshal.FreeCoTaskMem(pResult);
                                }
                            }
                        }
                        catch
                        {
                            output = input;
                        }

                        tcs.TrySetResult(output);
                    }
                }
                finally
                {
                    try { ime.Close(); } catch { }
                    try { Marshal.ReleaseComObject(ime); } catch { }
                }
            })
            {
                IsBackground = true,
                Name = "BeatmapRespacer_IME_STA"
            };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return readyTcs.Task.GetAwaiter().GetResult();
        }

        [ComImport]
        [Guid("019F7152-E6DB-11D0-83C3-00C04FDDB82E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFELanguage
        {
            [PreserveSig]
            int Open();

            [PreserveSig]
            int Close();

            [PreserveSig]
            int GetJMorphResult(
                uint dwRequest,
                uint dwCMode,
                int cwchInput,
                [MarshalAs(UnmanagedType.LPWStr)] string pwchInput,
                IntPtr pfCInfo,
                out IntPtr ppResult);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct MORRSLT
        {
            public uint dwSize;
            public IntPtr pwchOutput;
            public ushort cchOutput;
        }
    }
}
