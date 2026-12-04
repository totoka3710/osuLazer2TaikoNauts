using System.Collections.Concurrent;
using System.Drawing;
using System.Globalization;

namespace BeatmapRespacer;

public static class ColorAndTextFormatter
{
    private readonly record struct OverlayCacheEntry(DateTime LastWriteUtc, Color SampledArgb);
    private static readonly ConcurrentDictionary<string, OverlayCacheEntry> OverlaySampleCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly record struct SpectrumStop(double Star, Color Color);

    private static readonly SpectrumStop[] BoxStarSpectrum =
    {
        new(0.10, ParseColorOrDefault("#4290FB", Color.White)),
        new(1.25, ParseColorOrDefault("#4FC0FF", Color.White)),
        new(2.00, ParseColorOrDefault("#4FFFD5", Color.White)),
        new(2.50, ParseColorOrDefault("#7CFF4F", Color.White)),
        new(3.30, ParseColorOrDefault("#F6F05C", Color.White)),
        new(4.20, ParseColorOrDefault("#FF8068", Color.White)),
        new(4.90, ParseColorOrDefault("#FF4E6F", Color.White)),
        new(5.80, ParseColorOrDefault("#C645B8", Color.White)),
        new(6.70, ParseColorOrDefault("#6563DE", Color.White)),
        new(7.70, ParseColorOrDefault("#18158E", Color.White)),
        new(9.00, ParseColorOrDefault("#000000", Color.Black))
    };

    private static readonly SpectrumStop[] ForeOsuSpectrum =
    {
        new(9.00, ParseColorOrDefault("#F6F05C", Color.White)),
        new(9.90, ParseColorOrDefault("#FF8068", Color.White)),
        new(10.60, ParseColorOrDefault("#FF4E6F", Color.White)),
        new(11.50, ParseColorOrDefault("#C645B8", Color.White)),
        new(12.40, ParseColorOrDefault("#6563DE", Color.White))
    };

    /// <summary>
    /// 2.5 A. ステータス カラー
    /// </summary>
    public static string GetStatusBoxColorHex(int status) => status switch
    {
        1 => "#B0FC65",  // Ranked
        3 => "#64C9FB",  // Qualified
        4 => "#FC65A9",  // Loved
        0 => "#FCD665",  // Pending
        -1 => "#F69462", // WIP
        -2 => "#59666D", // Graveyard
        _ => "#FFFFFF"   // Approved (2) / Unknown
    };

    public static string GetStatusDisplayName(int status) => status switch
    {
        1 => "Ranked",
        2 => "Approved",
        3 => "Qualified",
        4 => "Loved",
        0 => "Pending",
        -1 => "WIP",
        -2 => "Graveyard",
        _ => "Unknown"
    };

    public static string GetStatusCategoryBucketName(int status) => status switch
    {
        1 => "Ranked",
        3 => "Qualified",
        4 => "Loved",
        0 => "Pending",
        -1 => "WIP",
        -2 => "Graveyard",
        _ => "Unknown"
    };

    /// <summary>
    /// 2.5 B. 難易度（Star Rating）カラー（単色・gamma 2.2 補間）
    /// </summary>
    public static string GetStarRatingBoxColorHex(double starRating)
    {
        if (starRating < 0.10)
        {
            return "#AAAAAA";
        }
        if (starRating >= 9.00)
        {
            return "#000000";
        }

        for (int i = 0; i < BoxStarSpectrum.Length - 1; i++)
        {
            var left = BoxStarSpectrum[i];
            var right = BoxStarSpectrum[i + 1];
            if (starRating >= left.Star && starRating < right.Star)
            {
                double t = (starRating - left.Star) / (right.Star - left.Star);
                return ToHex(InterpolateGamma22(left.Color, right.Color, t));
            }
        }

        return "#000000";
    }

    /// <summary>
    /// 2.5 B. 難易度（Star Rating）に対応する osu! 方式の #FORECOLOR
    /// </summary>
    public static string GetOsuStarForeColorHex(double starRating)
    {
        if (starRating < 6.50)
        {
            return "#000000";
        }
        if (starRating < 9.00)
        {
            return "#F6F05C";
        }
        if (starRating >= 12.40)
        {
            return "#6563DE";
        }

        for (int i = 0; i < ForeOsuSpectrum.Length - 1; i++)
        {
            var left = ForeOsuSpectrum[i];
            var right = ForeOsuSpectrum[i + 1];
            if (starRating >= left.Star && starRating < right.Star)
            {
                double t = (starRating - left.Star) / (right.Star - left.Star);
                return ToHex(InterpolateGamma22(left.Color, right.Color, t));
            }
        }

        return "#6563DE";
    }

