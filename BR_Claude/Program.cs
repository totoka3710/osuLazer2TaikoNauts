using System.Runtime.InteropServices;
using System.Text;
using BeatmapRespacer.Config;
using BeatmapRespacer.Logic;
using BeatmapRespacer.UI;

namespace BeatmapRespacer;

internal static class Program
{
    [DllImport("kernel32.dll")]
    private static extern uint GetConsoleProcessList(uint[] processList, uint processCount);

    [DllImport("kernel32.dll")]
    private static extern bool FreeConsole();

    [STAThread]
    private static int Main(string[] args)
    {
        bool forceGui = args.Contains("--gui", StringComparer.OrdinalIgnoreCase);
        bool forceCli = args.Contains("--cli", StringComparer.OrdinalIgnoreCase);

        if (args.Any(a => a is "-h" or "--help" or "/?"))
        {
            PrintHelp();
            return ExitCodes.Success;
        }

        // 引数なし かつ このプロセスだけがコンソールを持っている(=エクスプローラーからのダブルクリック) → GUI
        bool gui = forceGui || (!forceCli && args.Length == 0 && OwnsConsoleAlone());

        if (gui)
        {
            try { FreeConsole(); } catch { /* 無視 */ }
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
            return ExitCodes.Success;
        }

        return RunCli(args);
    }

    private static bool OwnsConsoleAlone()
    {
        try
        {
            var list = new uint[4];
            uint count = GetConsoleProcessList(list, (uint)list.Length);
            return count <= 1; // 0: コンソール無し(Win32 サブシステム等)、1: 自分だけ
        }
        catch
        {
            return false;
        }
    }

    // ------------------------------------------------------------------
    // CLI
    // ------------------------------------------------------------------

    private static int RunCli(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { /* 無視 */ }

        bool deleteWithoutAsk = args.Contains("--delete-invalid-category", StringComparer.OrdinalIgnoreCase);
        string configPath = ConfigManager.DefaultConfigPath;
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i].Equals("--config", StringComparison.OrdinalIgnoreCase)) configPath = args[i + 1];

        if (!File.Exists(configPath))
        {
            try
            {
                ConfigManager.Save(ConfigManager.CreateTemplate(), configPath);
                Console.Error.WriteLine($"エラー: BR_config.json が見つかりませんでした。未設定のテンプレートを出力しました: {configPath}");
                Console.Error.WriteLine("osu_taiko_path などを設定してから再実行してください。");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"エラー: BR_config.json がなく、テンプレートの出力にも失敗しました: {ex.Message}");
            }
            return ExitCodes.Error;
        }

        AppConfig cfg;
        try
        {
            cfg = ConfigManager.Load(configPath);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("エラー: BR_config.json を読み込めませんでした: " + ex.Message);
            return ExitCodes.Error;
        }

        Console.WriteLine("設定ファイル: " + configPath);
        return Generator.Run(cfg, Console.WriteLine, names => ConfirmDeleteCli(names, deleteWithoutAsk));
    }

    private static bool ConfirmDeleteCli(IReadOnlyList<string> names, bool deleteWithoutAsk)
    {
        Console.WriteLine("以下の無効なカテゴリーの出力を削除します:");
        foreach (var n in names) Console.WriteLine("  - " + n);

        if (deleteWithoutAsk)
        {
            Console.WriteLine("--delete-invalid-category が指定されているため、確認せず続行します。");
            return true;
        }

        if (Console.IsInputRedirected)
        {
            Console.WriteLine("対話入力できないため中止します。確認なしで実行するには --delete-invalid-category を指定してください。");
            return false;
        }

        Console.Write("続行しますか? [y/N]: ");
        var answer = Console.ReadLine()?.Trim();
        return answer != null && (answer.Equals("y", StringComparison.OrdinalIgnoreCase)
                                  || answer.Equals("yes", StringComparison.OrdinalIgnoreCase));
    }

    private static void PrintHelp()
    {
        Console.WriteLine("BeatmapRespacer");
        Console.WriteLine("  引数なし(ダブルクリック) : GUI を表示");
        Console.WriteLine("  引数なし(ターミナル)     : exe と同じフォルダーの BR_config.json を読んで CLI 実行");
        Console.WriteLine("オプション:");
        Console.WriteLine("  --gui                      常に GUI を表示");
        Console.WriteLine("  --cli                      常に CLI として実行");
        Console.WriteLine("  --config <path>            BR_config.json のパスを指定");
        Console.WriteLine("  --delete-invalid-category  無効カテゴリーの削除を確認なしで実行");
        Console.WriteLine("終了コード: 0=成功 / 1=エラー / 2=キャンセル");
    }
}
