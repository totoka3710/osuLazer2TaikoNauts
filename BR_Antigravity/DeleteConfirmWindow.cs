using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BeatmapRespacer;

public sealed class DeleteConfirmWindow : Window
{
    public DeleteConfirmWindow(List<DisabledCategoryTarget> targets, bool isDark)
    {
        Title = "無効カテゴリー削除の確認";
        Width = 620;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 560;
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

        // 上部説明
        var headerStack = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        var titleBlock = new TextBlock
        {
            Text = "「無効のカテゴリーを消去」が ON になっています",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 6)
        };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "WarningTextBrush");

        var descBlock = new TextBlock
        {
            Text = targets.Count > 0
                ? "以下の無効カテゴリーの出力データ（定義ファイル・出力フォルダー）を削除した上で生成を実行します。よろしいですか？"
                : "現在ディスク上に存在する削除対象の無効カテゴリーフォルダーはありません。このまま生成処理を実行しますか？",
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap
        };
        descBlock.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

        headerStack.Children.Add(titleBlock);
        headerStack.Children.Add(descBlock);
        Grid.SetRow(headerStack, 0);
        root.Children.Add(headerStack);

        // 対象リストカード
        var listCard = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Margin = new Thickness(0, 0, 0, 16),
            MaxHeight = 260
        };
        listCard.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        listCard.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var itemsStack = new StackPanel();
        if (targets.Count == 0)
        {
            var emptyTxt = new TextBlock
            {
                Text = "（削除対象なし）",
                FontSize = 12.5
            };
            emptyTxt.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            itemsStack.Children.Add(emptyTxt);
        }
        else
        {
            foreach (var t in targets)
            {
                var itemPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
                var nameTxt = new TextBlock
                {
                    Text = $"• {t.CategoryName}",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap
                };
                nameTxt.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");

                var pathTxt = new TextBlock
                {
                    Text = t.TargetPath,
                    FontSize = 11.5,
                    Margin = new Thickness(12, 2, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                };
                pathTxt.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");

                itemPanel.Children.Add(nameTxt);
                itemPanel.Children.Add(pathTxt);
                itemsStack.Children.Add(itemPanel);
            }
        }

        scroll.Content = itemsStack;
        listCard.Child = scroll;
        Grid.SetRow(listCard, 1);
        root.Children.Add(listCard);

        // 下部ボタン
        var btnBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var btnCancel = new Button
        {
            Content = "キャンセル",
            MinWidth = 105,
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        btnCancel.Click += (_, _) =>
        {
            DialogResult = false;
            Close();
        };

        var btnConfirm = new Button
        {
            Content = targets.Count > 0 ? "削除して実行" : "続行して実行",
            MinWidth = 135,
            IsDefault = true
        };
        btnConfirm.SetResourceReference(
            StyleProperty,
            targets.Count > 0 ? "DangerButtonStyle" : "PrimaryActionButtonStyle");
        btnConfirm.Click += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        btnBar.Children.Add(btnCancel);
        btnBar.Children.Add(btnConfirm);
        Grid.SetRow(btnBar, 2);
        root.Children.Add(btnBar);

        Content = root;
    }
}
