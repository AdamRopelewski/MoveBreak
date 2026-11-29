using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MoveBreak.Controls;

internal sealed class NumberStepper : Border
{
    private readonly System.Windows.Controls.TextBox _box;
    private int _minimum;
    private int _maximum = 100;
    private int _value;

    public int Minimum
    {
        get => _minimum;
        set { _minimum = value; Value = _value; }
    }

    public int Maximum
    {
        get => _maximum;
        set { _maximum = value; Value = _value; }
    }

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, _minimum, _maximum);
            _box.Text = _value.ToString(CultureInfo.InvariantCulture);
        }
    }

    public NumberStepper()
    {
        Background = Theme.Field;
        BorderBrush = Theme.LineStrong;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(5);
        Width = 132;
        Height = 34;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });

        var minus = StepButton("−");
        minus.Click += (_, _) => Value--;
        Grid.SetColumn(minus, 0);
        grid.Children.Add(minus);

        _box = new System.Windows.Controls.TextBox
        {
            Background = System.Windows.Media.Brushes.Transparent,
            Foreground = Theme.Text,
            CaretBrush = Theme.Accent,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"),
            FontSize = 13
        };
        _box.LostFocus += (_, _) => CommitText();
        _box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Up) { Value++; e.Handled = true; }
            else if (e.Key == Key.Down) { Value--; e.Handled = true; }
            else if (e.Key == Key.Enter) { CommitText(); e.Handled = true; }
        };
        Grid.SetColumn(_box, 1);
        grid.Children.Add(_box);

        var plus = StepButton("+");
        plus.Click += (_, _) => Value++;
        Grid.SetColumn(plus, 2);
        grid.Children.Add(plus);

        MouseWheel += (_, e) =>
        {
            Value += e.Delta > 0 ? 1 : -1;
            e.Handled = true;
        };

        Child = grid;
    }

    private void CommitText()
    {
        if (int.TryParse(_box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            Value = parsed;
        else
            Value = _value;
    }

    private static System.Windows.Controls.Button StepButton(string text)
    {
        var btn = new System.Windows.Controls.Button
        {
            Content = text,
            Background = System.Windows.Media.Brushes.Transparent,
            Foreground = Theme.Soft,
            BorderThickness = new Thickness(0),
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Cursor = System.Windows.Input.Cursors.Hand,
            Focusable = false,
            Padding = new Thickness(0)
        };
        return btn;
    }
}
