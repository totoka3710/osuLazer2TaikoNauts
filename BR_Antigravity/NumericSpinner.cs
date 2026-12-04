using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace BeatmapRespacer;

/// <summary>
/// 数値専用入力＋右端上下スピナーボタン（HTML input[type=number] 風）の WPF コントロール。
/// </summary>
public sealed class NumericSpinner : Border
{
    private readonly bool _isInteger;
    private readonly double _min;
    private readonly double _max;
    private readonly double _step;
    private readonly TextBox _textBox;
    private double _lastValidValue;
    private bool _suppressTextChange;

    public double Value
    {
        get => TryParseCurrent(out double v) ? Math.Clamp(v, _min, _max) : _lastValidValue;
        set
        {
            double clamped = Math.Clamp(value, _min, _max);
            if (_isInteger) clamped = Math.Round(clamped);
            _lastValidValue = clamped;
            SetTextFormatted(clamped);
        }
    }

    public int IntValue
    {
        get => (int)Math.Round(Value);
        set => Value = value;
    }

    public bool TryGetValidValue(out double value)
    {
        if (TryParseCurrent(out double parsed) && parsed >= _min && parsed <= _max)
        {
            value = _isInteger ? Math.Round(parsed) : parsed;
            return true;
        }
        value = _lastValidValue;
        return false;
    }

