using System.Collections.Concurrent;
using System.Drawing;
using System.Globalization;

namespace BeatmapRespacer.Logic;

public readonly record struct Rgb(int R, int G, int B);

/// <summary>HSL変換による #FORECOLOR/#BACKCOLOR 自動計算、オーバーレイ合成、難易度スペクトル単色算出、#EXPLANATION の整形。</summary>
public static class ColorAndTextFormatter
{
    private const double Gamma = 2.2;
    private readonly record struct OverlayCacheEntry(DateTime LastWriteUtc, Color SampledArgb);
    private static readonly ConcurrentDictionary<string, OverlayCacheEntry> OverlayCache = new(StringComparer.OrdinalIgnoreCase);

    // ---- 難易度カラー (osu! 難易度スペクトル) ----
    private static readonly (double Lo, double Hi, string C0, string C1)[] DiffSegments =
    {
        (0.10, 1.25, "#4290FB", "#4FC0FF"),
        (1.25, 2.00, "#4FC0FF", "#4FFFD5"),
        (2.00, 2.50, "#4FFFD5", "#7CFF4F"),
        (2.50, 3.30, "#7CFF4F", "#F6F05C"),
        (3.30, 4.20, "#F6F05C", "#FF8068"),
        (4.20, 4.90, "#FF8068", "#FF4E6F"),
        (4.90, 5.80, "#FF4E6F", "#C645B8"),
        (5.80, 6.70, "#C645B8", "#6563DE"),
        (6.70, 7.70, "#6563DE", "#18158E"),
        (7.70, 9.00, "#18158E", "#000000"),
    };

    private static readonly (double Lo, double Hi, string C0, string C1)[] ForeSegments =
    {
        (9.00, 9.90, "#F6F05C", "#FF8068"),
        (9.90, 10.60, "#FF8068", "#FF4E6F"),
        (10.60, 11.50, "#FF4E6F", "#C645B8"),
        (11.50, 12.40, "#C645B8", "#6563DE"),
    };

    /// <summary>Star Rating に対応する #BOXCOLOR (単色)</summary>
    public static string DifficultyColor(double s)
    {
        if (s < 0.10) return "#AAAAAA";
        if (s >= 9.00) return "#000000";
        foreach (var seg in DiffSegments)
            if (s >= seg.Lo && s < seg.Hi)
                return ToHex(Lerp(Parse(seg.C0), Parse(seg.C1), (s - seg.Lo) / (seg.Hi - seg.Lo)));
        return "#000000";
    }

    /// <summary>難易度の osu! 準拠 #FORECOLOR</summary>
    public static string DifficultyForeColor(double s)
    {
        if (s < 6.50) return "#000000";
        if (s < 9.00) return "#F6F05C";
        if (s >= 12.40) return "#6563DE";
        foreach (var seg in ForeSegments)
            if (s >= seg.Lo && s < seg.Hi)
                return ToHex(Lerp(Parse(seg.C0), Parse(seg.C1), (s - seg.Lo) / (seg.Hi - seg.Lo)));
        return "#6563DE";
    }

    // ---- #FORECOLOR / #BACKCOLOR 自動 ----

    /// <summary>H を維持し S=100%, L=97%。box が null なら #FFFFFF</summary>
    public static string AutoForeColor(string? boxHex)
    {
        if (boxHex == null || !TryParseHex(boxHex, out var rgb)) return "#FFFFFF";
        var (h, _, _) = ToHsl(rgb);
        return ToHex(FromHsl(h, 1.0, 0.97));
    }

    /// <summary>H,S を維持し L>=20% なら L-20%、それ未満なら L+20%。box が null なら #620616</summary>
    public static string AutoBackColor(string? boxHex)
    {
        if (boxHex == null || !TryParseHex(boxHex, out var rgb)) return "#620616";
        var (h, s, l) = ToHsl(rgb);
        double nl = l >= 0.20 ? l - 0.20 : l + 0.20;
        return ToHex(FromHsl(h, s, nl));
    }

    /// <summary>#BOXCOLOR と同じ色。box が null なら fallback。</summary>
    public static string SameAsBoxColor(string? boxHex, string fallback) =>
        boxHex != null && TryParseHex(boxHex, out var rgb) ? ToHex(rgb) : fallback;

    /// <summary>オーバーレイ画像の色を #BOXCOLOR 上にアルファ合成（Porter-Duff Source-Over）して算出する。</summary>
    public static string BorderlessColor(string? boxHex, string? overlayImagePath, string fallback, out bool usedOverlay)
    {
        var baseRgb = boxHex != null && TryParseHex(boxHex, out var parsed)
            ? parsed
            : Parse(fallback);

        if (!TrySampleOverlayColor(overlayImagePath, out Color overlay))
        {
            usedOverlay = false;
            return ToHex(baseRgb);
        }

        usedOverlay = true;
        double a = overlay.A / 255.0;
        double inv = 1.0 - a;
        int r = Math.Clamp((int)Math.Round(overlay.R * a + baseRgb.R * inv), 0, 255);
        int g = Math.Clamp((int)Math.Round(overlay.G * a + baseRgb.G * inv), 0, 255);
        int b = Math.Clamp((int)Math.Round(overlay.B * a + baseRgb.B * inv), 0, 255);
        return ToHex(new Rgb(r, g, b));
    }