    /// <summary>
    /// #FORECOLOR 自動計算: #BOXCOLOR の色相 H を維持し、S = 100%, L = 97% とする。
    /// #BOXCOLOR が なし の場合は #FFFFFF。
    /// </summary>
    public static string ComputeAutoForeColorHex(string? boxColorHex)
    {
        if (string.IsNullOrWhiteSpace(boxColorHex) || !TryParseHexColor(boxColorHex, out Color boxColor))
        {
            return "#FFFFFF";
        }

        var (h, _, _) = RgbToHsl(boxColor);
        return ToHex(HslToRgb(h, 1.00, 0.97));
    }

    /// <summary>
    /// #BACKCOLOR 自動計算: #BOXCOLOR の H, S を維持し、L >= 20% なら L - 20%、L < 20% なら L + 20%。
    /// #BOXCOLOR が なし の場合は #620616。
    /// </summary>
    public static string ComputeAutoBackColorHex(string? boxColorHex)
    {
        if (string.IsNullOrWhiteSpace(boxColorHex) || !TryParseHexColor(boxColorHex, out Color boxColor))
        {
            return "#620616";
        }

        var (h, s, l) = RgbToHsl(boxColor);
        double targetL = l >= 0.20 ? l - 0.20 : l + 0.20;
        return ToHex(HslToRgb(h, s, Math.Clamp(targetL, 0.0, 1.0)));
    }

    /// <summary>
    /// 「#BOXCOLOR」モード: #BOXCOLOR と同一の値を出力します（#BOXCOLOR が なし の場合は fallbackHex）。
    /// </summary>
    public static string ComputeSameAsBoxColorHex(string? boxColorHex, string fallbackHex)
    {
        if (!string.IsNullOrWhiteSpace(boxColorHex) && TryParseHexColor(boxColorHex, out Color c))
        {
            return ToHex(c);
        }
        return fallbackHex;
    }

    /// <summary>
    /// 「フチなし」モード: #BOXCOLOR の上にスキン依存オーバーレイ画像を重ねた合成色（Porter-Duff Source-Over）を算出します。
    /// </summary>
    public static string ComputeBorderlessColorHex(string? boxColorHex, string? overlayImagePath, string fallbackHex)
    {
        Color baseColor = (!string.IsNullOrWhiteSpace(boxColorHex) && TryParseHexColor(boxColorHex, out Color parsed))
            ? parsed
            : ParseColorOrDefault(fallbackHex, Color.White);

        if (!TrySampleOverlayColor(overlayImagePath, out Color overlay))
        {
            return ToHex(baseColor);
        }

        return ToHex(AlphaCompositeOver(baseColor, overlay));
    }

