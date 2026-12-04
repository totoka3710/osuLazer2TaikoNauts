using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BeatmapRespacer;

/// <summary>
/// メインウィンドウとデザインを統一した WPF カラーピッカーダイアログ（HSV 2D パレット・色相バー・RGB/HEX・プリセット）。
/// </summary>
public sealed class ColorPickerWindow : Window
{
    public string SelectedHex { get; private set; }

    private double _hue;        // 0..360
    private double _saturation; // 0..1
    private double _value;      // 0..1
    private bool _suppressUpdate;

    private Grid _svHost = null!;
    private Border _svHueBase = null!;
    private Ellipse _svThumb = null!;
    private Grid _hueHost = null!;
    private Border _hueThumb = null!;

    private Border _oldSwatch = null!;
    private Border _newSwatch = null!;
    private TextBox _txtHex = null!;
    private Slider _sldR = null!;
    private Slider _sldG = null!;
    private Slider _sldB = null!;
    private TextBox _txtR = null!;
    private TextBox _txtG = null!;
    private TextBox _txtB = null!;

    private bool _draggingSv;
    private bool _draggingHue;

    private static readonly string[] PresetHexColors =
    {
        "#FF87C6", "#FFFFFF", "#000000", "#B0FC65", "#64C9FB", "#FC65A9", "#FCD665",
        "#F69462", "#59666D", "#4FC0FF", "#4FFFD5", "#7CFF4F", "#F6F05C", "#FF8068",
        "#FF4E6F", "#C645B8", "#6563DE", "#18158E", "#AAAAAA", "#620616"
    };

