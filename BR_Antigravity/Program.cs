using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BeatmapRespacer;

internal static class Program
{
    private const int SW_HIDE = 0;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [STAThread]
    private static int Main(string[] args)
    {
        string? previewDir = ParseNamedArg(args, "--render-preview");
        if (!string.IsNullOrWhiteSpace(previewDir))
        {
            return RenderGuiPreviews(previewDir);
        }

        bool forceGui = args.Any(a => string.Equals(a, "--gui", StringComparison.OrdinalIgnoreCase));
        bool forceCli = args.Any(a => string.Equals(a, "--cli", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(a, "--delete-invalid-category", StringComparison.OrdinalIgnoreCase));

        string? customConfigPath = ParseNamedArg(args, "--config");
        string parentName = Utils.GetParentProcessName();
        bool isGui = forceGui || (!forceCli && string.Equals(parentName, "explorer", StringComparison.OrdinalIgnoreCase));

        if (isGui)
        {
            HideConsoleWindow();
            bool isDark = Utils.IsWindowsDarkTheme();
            var app = new Application();
            ThemeManager.InitializeAppStyles(app, isDark);
            app.Run(new MainWindow(customConfigPath, isDark));
            return 0;
        }

        // CLI モード: UTF-8 対応
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
        }
        catch { }

        return RunCli(args, customConfigPath);
    }

    /// <summary>
    /// GUI レイアウト検証用: MainWindow（ダーク・ライト）と CustomFolderWindow を PNG 出力します。
    /// </summary>
    private static int RenderGuiPreviews(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var app = new Application();

        void RenderVisual(FrameworkElement root, int width, int height, string fileName)
        {
            root.Width = width;
            root.Height = height;
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(outDir, fileName));
            encoder.Save(fs);
        }