    /// <summary>
    /// オーバーレイ画像の中央領域から代表 RGBA 値をサンプリングします（ファイル更新日時ベースでキャッシュ）。
    /// </summary>
    public static bool TrySampleOverlayColor(string? imagePath, out Color sampledArgb)
    {
        sampledArgb = Color.Empty;
        if (string.IsNullOrWhiteSpace(imagePath)) return false;

        string trimmed = imagePath.Trim();
        if (!File.Exists(trimmed)) return false;

        try
        {
            DateTime lastWrite = File.GetLastWriteTimeUtc(trimmed);
            if (OverlaySampleCache.TryGetValue(trimmed, out var cached) && cached.LastWriteUtc == lastWrite)
            {
                sampledArgb = cached.SampledArgb;
                return true;
            }

            using var stream = new FileStream(trimmed, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var bmp = new Bitmap(stream);
            if (bmp.Width <= 0 || bmp.Height <= 0) return false;

            Color center = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
            if (center.A > 0)
            {
                sampledArgb = center;
            }
            else
            {
                // 中央ピクセルが完全透明な特殊な画像の場合は中央帯の非透明ピクセル平均を使用
                long sumA = 0, sumR = 0, sumG = 0, sumB = 0, count = 0;
                int xStart = bmp.Width / 4;
                int xEnd = Math.Max(xStart + 1, bmp.Width * 3 / 4);
                int yStart = bmp.Height / 4;
                int yEnd = Math.Max(yStart + 1, bmp.Height * 3 / 4);
                int stepX = Math.Max(1, (xEnd - xStart) / 32);
                int stepY = Math.Max(1, (yEnd - yStart) / 16);

                for (int y = yStart; y < yEnd; y += stepY)
                {
                    for (int x = xStart; x < xEnd; x += stepX)
                    {
                        Color p = bmp.GetPixel(x, y);
                        if (p.A > 0)
                        {
                            sumA += p.A;
                            sumR += p.R;
                            sumG += p.G;
                            sumB += p.B;
                            count++;
                        }
                    }
                }

                if (count == 0) return false;
                sampledArgb = Color.FromArgb(
                    (int)Math.Round((double)sumA / count),
                    (int)Math.Round((double)sumR / count),
                    (int)Math.Round((double)sumG / count),
                    (int)Math.Round((double)sumB / count));
            }

            OverlaySampleCache[trimmed] = new OverlayCacheEntry(lastWrite, sampledArgb);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static Color AlphaCompositeOver(Color background, Color foreground)
    {
        double a = foreground.A / 255.0;
        double inv = 1.0 - a;
        int r = Math.Clamp((int)Math.Round(foreground.R * a + background.R * inv), 0, 255);
        int g = Math.Clamp((int)Math.Round(foreground.G * a + background.G * inv), 0, 255);
        int b = Math.Clamp((int)Math.Round(foreground.B * a + background.B * inv), 0, 255);
        return Color.FromArgb(255, r, g, b);
    }

    public static string NormalizeHexOrFallback(string? hex, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(hex) && TryParseHexColor(hex, out Color c))
        {
            return ToHex(c);
        }
        return fallback;
    }

    /// <summary>
    /// 難易度トークン群（★2.10 ★3.45 等）を昇順ソートし、最大文字数を目安に均等割り改行（\n 区切り）します。
    /// ★○.○○ の途中で改行されることはありません。
    /// </summary>
    public static string FormatBalancedStarRatings(IEnumerable<double> starRatings, int maxCharsPerLine)
    {
        int maxChars = maxCharsPerLine > 0 ? maxCharsPerLine : 40;
        string[] tokens = starRatings
            .OrderBy(s => s)
            .Select(s => string.Create(CultureInfo.InvariantCulture, $"★{s:F2}"))
            .ToArray();

        int n = tokens.Length;
        if (n == 0) return "";
        if (n == 1) return tokens[0];

        // 1. まず全トークンを最大文字数以内に収めるための最小行数 K を算出
        int minLines = 1;
        int currentLen = tokens[0].Length;
        for (int i = 1; i < n; i++)
        {
            int nextLen = currentLen + 1 + tokens[i].Length;
            if (nextLen <= maxChars)
            {
                currentLen = nextLen;
            }
            else
            {
                minLines++;
                currentLen = tokens[i].Length;
            }
        }

        if (minLines == 1)
        {
            return string.Join(' ', tokens);
        }

        // 累積文字数（スペース除く）で区間 [i, j] の行長を O(1) 計算
        int[] prefixChars = new int[n + 1];
        for (int i = 0; i < n; i++)
        {
            prefixChars[i + 1] = prefixChars[i] + tokens[i].Length;
        }

        int LineLen(int startIdx, int endIdxInclusive) =>
            (prefixChars[endIdxInclusive + 1] - prefixChars[startIdx]) + (endIdxInclusive - startIdx);

        double idealLen = (double)(prefixChars[n] + (n - minLines)) / minLines;

        // 2. DP で K 行それぞれ <= maxChars（単一トークン超過時は単独行許容）を満たしつつ最も均等な分割を求める
        int kLines = minLines;
        double[,] dpCost = new double[kLines + 1, n + 1];
        int[,] parent = new int[kLines + 1, n + 1];

        for (int r = 0; r <= kLines; r++)
        {
            for (int c = 0; c <= n; c++)
            {
                dpCost[r, c] = double.PositiveInfinity;
            }
        }
        dpCost[0, 0] = 0.0;

        for (int line = 1; line <= kLines; line++)
        {
            for (int end = line; end <= n - (kLines - line); end++)
            {
                for (int prev = line - 1; prev < end; prev++)
                {
                    if (double.IsPositiveInfinity(dpCost[line - 1, prev]))
                    {
                        continue;
                    }

                    int len = LineLen(prev, end - 1);
                    bool singleToken = (end - 1 == prev);
                    if (!singleToken && len > maxChars)
                    {
                        continue;
                    }

                    double diff = len - idealLen;
                    double cost = dpCost[line - 1, prev] + diff * diff;
                    if (cost < dpCost[line, end])
                    {
                        dpCost[line, end] = cost;
                        parent[line, end] = prev;
                    }
                }
            }
        }

        if (double.IsPositiveInfinity(dpCost[kLines, n]))
        {
            // 万一フォールバックが必要な場合は貪欲分割
            var fallbackLines = new List<string>();
            var cur = new List<string> { tokens[0] };
            int curLen = tokens[0].Length;
            for (int i = 1; i < n; i++)
            {
                if (curLen + 1 + tokens[i].Length <= maxChars)
                {
                    cur.Add(tokens[i]);
                    curLen += 1 + tokens[i].Length;
                }
                else
                {
                    fallbackLines.Add(string.Join(' ', cur));
                    cur.Clear();
                    cur.Add(tokens[i]);
                    curLen = tokens[i].Length;
                }
            }
            fallbackLines.Add(string.Join(' ', cur));
            return string.Join(@"\n", fallbackLines);
        }

        string[] builtLines = new string[kLines];
        int cursor = n;
        for (int line = kLines; line >= 1; line--)
        {
            int start = parent[line, cursor];
            builtLines[line - 1] = string.Join(' ', tokens[start..cursor]);
            cursor = start;
        }

        return string.Join(@"\n", builtLines);
    }

    public static bool TryParseHexColor(string? input, out Color color)
    {
        color = Color.Empty;
        if (string.IsNullOrWhiteSpace(input)) return false;

        string s = input.Trim();
        if (s.StartsWith('#')) s = s[1..];

        if (s.Length == 3
            && int.TryParse(new string(s[0], 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r3)
            && int.TryParse(new string(s[1], 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g3)
            && int.TryParse(new string(s[2], 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b3))
        {
            color = Color.FromArgb(r3, g3, b3);
            return true;
        }

        if (s.Length == 6
            && int.TryParse(s[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r6)
            && int.TryParse(s[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g6)
            && int.TryParse(s[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b6))
        {
            color = Color.FromArgb(r6, g6, b6);
            return true;
        }

        return false;
    }

    private static Color ParseColorOrDefault(string hex, Color fallback) =>
        TryParseHexColor(hex, out Color c) ? c : fallback;

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Color InterpolateGamma22(Color c1, Color c2, double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        const double gamma = 2.2;
        const double invGamma = 1.0 / gamma;

        static int Channel(byte a, byte b, double ratio)
        {
            double va = Math.Pow(a / 255.0, gamma);
            double vb = Math.Pow(b / 255.0, gamma);
            double v = va + (vb - va) * ratio;
            return Math.Clamp((int)Math.Round(Math.Pow(Math.Max(0.0, v), invGamma) * 255.0), 0, 255);
        }

        return Color.FromArgb(
            Channel(c1.R, c2.R, t),
            Channel(c1.G, c2.G, t),
            Channel(c1.B, c2.B, t));
    }

    private static (double H, double S, double L) RgbToHsl(Color c)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2.0;

        if (Math.Abs(max - min) < 1e-9)
        {
            return (0.0, 0.0, l);
        }

        double d = max - min;
        double s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);

        double h;
        if (Math.Abs(max - r) < 1e-9)
        {
            h = (g - b) / d + (g < b ? 6.0 : 0.0);
        }
        else if (Math.Abs(max - g) < 1e-9)
        {
            h = (b - r) / d + 2.0;
        }
        else
        {
            h = (r - g) / d + 4.0;
        }

        h *= 60.0;
        return (h, s, l);
    }

    private static Color HslToRgb(double h, double s, double l)
    {
        s = Math.Clamp(s, 0.0, 1.0);
        l = Math.Clamp(l, 0.0, 1.0);
        h = ((h % 360.0) + 360.0) % 360.0;

        if (s < 1e-9)
        {
            int gray = Math.Clamp((int)Math.Round(l * 255.0), 0, 255);
            return Color.FromArgb(gray, gray, gray);
        }

        double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = l - c / 2.0;

        (double r1, double g1, double b1) = h switch
        {
            < 60.0 => (c, x, 0.0),
            < 120.0 => (x, c, 0.0),
            < 180.0 => (0.0, c, x),
            < 240.0 => (0.0, x, c),
            < 300.0 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };

        int r = Math.Clamp((int)Math.Round((r1 + m) * 255.0), 0, 255);
        int g = Math.Clamp((int)Math.Round((g1 + m) * 255.0), 0, 255);
        int b = Math.Clamp((int)Math.Round((b1 + m) * 255.0), 0, 255);
        return Color.FromArgb(r, g, b);
    }
}
