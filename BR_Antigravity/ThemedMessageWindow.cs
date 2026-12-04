using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BeatmapRespacer;

public enum MessageKind
{
    Info,
    Success,
    Warning,
    Error
}

public sealed class ThemedMessageWindow : Window
{
    public ThemedMessageWindow(string title, string message, MessageKind kind, bool isDark)
    {
        Title = title;
        Width = 500;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 520;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Yu Gothic UI, Meiryo UI, Segoe UI");
        SetResourceReference(BackgroundProperty, "PageBgBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        Utils.ApplyAppIcon(this);

        SourceInitialized += (_, _) => Utils.ApplyWindowTitleBarTheme(this, isDark);

        var root = new Grid { Margin = new Thickness(20) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // ヘッダー（アイコンバッジ + タイトル）
        var headerStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 14)
        };

        (string iconGlyph, string badgeBrushKey) = kind switch
        {
            MessageKind.Success => ("✓", "SuccessBgBrush"),
            MessageKind.Warning => ("!", "WarningBadgeBgBrush"),
            MessageKind.Error => ("✕", "DangerBgBrush"),
            _ => ("i", "AccentBrush")
        };

        var iconBadge = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        iconBadge.SetResourceReference(Border.BackgroundProperty, badgeBrushKey);
        iconBadge.Child = new TextBlock
        {
            Text = iconGlyph,
            Foreground = Brushes.White,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        titleText.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        headerStack.Children.Add(iconBadge);
        headerStack.Children.Add(titleText);
        Grid.SetRow(headerStack, 0);
        root.Children.Add(headerStack);

        // 本文カード
        var card = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 0, 16),
            MaxHeight = 320
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var msgText = new TextBlock
        {
            Text = message,
            FontSize = 13,
            LineHeight = 20,
            TextWrapping = TextWrapping.Wrap
        };
        msgText.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        scroll.Content = msgText;
        card.Child = scroll;
        Grid.SetRow(card, 1);
        root.Children.Add(card);

        // OK ボタン
        var btnBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var btnOk = new Button
        {
            Content = "OK",
            MinWidth = 108,
            IsDefault = true,
            IsCancel = true
        };
        btnOk.SetResourceReference(
            StyleProperty,
            kind == MessageKind.Success ? "PrimaryActionButtonStyle" : "SecondaryActionButtonStyle");
        btnOk.Click += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        btnBar.Children.Add(btnOk);
        Grid.SetRow(btnBar, 2);
        root.Children.Add(btnBar);

        Content = root;
    }

    public static void Show(Window? owner, string title, string message, MessageKind kind, bool isDark)
    {
        var dlg = new ThemedMessageWindow(title, message, kind, isDark);
        if (owner != null && owner.IsLoaded)
        {
            dlg.Owner = owner;
        }
        else
        {
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        dlg.ShowDialog();
    }
}