    public ColorPickerWindow(string initialHex, bool isDark)
    {
        Color initialColor = ParseWpfColor(initialHex, Color.FromRgb(0xFF, 0x87, 0xC6));
        SelectedHex = FormatHex(initialColor);
        RgbToHsv(initialColor, out _hue, out _saturation, out _value);

        Title = "色の選択";
        Width = 480;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Yu Gothic UI, Meiryo UI, Segoe UI");
        SetResourceReference(BackgroundProperty, "PageBgBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        Utils.ApplyAppIcon(this);

        SourceInitialized += (_, _) => Utils.ApplyWindowTitleBarTheme(this, isDark);

        BuildLayout(initialColor);
        SyncUiFromHsv();
    }

    private void BuildLayout(Color initialColor)
    {
        var root = new StackPanel { Margin = new Thickness(18) };

        // メインカード
        var card = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 14)
        };
        card.SetResourceReference(Border.BackgroundProperty, "CardBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

        var cardStack = new StackPanel();

        // 上段: SV 2D グラデーション + Hue スライダー + RGB/HEX コントロール
        var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) }); // SV
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });  // Hue
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Inputs

        // SV パレット (210x180)
        _svHost = new Grid
        {
            Width = 210,
            Height = 180,
            ClipToBounds = true,
            Cursor = Cursors.Cross
        };
        _svHueBase = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Red
        };
        var whiteGrad = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), new Point(0, 0.5), new Point(1, 0.5))
        };
        var blackGrad = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, new Point(0.5, 0), new Point(0.5, 1)),
            BorderThickness = new Thickness(1)
        };
        blackGrad.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

        var svCanvas = new Canvas { IsHitTestVisible = false };
        _svThumb = new Ellipse
        {
            Width = 14,
            Height = 14,
            Stroke = Brushes.White,
            StrokeThickness = 2,
            Fill = Brushes.Transparent,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 3,
                ShadowDepth = 0,
                Opacity = 0.85
            }
        };
        svCanvas.Children.Add(_svThumb);

        _svHost.Children.Add(_svHueBase);
        _svHost.Children.Add(whiteGrad);
        _svHost.Children.Add(blackGrad);
        _svHost.Children.Add(svCanvas);

        _svHost.MouseLeftButtonDown += (_, e) =>
        {
            _draggingSv = true;
            _svHost.CaptureMouse();
            UpdateSvFromPoint(e.GetPosition(_svHost));
        };
        _svHost.MouseMove += (_, e) =>
        {
            if (_draggingSv) UpdateSvFromPoint(e.GetPosition(_svHost));
        };
        _svHost.MouseLeftButtonUp += (_, _) =>
        {
            if (_draggingSv)
            {
                _draggingSv = false;
                _svHost.ReleaseMouseCapture();
            }
        };

        Grid.SetColumn(_svHost, 0);
        topGrid.Children.Add(_svHost);

        // Hue バー (24x180)
        _hueHost = new Grid
        {
            Width = 24,
            Height = 180,
            ClipToBounds = true,
            Cursor = Cursors.Hand
        };
        var hueSpectrum = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 0), 0.00));
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 0), 0.167));
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(0, 255, 0), 0.333));
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(0, 255, 255), 0.50));
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(0, 0, 255), 0.667));
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 255), 0.833));
        hueSpectrum.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 0), 1.00));

        var hueBorder = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = hueSpectrum,
            BorderThickness = new Thickness(1)
        };
        hueBorder.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

        var hueCanvas = new Canvas { IsHitTestVisible = false };
        _hueThumb = new Border
        {
            Width = 24,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(2),
            Background = Brushes.Transparent
        };
        hueCanvas.Children.Add(_hueThumb);

        _hueHost.Children.Add(hueBorder);
        _hueHost.Children.Add(hueCanvas);

        _hueHost.MouseLeftButtonDown += (_, e) =>
        {
            _draggingHue = true;
            _hueHost.CaptureMouse();
            UpdateHueFromPoint(e.GetPosition(_hueHost));
        };
        _hueHost.MouseMove += (_, e) =>
        {
            if (_draggingHue) UpdateHueFromPoint(e.GetPosition(_hueHost));
        };
        _hueHost.MouseLeftButtonUp += (_, _) =>
        {
            if (_draggingHue)
            {
                _draggingHue = false;
                _hueHost.ReleaseMouseCapture();
            }
        };

        Grid.SetColumn(_hueHost, 2);
        topGrid.Children.Add(_hueHost);

        // 右側: プレビュー比較 + HEX + R/G/B
        var rightStack = new StackPanel();

        // 新旧プレビュー
        var swatchGrid = new Grid { Height = 34, Margin = new Thickness(0, 0, 0, 10) };
        swatchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        swatchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _oldSwatch = new Border
        {
            Background = new SolidColorBrush(initialColor),
            CornerRadius = new CornerRadius(6, 0, 0, 6),
            BorderThickness = new Thickness(1, 1, 0, 1),
            ToolTip = "変更前の色"
        };
        _oldSwatch.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

        _newSwatch = new Border
        {
            Background = new SolidColorBrush(initialColor),
            CornerRadius = new CornerRadius(0, 6, 6, 0),
            BorderThickness = new Thickness(0, 1, 1, 1),
            ToolTip = "選択中の色"
        };
        _newSwatch.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

        Grid.SetColumn(_oldSwatch, 0);
        Grid.SetColumn(_newSwatch, 1);
        swatchGrid.Children.Add(_oldSwatch);
        swatchGrid.Children.Add(_newSwatch);
        rightStack.Children.Add(swatchGrid);

        // HEX 入力
        var hexRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        hexRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
        hexRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lblHex = CreateChannelLabel("HEX");
        _txtHex = new TextBox { Text = SelectedHex };
        _txtHex.TextChanged += (_, _) =>
        {
            if (_suppressUpdate) return;
            if (ColorAndTextFormatter.TryParseHexColor(_txtHex.Text, out System.Drawing.Color parsed))
            {
                Color c = Color.FromRgb(parsed.R, parsed.G, parsed.B);
                RgbToHsv(c, out _hue, out _saturation, out _value);
                SyncUiFromHsv(skipHexTextBox: true);
            }
        };
        Grid.SetColumn(lblHex, 0);
        Grid.SetColumn(_txtHex, 1);
        hexRow.Children.Add(lblHex);
        hexRow.Children.Add(_txtHex);
        rightStack.Children.Add(hexRow);

        // R / G / B 行
        rightStack.Children.Add(CreateRgbRow("R", out _sldR, out _txtR));
        rightStack.Children.Add(CreateRgbRow("G", out _sldG, out _txtG));
        rightStack.Children.Add(CreateRgbRow("B", out _sldB, out _txtB));

        Grid.SetColumn(rightStack, 4);
        topGrid.Children.Add(rightStack);
        cardStack.Children.Add(topGrid);

        // プリセットスウォッチ
        var presetLabel = new TextBlock
        {
            Text = "プリセットカラー",
            FontSize = 12,
            Margin = new Thickness(0, 2, 0, 6)
        };
        presetLabel.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        cardStack.Children.Add(presetLabel);

        var presetWrap = new WrapPanel();
        foreach (string hex in PresetHexColors)
        {
            Color pc = ParseWpfColor(hex, Colors.White);
            var sw = new Border
            {
                Width = 28,
                Height = 22,
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(pc),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                ToolTip = hex
            };
            sw.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");
            sw.MouseLeftButtonUp += (_, _) =>
            {
                RgbToHsv(pc, out _hue, out _saturation, out _value);
                SyncUiFromHsv();
            };
            presetWrap.Children.Add(sw);
        }
        cardStack.Children.Add(presetWrap);

        card.Child = cardStack;
        root.Children.Add(card);

        // 下部ボタン
        var btnBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var btnCancel = new Button
        {
            Content = "キャンセル",
            MinWidth = 100,
            Margin = new Thickness(0, 0, 10, 0),
            IsCancel = true
        };
        btnCancel.Click += (_, _) =>
        {
            DialogResult = false;
            Close();
        };

        var btnOk = new Button
        {
            Content = "決定",
            MinWidth = 110,
            IsDefault = true
        };
        btnOk.SetResourceReference(StyleProperty, "PrimaryActionButtonStyle");
        btnOk.Click += (_, _) =>
        {
            DialogResult = true;
            Close();
        };

        btnBar.Children.Add(btnCancel);
        btnBar.Children.Add(btnOk);
        root.Children.Add(btnBar);

        Content = root;
    }

    private Grid CreateRgbRow(string label, out Slider slider, out TextBox textBox)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });

        var lbl = CreateChannelLabel(label);
        var sld = new Slider
        {
            Minimum = 0,
            Maximum = 255,
            IsSnapToTickEnabled = true,
            TickFrequency = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 6, 0)
        };
        var txt = new TextBox
        {
            MinHeight = 24,
            Padding = new Thickness(4, 2, 4, 2),
            HorizontalContentAlignment = HorizontalAlignment.Right
        };

        sld.ValueChanged += (_, _) =>
        {
            if (_suppressUpdate) return;
            UpdateFromRgbSliders();
        };
        txt.TextChanged += (_, _) =>
        {
            if (_suppressUpdate) return;
            if (int.TryParse(txt.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
            {
                v = Math.Clamp(v, 0, 255);
                _suppressUpdate = true;
                sld.Value = v;
                _suppressUpdate = false;
                UpdateFromRgbSliders(skipChannelBox: txt);
            }
        };

        Grid.SetColumn(lbl, 0);
        Grid.SetColumn(sld, 1);
        Grid.SetColumn(txt, 2);
        g.Children.Add(lbl);
        g.Children.Add(sld);
        g.Children.Add(txt);

        slider = sld;
        textBox = txt;
        return g;
    }

    private static TextBlock CreateChannelLabel(string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        tb.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        return tb;
    }

    private void UpdateSvFromPoint(Point p)
    {
        _saturation = Math.Clamp(p.X / _svHost.Width, 0.0, 1.0);
        _value = Math.Clamp(1.0 - (p.Y / _svHost.Height), 0.0, 1.0);
        SyncUiFromHsv();
    }

    private void UpdateHueFromPoint(Point p)
    {
        _hue = Math.Clamp(p.Y / _hueHost.Height, 0.0, 1.0) * 360.0;
        if (_hue >= 360.0) _hue = 359.99;
        SyncUiFromHsv();
    }

    private void UpdateFromRgbSliders(TextBox? skipChannelBox = null)
    {
        Color c = Color.FromRgb((byte)_sldR.Value, (byte)_sldG.Value, (byte)_sldB.Value);
        RgbToHsv(c, out _hue, out _saturation, out _value);
        SyncUiFromHsv(skipChannelBox: skipChannelBox);
    }

    private void SyncUiFromHsv(bool skipHexTextBox = false, TextBox? skipChannelBox = null)
    {
        _suppressUpdate = true;
        try
        {
            Color pureHue = HsvToRgb(_hue, 1.0, 1.0);
            _svHueBase.Background = new SolidColorBrush(pureHue);

            Color current = HsvToRgb(_hue, _saturation, _value);
            SelectedHex = FormatHex(current);
            _newSwatch.Background = new SolidColorBrush(current);

            Canvas.SetLeft(_svThumb, _saturation * _svHost.Width - _svThumb.Width / 2.0);
            Canvas.SetTop(_svThumb, (1.0 - _value) * _svHost.Height - _svThumb.Height / 2.0);
            Canvas.SetTop(_hueThumb, Math.Clamp((_hue / 360.0) * _hueHost.Height - _hueThumb.Height / 2.0, 0, _hueHost.Height - _hueThumb.Height));

            if (!skipHexTextBox)
            {
                _txtHex.Text = SelectedHex;
            }

            _sldR.Value = current.R;
            _sldG.Value = current.G;
            _sldB.Value = current.B;

            if (!ReferenceEquals(skipChannelBox, _txtR)) _txtR.Text = current.R.ToString(CultureInfo.InvariantCulture);
            if (!ReferenceEquals(skipChannelBox, _txtG)) _txtG.Text = current.G.ToString(CultureInfo.InvariantCulture);
            if (!ReferenceEquals(skipChannelBox, _txtB)) _txtB.Text = current.B.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _suppressUpdate = false;
        }
    }

    private static Color ParseWpfColor(string hex, Color fallback)
    {
        if (ColorAndTextFormatter.TryParseHexColor(hex, out System.Drawing.Color c))
        {
            return Color.FromRgb(c.R, c.G, c.B);
        }
        return fallback;
    }

    private static string FormatHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static void RgbToHsv(Color c, out double h, out double s, out double v)
    {
        double r = c.R / 255.0;
        double g = c.G / 255.0;
        double b = c.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double d = max - min;

        v = max;
        s = max <= 1e-9 ? 0.0 : d / max;

        if (d <= 1e-9)
        {
            h = 0.0;
            return;
        }

        if (Math.Abs(max - r) < 1e-9)
        {
            h = 60.0 * (((g - b) / d) % 6.0);
        }
        else if (Math.Abs(max - g) < 1e-9)
        {
            h = 60.0 * (((b - r) / d) + 2.0);
        }
        else
        {
            h = 60.0 * (((r - g) / d) + 4.0);
        }

        if (h < 0) h += 360.0;
    }

    private static Color HsvToRgb(double h, double s, double v)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        s = Math.Clamp(s, 0.0, 1.0);
        v = Math.Clamp(v, 0.0, 1.0);

        double c = v * s;
        double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        double m = v - c;

        (double r1, double g1, double b1) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };

        return Color.FromRgb(
            (byte)Math.Clamp((int)Math.Round((r1 + m) * 255.0), 0, 255),
            (byte)Math.Clamp((int)Math.Round((g1 + m) * 255.0), 0, 255),
            (byte)Math.Clamp((int)Math.Round((b1 + m) * 255.0), 0, 255));
    }
}