    public NumericSpinner(
        bool isInteger,
        double min,
        double max,
        double step,
        double initialValue,
        double width = 112)
    {
        _isInteger = isInteger;
        _min = min;
        _max = max;
        _step = step;
        _lastValidValue = Math.Clamp(initialValue, min, max);

        Width = width;
        Height = 30;
        CornerRadius = new CornerRadius(5);
        BorderThickness = new Thickness(1);
        SnapsToDevicePixels = true;
        HorizontalAlignment = HorizontalAlignment.Left;
        SetResourceReference(BackgroundProperty, "InputBgBrush");
        SetResourceReference(BorderBrushProperty, "InputBorderBrush");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });

        _textBox = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(8, 0, 4, 0),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
            FontSize = 13
        };
        _textBox.SetResourceReference(TextBox.ForegroundProperty, "PrimaryTextBrush");
        _textBox.SetResourceReference(TextBox.CaretBrushProperty, "PrimaryTextBrush");
        // TextBox の独自外枠を描画しないシンプルなテンプレート
        _textBox.Template = BuildBorderlessTextBoxTemplate();

        _textBox.PreviewTextInput += TextBox_PreviewTextInput;
        _textBox.PreviewKeyDown += TextBox_PreviewKeyDown;
        DataObject.AddPastingHandler(_textBox, TextBox_OnPaste);
        _textBox.GotKeyboardFocus += (_, _) => SetResourceReference(BorderBrushProperty, "AccentBrush");
        _textBox.LostKeyboardFocus += (_, _) =>
        {
            SetResourceReference(BorderBrushProperty, "InputBorderBrush");
            NormalizeAndClampText();
        };
        _textBox.TextChanged += (_, _) =>
        {
            if (_suppressTextChange) return;
            if (TryParseCurrent(out double parsed) && parsed >= _min && parsed <= _max)
            {
                _lastValidValue = _isInteger ? Math.Round(parsed) : parsed;
            }
        };

        // 右端スピナー（上・下 2 段）
        var spinnerBorder = new Border
        {
            BorderThickness = new Thickness(1, 0, 0, 0),
            CornerRadius = new CornerRadius(0, 4, 4, 0),
            ClipToBounds = true
        };
        spinnerBorder.SetResourceReference(Border.BorderBrushProperty, "InputBorderBrush");

        var spinnerGrid = new Grid();
        spinnerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        spinnerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) });
        spinnerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var btnUp = CreateSpinnerButton("▲", () => StepBy(+_step));
        var divider = new Border();
        divider.SetResourceReference(Border.BackgroundProperty, "InputBorderBrush");
        var btnDown = CreateSpinnerButton("▼", () => StepBy(-_step));

        Grid.SetRow(btnUp, 0);
        Grid.SetRow(divider, 1);
        Grid.SetRow(btnDown, 2);
        spinnerGrid.Children.Add(btnUp);
        spinnerGrid.Children.Add(divider);
        spinnerGrid.Children.Add(btnDown);
        spinnerBorder.Child = spinnerGrid;

        Grid.SetColumn(_textBox, 0);
        Grid.SetColumn(spinnerBorder, 1);
        grid.Children.Add(_textBox);
        grid.Children.Add(spinnerBorder);

        Child = grid;

        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1.0 : 0.45;
        SetTextFormatted(_lastValidValue);
    }

    private void StepBy(double delta)
    {
        double current = TryParseCurrent(out double parsed) ? parsed : _lastValidValue;
        double next = current + delta;
        if (_isInteger)
        {
            next = Math.Round(next);
        }
        else
        {
            next = Math.Round(next, 2, MidpointRounding.AwayFromZero);
        }

        Value = Math.Clamp(next, _min, _max);
    }

    private void NormalizeAndClampText()
    {
        if (TryParseCurrent(out double parsed))
        {
            Value = Math.Clamp(parsed, _min, _max);
        }
        else
        {
            SetTextFormatted(_lastValidValue);
        }
    }

    private bool TryParseCurrent(out double result)
    {
        string raw = _textBox.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            result = _lastValidValue;
            return false;
        }

        if (_isInteger)
        {
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv))
            {
                result = iv;
                return true;
            }
            result = _lastValidValue;
            return false;
        }

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv)
            && !double.IsNaN(dv) && !double.IsInfinity(dv))
        {
            result = dv;
            return true;
        }

        result = _lastValidValue;
        return false;
    }

    private void SetTextFormatted(double val)
    {
        _suppressTextChange = true;
        try
        {
            _textBox.Text = _isInteger
                ? ((int)Math.Round(val)).ToString(CultureInfo.InvariantCulture)
                : Math.Round(val, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture);
            _textBox.CaretIndex = _textBox.Text.Length;
        }
        finally
        {
            _suppressTextChange = false;
        }
    }

    private void TextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Text)) return;

        foreach (char c in e.Text)
        {
            if (char.IsDigit(c)) continue;
            if (!_isInteger && c == '.')
            {
                string current = _textBox.Text;
                string selected = _textBox.SelectedText ?? "";
                string remaining = current.Remove(_textBox.SelectionStart, selected.Length);
                if (!remaining.Contains('.')) continue;
            }
            e.Handled = true;
            return;
        }
    }

    private void TextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Up)
        {
            StepBy(+_step);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            StepBy(-_step);
            e.Handled = true;
        }
    }

    private void TextBox_OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        string pasted = (e.DataObject.GetData(DataFormats.Text) as string)?.Trim() ?? "";
        bool valid = _isInteger
            ? int.TryParse(pasted, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv) && iv >= 0
            : double.TryParse(pasted, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv) && dv >= 0;

        if (!valid)
        {
            e.CancelCommand();
        }
    }

    private static RepeatButton CreateSpinnerButton(string glyph, Action onClick)
    {
        var btn = new RepeatButton
        {
            Content = glyph,
            Delay = 350,
            Interval = 60,
            FontSize = 7.5,
            Focusable = false,
            Cursor = Cursors.Hand,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Template = BuildSpinnerButtonTemplate()
        };
        btn.SetResourceReference(Control.BackgroundProperty, "ButtonBgBrush");
        btn.SetResourceReference(Control.ForegroundProperty, "SecondaryTextBrush");
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static ControlTemplate BuildBorderlessTextBoxTemplate()
    {
        var template = new ControlTemplate(typeof(TextBox));
        var scroll = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        scroll.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        scroll.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
        template.VisualTree = scroll;
        return template;
    }

    private static ControlTemplate BuildSpinnerButtonTemplate()
    {
        var template = new ControlTemplate(typeof(RepeatButton));
        var bd = new FrameworkElementFactory(typeof(Border), "Bd");
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);

        template.VisualTree = bd;

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ButtonHoverBgBrush"), "Bd"));
        hover.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("PrimaryTextBrush")));
        template.Triggers.Add(hover);

        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentBrush"), "Bd"));
        pressed.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
        template.Triggers.Add(pressed);

        return template;
    }
}
