using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace RenameEverything.UI;

/// <summary>
/// Controle numérico Fluent com caixa editável, botões de incremento/decremento (RepeatButton),
/// suporte às setas do teclado (↑/↓, PageUp/PageDown) e roda do mouse.
/// </summary>
public sealed class NumericStepper : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(int), typeof(NumericStepper),
            new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(int), typeof(NumericStepper), new PropertyMetadata(1));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(int), typeof(NumericStepper), new PropertyMetadata(999));

    public static readonly DependencyProperty StepProperty =
        DependencyProperty.Register(nameof(Step), typeof(int), typeof(NumericStepper), new PropertyMetadata(1));

    public event RoutedEventHandler? ValueChanged;

    private readonly TextBox _textBox;
    private bool _syncingText;

    public int Value
    {
        get => (int)GetValue(ValueProperty);
        set => SetValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));
    }

    public int Minimum
    {
        get => (int)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public int Maximum
    {
        get => (int)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public int Step
    {
        get => (int)GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    public NumericStepper()
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            SnapsToDevicePixels = true
        };
        border.SetResourceReference(Border.BackgroundProperty, "InputBgBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "BorderBrushTheme");

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });

        var btnMinus = CreateStepButton("◀", -1, new CornerRadius(4, 0, 0, 4));
        Grid.SetColumn(btnMinus, 0);

        _textBox = new TextBox
        {
            Text = Value.ToString(),
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(2, 3, 2, 3),
            FontSize = 12.5
        };
        _textBox.TextChanged += OnTextBoxTextChanged;
        _textBox.PreviewKeyDown += OnTextBoxPreviewKeyDown;
        _textBox.PreviewMouseWheel += OnPreviewMouseWheel;
        _textBox.LostFocus += (_, _) => SyncTextFromValue();
        Grid.SetColumn(_textBox, 1);

        var btnPlus = CreateStepButton("▶", +1, new CornerRadius(0, 4, 4, 0));
        Grid.SetColumn(btnPlus, 2);

        grid.Children.Add(btnMinus);
        grid.Children.Add(_textBox);
        grid.Children.Add(btnPlus);

        border.Child = grid;
        Content = border;
    }

    private RepeatButton CreateStepButton(string symbol, int direction, CornerRadius corners)
    {
        var btn = new RepeatButton
        {
            Content = symbol,
            Delay = 350,
            Interval = 60,
            FontSize = 9.5,
            Cursor = Cursors.Hand,
            Focusable = false,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0)
        };
        btn.SetResourceReference(ForegroundProperty, "TextSecondaryBrush");
        btn.SetResourceReference(BackgroundProperty, "CardBrush");

        var tpl = new ControlTemplate(typeof(RepeatButton));
        var bdFactory = new FrameworkElementFactory(typeof(Border), "Bd");
        bdFactory.SetValue(Border.CornerRadiusProperty, corners);
        bdFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
        cpFactory.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cpFactory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bdFactory.AppendChild(cpFactory);
        tpl.VisualTree = bdFactory;

        var hoverTrigger = new Trigger { Property = IsMouseOverProperty, Value = true };
        hoverTrigger.Setters.Add(new Setter(BackgroundProperty, new DynamicResourceExtension("HoverBrush"), "Bd"));
        tpl.Triggers.Add(hoverTrigger);

        btn.Template = tpl;
        btn.Click += (_, _) =>
        {
            Adjust(direction * Step);
            _textBox.Focus();
        };
        return btn;
    }

    private void Adjust(int delta)
    {
        int next = Math.Clamp(Value + delta, Minimum, Maximum);
        if (next != Value)
            Value = next;
        else
            ValueChanged?.Invoke(this, new RoutedEventArgs());
    }

    private void OnTextBoxTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingText) return;
        string raw = _textBox.Text.Trim();
        if (int.TryParse(raw, out int parsed))
        {
            int clamped = Math.Clamp(parsed, Minimum, Maximum);
            if (clamped != Value)
            {
                _syncingText = true;
                SetValue(ValueProperty, clamped);
                _syncingText = false;
            }
            else
            {
                ValueChanged?.Invoke(this, new RoutedEventArgs());
            }
        }
    }

    private void OnTextBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Up) { Adjust(Step); e.Handled = true; }
        else if (e.Key == Key.Down) { Adjust(-Step); e.Handled = true; }
        else if (e.Key == Key.PageUp) { Adjust(Step * 10); e.Handled = true; }
        else if (e.Key == Key.PageDown) { Adjust(-Step * 10); e.Handled = true; }
        else if (e.Key == Key.Right && _textBox.CaretIndex == _textBox.Text.Length && _textBox.SelectionLength == 0)
        {
            Adjust(Step);
            e.Handled = true;
        }
        else if (e.Key == Key.Left && _textBox.CaretIndex == 0 && _textBox.SelectionLength == 0)
        {
            Adjust(-Step);
            e.Handled = true;
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        Adjust(e.Delta > 0 ? Step : -Step);
        e.Handled = true;
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NumericStepper stepper)
        {
            stepper.SyncTextFromValue();
            stepper.ValueChanged?.Invoke(stepper, new RoutedEventArgs());
        }
    }

    private void SyncTextFromValue()
    {
        if (_syncingText) return;
        _syncingText = true;
        string s = Value.ToString();
        if (_textBox.Text != s)
        {
            _textBox.Text = s;
            _textBox.CaretIndex = s.Length;
        }
        _syncingText = false;
    }
}
