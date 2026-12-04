using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Forms;

namespace BeatmapRespacer.Codex;

internal static class Program
{
    [DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();

    [STAThread]
    private static int Main(string[] args)
    {
        string? configPath = ValueAfter(args, "--config");
        bool forceCli = args.Contains("--cli", StringComparer.OrdinalIgnoreCase) || args.Contains("--delete-invalid-category", StringComparer.OrdinalIgnoreCase);
        bool forceGui = args.Contains("--gui", StringComparer.OrdinalIgnoreCase);
        bool explorerLaunch = ParentName().Equals("explorer", StringComparison.OrdinalIgnoreCase);
        if (forceGui || (!forceCli && explorerLaunch))
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm(configPath));
            return 0;
        }

        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;
        var config = new Configuration(configPath);
        if (!File.Exists(config.FilePath))
        {
            config.WriteTemplate();
            Console.Error.WriteLine($"BR_config.json がないためテンプレートを作成しました: {config.FilePath}");
            return 1;
        }
        try
        {
            config.Load();
            config.Validate();
            var library = new LibraryReader().Read(config);
            string[] targets = PendingDeletes(config, library).ToArray();
            if (targets.Length > 0)
            {
                Console.WriteLine("削除対象カテゴリー:");
                foreach (string target in targets) Console.WriteLine(" - " + target);
                if (!args.Contains("--delete-invalid-category", StringComparer.OrdinalIgnoreCase))
                {
                    Console.Write("削除して続行しますか? [y/N]: ");
                    if (!new[] { "y", "yes" }.Contains(Console.ReadLine()?.Trim(), StringComparer.OrdinalIgnoreCase)) return 0;
                }
            }
            RunStats stats = new DefinitionWriter().Generate(config, library);
            Console.WriteLine(stats.Written + stats.Deleted == 0 ? "変更なし" : "生成が完了しました");
            Console.WriteLine($"カテゴリー: {stats.Categories} / ボックス: {stats.Boxes} / 更新ファイル: {stats.Written} / 削除: {stats.Deleted} / 変更なし: {stats.Unchanged}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("実行エラー: " + ex.Message);
            return 1;
        }
    }

    internal static IEnumerable<string> PendingDeletes(Configuration c, Library lib)
    {
        if (!c.Data.At("general", "delete_disabled_categories").Flag()) yield break;
        var cats = c.Data.At("categories");
        foreach ((string key, string suffix) in new[] { ("title","Title"), ("difficulty","Difficulty"), ("status","Status"), ("collection","Collection"), ("custom","Custom") })
        {
            JsonNode? cat = cats.At(key);
            bool enabled = cat.At("enabled").Flag();
            bool empty = key == "collection" && lib.Collections.Count == 0 && cat.ArrayAt("custom_folders").Count == 0 || key == "custom" && cat.ArrayAt("custom_folders").Count == 0;
            if (enabled && !empty) continue;
            string path = key == "title" && c.Data.At("general", "use_osu_taiko_folder_for_title").Flag() ? c.SongsPath : Path.Combine(c.ResolvedOutputPath, "osuTaiko_" + suffix);
            if (File.Exists(Path.Combine(path, "category.def"))) yield return $"{cat.At("category_name").Text(key)} ({path})";
        }
    }

    private static string? ValueAfter(string[] args, string key)
    {
        int index = Array.FindIndex(args, a => a.Equals(key, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static string ParentName()
    {
        try { using var current = Process.GetCurrentProcess(); using var parent = Process.GetProcesses().FirstOrDefault(p => p.Id == GetParentProcessId()); return parent?.ProcessName ?? ""; }
        catch { return ""; }
    }

    [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    [DllImport("kernel32.dll")] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    private const uint SnapshotProcesses = 0x00000002;
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)] private struct ProcessEntry { public uint Size, Usage, ProcessId; public IntPtr DefaultHeapId; public uint ModuleId, Threads, ParentProcessId; public int BasePriority; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExeFile; }
    private static int GetParentProcessId()
    {
        IntPtr snap = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
        try { var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() }; if (Process32First(snap, ref entry)) do { if (entry.ProcessId == GetCurrentProcessId()) return (int)entry.ParentProcessId; } while (Process32Next(snap, ref entry)); }
        finally { CloseHandle(snap); }
        return -1;
    }
}