        // 1. Dark Mode MainWindow (top & scrolled)
        ThemeManager.InitializeAppStyles(app, isDark: true);
        var mainDark = new MainWindow(null, initialDarkOverride: true);
        var darkContent = (FrameworkElement)mainDark.Content;
        mainDark.Content = null;
        var darkWrapper = new System.Windows.Controls.Border { Child = darkContent };
        darkWrapper.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "PageBgBrush");
        RenderVisual(darkWrapper, 1080, 880, "main_dark_top.png");

        mainDark.MainScrollViewer.ScrollToVerticalOffset(620);
        RenderVisual(darkWrapper, 1080, 880, "main_dark_mid.png");

        // 2. Light Mode MainWindow
        ThemeManager.ApplyTheme(app, isDark: false);
        var mainLight = new MainWindow(null, initialDarkOverride: false);
        var lightContent = (FrameworkElement)mainLight.Content;
        mainLight.Content = null;
        var lightWrapper = new System.Windows.Controls.Border { Child = lightContent };
        lightWrapper.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "PageBgBrush");
        RenderVisual(lightWrapper, 1080, 880, "main_light_top.png");

        // 3. Dark Mode CustomFolderWindow (文字縁プレビュー + フチなし計算検証)
        ThemeManager.ApplyTheme(app, isDark: true);
        var sampleFolder = new CustomFolderConfig
        {
            Title = "適正難易度 (★4.80～5.20)",
            MinStar = 4.80,
            MaxStar = 5.20,
            SearchQuery = "太鼓の達人 OR \"Taiko no Tatsujin\" BPM>=\"200\"",
            SongSort = "difficulty_asc",
            Genre = "osu!taiko",
            Explanation = "適正難易度帯の譜面を集めたよ！",
            BoxColorMode = "average_difficulty",
            ForeColorMode = "osu",
            BackColorMode = "auto",
            UseBarDecoration = true
        };
        var cfWin = new CustomFolderWindow(sampleFolder, isDark: true);
        var cfContent = (FrameworkElement)cfWin.Content;
        cfWin.Content = null;
        var cfWrapper = new System.Windows.Controls.Border { Child = cfContent };
        cfWrapper.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "PageBgBrush");
        RenderVisual(cfWrapper, 780, 800, "custom_folder_dark.png");

        // 4. Dark Mode ThemedMessageWindow (変更なしポップアップ)
        var msgWin = new ThemedMessageWindow(
            "変更なし",
            "すべての定義ファイルは最新の状態です。変更はありませんでした。\n\n・対象譜面セット数: 179 セット (853 譜面)\n・出力カテゴリー数: 4\n・出力ボックス数: 197\n・書き込みファイル数: 0 (差分スキップ: 402)\n・削除した無効カテゴリー: 0",
            MessageKind.Info,
            isDark: true);
        var msgContent = (FrameworkElement)msgWin.Content;
        msgWin.Content = null;
        var msgWrapper = new System.Windows.Controls.Border { Child = msgContent };
        msgWrapper.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "PageBgBrush");
        RenderVisual(msgWrapper, 500, 310, "popup_nochange_dark.png");

        // 5. Dark Mode ColorPickerWindow
        var cpWin = new ColorPickerWindow("#FF87C6", isDark: true);
        var cpContent = (FrameworkElement)cpWin.Content;
        cpWin.Content = null;
        var cpWrapper = new System.Windows.Controls.Border { Child = cpContent };
        cpWrapper.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "PageBgBrush");
        RenderVisual(cpWrapper, 480, 360, "color_picker_dark.png");

        Console.WriteLine($"Rendered previews to {outDir}");
        return 0;
    }

    private static void HideConsoleWindow()
    {
        try
        {
            IntPtr hWnd = GetConsoleWindow();
            if (hWnd != IntPtr.Zero)
            {
                ShowWindow(hWnd, SW_HIDE);
            }
            FreeConsole();
        }
        catch { }
    }

    private static int RunCli(string[] args, string? customConfigPath)
    {
        bool autoApproveDelete = args.Any(a =>
            string.Equals(a, "--delete-invalid-category", StringComparison.OrdinalIgnoreCase));

        var configMgr = new ConfigManager(customConfigPath);
        if (!configMgr.TryLoadForCli(out string? loadErr))
        {
            Console.Error.WriteLine(loadErr);
            return 1;
        }

        var cfg = configMgr.CurrentConfig;
        if (!ConfigManager.ValidateConfig(cfg, out string validateErr))
        {
            Console.Error.WriteLine($"エラー: {validateErr}");
            return 1;
        }

        string resolvedOutput = ConfigManager.ResolveOutputPath(cfg);
        double targetStar = ConfigManager.ResolveTargetStarRating(cfg);

        Console.WriteLine("=== BeatmapRespacer (CLI) ===");
        Console.WriteLine($"Config Path : {configMgr.ConfigFilePath}");
        Console.WriteLine($"Realm Path  : {cfg.Paths.RealmPath}");
        Console.WriteLine($"osuTaiko    : {cfg.Paths.OsuTaikoPath}");
        Console.WriteLine($"Output Path : {resolvedOutput}");
        Console.WriteLine($"Target Star : ★{targetStar:F2}");
        Console.WriteLine(new string('-', 40));

        RealmLibraryData library;
        try
        {
            var reader = new RealmMetadataReader();
            library = reader.ReadLibrary(cfg.Paths.RealmPath, cfg.Paths.OsuTaikoPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"エラー: データベースまたは manifest.json の読み込みに失敗しました。\n{ex.Message}");
            return 1;
        }

        Console.WriteLine($"読み込み完了: {library.BeatmapSets.Count} セット / {library.AllBeatmaps.Count} 譜面 / 有効コレクション {library.Collections.Count} 件");

        int deletedCount = 0;
        if (cfg.General.DeleteDisabledCategories)
        {
            var cleanupTargets = DefGenerator.GetDisabledCategoryCleanupTargets(cfg, library);
            if (cleanupTargets.Count > 0)
            {
                Console.WriteLine("[無効カテゴリー削除対象一覧]");
                foreach (var target in cleanupTargets)
                {
                    Console.WriteLine($"  - {target.CategoryName} ({target.TargetPath})");
                }

                if (autoApproveDelete)
                {
                    Console.WriteLine("--delete-invalid-category が指定されているため確認をスキップして続行します。");
                }
                else
                {
                    Console.Write("上記の無効カテゴリーを削除して処理を続行しても大丈夫ですか？ [y/N]: ");
                    string? answer = Console.ReadLine()?.Trim();
                    if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine("処理を中断しました。");
                        return 0;
                    }
                }

                deletedCount = DefGenerator.DeleteDisabledCategories(cleanupTargets);
            }
            else
            {
                Console.WriteLine("[無効カテゴリー削除] 現在ディスク上に削除対象のフォルダーはありません。");
            }
        }

        try
        {
            var generator = new DefGenerator();
            var summary = generator.GenerateAll(cfg, library);
            summary.DisabledCategoriesDeleted = deletedCount;

            Console.WriteLine(new string('-', 40));
            Console.WriteLine($"出力カテゴリー数 : {summary.CategoriesGenerated}");
            Console.WriteLine($"出力ボックス数   : {summary.BoxesGenerated}");
            Console.WriteLine($"更新ファイル数   : {summary.FilesWritten} (差分スキップ: {summary.FilesUnchanged})");
            if (summary.StaleItemsRemoved > 0)
            {
                Console.WriteLine($"不要項目整理数   : {summary.StaleItemsRemoved}");
            }
            if (summary.DisabledCategoriesDeleted > 0)
            {
                Console.WriteLine($"削除カテゴリー数 : {summary.DisabledCategoriesDeleted}");
            }
            Console.WriteLine("定義ファイルの生成が完了しました。");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"エラー: 定義ファイルの生成中に例外が発生しました。\n{ex.Message}");
            return 1;
        }
    }

    private static string? ParseNamedArg(string[] args, string flagName)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flagName, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }
        return null;
    }
}
