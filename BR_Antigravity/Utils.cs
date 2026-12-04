using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace BeatmapRespacer;

public sealed record ComboOption(string Value, string Label)
{
    public override string ToString() => Label;
}

public static class Utils
{
    private static readonly Dictionary<string, string> BoxDefTooltipMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#TITLE"] = "フォルダのタイトルを指定します。",
        ["#GENRE"] = "フォルダのジャンル名を指定します。",
        ["#EXPLANATION"] = "フォルダの説明を指定します。\n改行文字 \\n を用いることで改行できます。",
        ["#BOXCOLOR"] = "フォルダバーの色要素を指定します。\n#FFFFFF でバーの原色が表示されます。",
        ["#FORECOLOR"] = "テキストの内側の色を指定します。",
        ["#BACKCOLOR"] = "テキストの縁の色を指定します。",
        ["#USEBARDECORATION"] = "バーに装飾画像を描画するかを指定します。（true / false）",
        ["#BOXFOCUSSOUND"] = "フォルダにカーソルを合わせた時に再生される音声を指定します。",
        ["#BGIMAGE"] = "背景画像を指定します。",
        ["#BARIMAGE"] = "バー画像を指定します。\n相対パスで指定します。",
        ["#BOXPOPIMAGE"] = "フォルダにカーソルを合わせた時に両サイドに表示されるポップ画像を指定します。",
        ["#DIFFBGIMAGE"] = "難易度選択画面の背景画像を指定します。"
    };

    /// <summary>
    /// box.def の項目ラベル（例: "#TITLE", "#TITLE *", "#GENRE"）に該当する場合、ホバー説明ツールチップを設定します。
    /// </summary>
    public static void ApplyBoxDefTooltipIfApplicable(TextBlock labelElement, string rawLabelText)
    {
        string key = rawLabelText.Trim().TrimEnd('*', ' ');
        if (!BoxDefTooltipMap.TryGetValue(key, out string? tipText))
        {
            return;
        }

        var tipBody = new TextBlock
        {
            Text = tipText,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 360,
            LineHeight = 19
        };

        labelElement.ToolTip = tipBody;
        ToolTipService.SetInitialShowDelay(labelElement, 180);
        ToolTipService.SetShowDuration(labelElement, 15000);
        labelElement.Cursor = Cursors.Help;

        // ホバー可能であることが分かるよう、控えめな下線（点線風）を付与
        labelElement.TextDecorations = new TextDecorationCollection
        {
            new TextDecoration
            {
                Location = TextDecorationLocation.Underline,
                Pen = new Pen(new SolidColorBrush(Color.FromArgb(110, 140, 150, 170)), 1)
                {
                    DashStyle = DashStyles.Dot
                },
                PenOffset = 2
            }
        };
    }

    /// <summary>
    /// 高精度トラックパッドの二本指スクロールおよびマウスホイール双方で、
    /// e.Delta に比例した自然で滑らかなスクロール速度になるよう補正します。
    /// </summary>
    public static void AttachSmoothTouchpadScroll(ScrollViewer scrollViewer)
    {
        scrollViewer.PreviewMouseWheel += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject src && IsInsideInnerScrollableControl(src, scrollViewer))
            {
                return;
            }

            // 1 ノッチ (Delta=120) につき約 54px（ブラウザ等の標準的な感度）。
            // トラックパッドの微小 Delta (例: 4〜12) でも 2〜5px ずつ自然に動く。
            double scrollLines = Math.Clamp(SystemParameters.WheelScrollLines, 1, 6);
            double pixelsPerNotch = scrollLines * 18.0;
            double deltaPixels = -(e.Delta / 120.0) * pixelsPerNotch;

            double targetOffset = Math.Clamp(
                scrollViewer.VerticalOffset + deltaPixels,
                0.0,
                scrollViewer.ScrollableHeight);

            scrollViewer.ScrollToVerticalOffset(targetOffset);
            e.Handled = true;
        };
    }

    private static bool IsInsideInnerScrollableControl(DependencyObject source, ScrollViewer outerScrollViewer)
    {
        DependencyObject? cur = source;
        while (cur != null && !ReferenceEquals(cur, outerScrollViewer))
        {
            if (cur is ListBox lb && lb.Items.Count > 0)
            {
                return true;
            }
            if (cur is ComboBox cmb && cmb.IsDropDownOpen)
            {
                return true;
            }
            cur = VisualTreeHelper.GetParent(cur);
        }
        return false;
    }

    public static void ApplyAppIcon(Window window)
    {
        try
        {
            window.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/app.ico", UriKind.Absolute));
        }
        catch { }
    }

    public static void ConfigureUseBarDecorationToggle(CheckBox toggle)
    {
        var monoFont = new FontFamily("Consolas, Cascadia Mono, Courier New");

        var stateText = new TextBlock
        {
            FontFamily = monoFont,
            VerticalAlignment = VerticalAlignment.Center
        };
        var openParen = new TextBlock
        {
            Text = " (",
            VerticalAlignment = VerticalAlignment.Center
        };
        var boolText = new TextBlock
        {
            FontFamily = monoFont,
            VerticalAlignment = VerticalAlignment.Center
        };
        var suffix = new TextBlock
        {
            Text = " を出力)",
            VerticalAlignment = VerticalAlignment.Center
        };

        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(stateText);
        panel.Children.Add(openParen);
        panel.Children.Add(boolText);
        panel.Children.Add(suffix);
        toggle.Content = panel;

        void SyncText()
        {
            bool isOn = toggle.IsChecked == true;
            // 等幅フォント＋半角スペース揃えで ON/OFF 切替時の横ズレを完全に防ぐ
            stateText.Text = isOn ? "ON " : "OFF";
            boolText.Text = isOn ? "true " : "false";
        }

        toggle.Checked += (_, _) => SyncText();
        toggle.Unchecked += (_, _) => SyncText();
        SyncText();
    }
    public static bool IsWindowsDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int val && val == 0)
            {
                return true;
            }
        }
        catch { }
        return false;
    }

    public static void ApplyWindowTitleBarTheme(Window window, bool isDark)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int value = isDark ? 1 : 0;
            // DWMWA_USE_IMMERSIVE_DARK_MODE = 20 (Windows 10 20H1+ / Windows 11)
            if (DwmSetWindowAttribute(hwnd, 20, ref value, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(hwnd, 19, ref value, sizeof(int));
            }
        }
        catch { }
    }

    public static string? BrowseFile(string currentPath, string filter, Window owner)
    {
        var dlg = new OpenFileDialog
        {
            Filter = filter,
            CheckFileExists = true
        };

        string trimmed = currentPath?.Trim() ?? "";
        if (!string.IsNullOrEmpty(trimmed))
        {
            try
            {
                string? dir = Path.GetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    dlg.InitialDirectory = dir;
                }
                if (File.Exists(trimmed))
                {
                    dlg.FileName = Path.GetFileName(trimmed);
                }
            }
            catch { }
        }

        return dlg.ShowDialog(owner) == true ? dlg.FileName : null;
    }

    public static string? BrowseFolder(string currentPath, Window owner)
    {
        var dlg = new OpenFolderDialog
        {
            Multiselect = false
        };

        string trimmed = currentPath?.Trim() ?? "";
        if (!string.IsNullOrEmpty(trimmed) && Directory.Exists(trimmed))
        {
            dlg.InitialDirectory = trimmed;
        }

        return dlg.ShowDialog(owner) == true ? dlg.FolderName : null;
    }

    public static string? PickColorHex(string currentHex, Window owner, bool isDark)
    {
        var dlg = new ColorPickerWindow(currentHex, isDark);
        if (owner.IsLoaded)
        {
            dlg.Owner = owner;
        }
        else
        {
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        return dlg.ShowDialog() == true ? dlg.SelectedHex : null;
    }

    public static void PopulateCombo(System.Windows.Controls.ComboBox combo, IEnumerable<ComboOption> options, string? selectedValue)
    {
        var list = options.ToList();
        combo.Items.Clear();
        int matchIdx = 0;
        for (int i = 0; i < list.Count; i++)
        {
            combo.Items.Add(list[i]);
            if (!string.IsNullOrEmpty(selectedValue)
                && string.Equals(list[i].Value, selectedValue, StringComparison.OrdinalIgnoreCase))
            {
                matchIdx = i;
            }
        }
        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = matchIdx;
        }
    }

    public static string GetSelectedValue(System.Windows.Controls.ComboBox combo, string fallback = "")
    {
        return combo.SelectedItem is ComboOption opt ? opt.Value : fallback;
    }

    public static void SelectComboValue(System.Windows.Controls.ComboBox combo, string? value)
    {
        if (combo.Items.Count == 0) return;
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboOption opt
                && string.Equals(opt.Value, value, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        combo.SelectedIndex = 0;
    }

    /// <summary>
    /// 起動元の親プロセス名（explorer, cmd, powershell 等）を取得します。
    /// </summary>
    public static string GetParentProcessName()
    {
        try
        {
            uint myPid = (uint)Environment.ProcessId;
            IntPtr hSnapshot = CreateToolhelp32Snapshot(0x00000002, 0);
            if (hSnapshot == IntPtr.Zero || hSnapshot == new IntPtr(-1))
            {
                return "";
            }

            try
            {
                var pe = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
                if (Process32First(hSnapshot, ref pe))
                {
                    do
                    {
                        if (pe.th32ProcessID == myPid)
                        {
                            try
                            {
                                using var parent = Process.GetProcessById((int)pe.th32ParentProcessID);
                                return parent.ProcessName;
                            }
                            catch
                            {
                                return "";
                            }
                        }
                    } while (Process32Next(hSnapshot, ref pe));
                }
            }
            finally
            {
                CloseHandle(hSnapshot);
            }
        }
        catch { }

        return "";
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PROCESSENTRY32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
}