    private static bool TrySampleOverlayColor(string? imagePath, out Color sampledArgb)
    {
        sampledArgb = Color.Empty;
        if (string.IsNullOrWhiteSpace(imagePath)) return false;

        string trimmed = imagePath.Trim().Trim('"');
        if (!File.Exists(trimmed)) return false;

        try
        {
            DateTime lastWrite = File.GetLastWriteTimeUtc(trimmed);
            if (OverlayCache.TryGetValue(trimmed, out var cached) && cached.LastWriteUtc == lastWrite)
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

            OverlayCache[trimmed] = new OverlayCacheEntry(lastWrite, sampledArgb);
            return true;
        }
        catch
        {
            return false;
        }
    }

    // ---- 色ユーティリティ ----

    public static bool TryParseHex(string? text, out Rgb rgb)
    {
        rgb = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().TrimStart('#');
        if (t.Length == 3) t = string.Concat(t.Select(c => new string(c, 2)));
        if (t.Length != 6) return false;
        if (!int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        rgb = new Rgb((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
        return true;
    }

    /// <summary>正規化した "#RRGGBB" を返す。不正なら null。</summary>
    public static string? NormalizeHex(string? text) =>
        TryParseHex(text, out var rgb) ? ToHex(rgb) : null;

    public static string ToHex(Rgb c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Rgb Parse(string hex)
    {
        TryParseHex(hex, out var rgb);
        return rgb;
    }

    /// <summary>d3.interpolateRgb.gamma(2.2) 相当</summary>
    private static Rgb Lerp(Rgb a, Rgb b, double t)
    {
        static int Ch(int x, int y, double u)
        {
            double v = Math.Pow((1 - u) * Math.Pow(x, Gamma) + u * Math.Pow(y, Gamma), 1.0 / Gamma);
            return Math.Clamp((int)Math.Round(v, MidpointRounding.AwayFromZero), 0, 255);
        }
        return new Rgb(Ch(a.R, b.R, t), Ch(a.G, b.G, t), Ch(a.B, b.B, t));
    }

    private static (double H, double S, double L) ToHsl(Rgb c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2.0;
        double h = 0, s = 0;
        double d = max - min;
        if (d > 1e-12)
        {
            s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h /= 6.0;
        }
        return (h, s, l);
    }

    private static Rgb FromHsl(double h, double s, double l)
    {
        l = Math.Clamp(l, 0, 1);
        s = Math.Clamp(s, 0, 1);
        double r, g, b;
        if (s <= 1e-12) r = g = b = l;
        else
        {
            double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            double p = 2 * l - q;
            r = HueToRgb(p, q, h + 1.0 / 3);
            g = HueToRgb(p, q, h);
            b = HueToRgb(p, q, h - 1.0 / 3);
        }
        int R(double x) => Math.Clamp((int)Math.Round(x * 255, MidpointRounding.AwayFromZero), 0, 255);
        return new Rgb(R(r), R(g), R(b));
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        if (t < 1.0 / 6) return p + (q - p) * 6 * t;
        if (t < 1.0 / 2) return q;
        if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
        return p;
    }

    // ---- テキスト ----

    public static string FormatStar(double s) =>
        "★" + s.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>
    /// ★値を昇順に並べ、最大文字数を目安に均等割りで改行する(★○.○○ の途中では改行しない)。
    /// </summary>
    public static List<string> WrapStars(IEnumerable<double> stars, int maxChars)
    {
        var tokens = stars.OrderBy(x => x).Select(FormatStar).ToList();
        var lines = new List<string>();
        if (tokens.Count == 0) return lines;
        if (maxChars <= 0) { lines.Add(string.Join(" ", tokens)); return lines; }

        int n = tokens.Count;
        int total = tokens.Sum(t => t.Length) + (n - 1);
        int lineCount = Math.Max(1, (int)Math.Ceiling(total / (double)maxChars));

        for (; lineCount <= n; lineCount++)
        {
            var attempt = Distribute(tokens, lineCount);
            if (attempt.All(l => l.Length <= maxChars) || lineCount == n)
                return attempt;
        }
        return Distribute(tokens, n);
    }

    private static List<string> Distribute(List<string> tokens, int lineCount)
    {
        var result = new List<string>();
        int n = tokens.Count;
        int baseCount = n / lineCount;
        int extra = n % lineCount;
        int idx = 0;
        for (int i = 0; i < lineCount; i++)
        {
            int c = baseCount + (i < extra ? 1 : 0);
            if (c == 0) continue;
            result.Add(string.Join(" ", tokens.Skip(idx).Take(c)));
            idx += c;
        }
        return result;
    }

    /// <summary>def ファイル 1 行値に使えるよう改行・制御文字を空白化する。</summary>
    public static string SanitizeLine(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
    }
}
