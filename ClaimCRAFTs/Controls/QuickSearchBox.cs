using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ClaimCRAFTs.Controls;

// The input itself is kept alive across data refreshes, just like the character picker.
public sealed class QuickSearchBox : Grid
{
    private readonly TextBox _input;
    private readonly TextBlock _placeholder;
    private readonly DispatcherTimer _delay = new() { Interval = TimeSpan.FromMilliseconds(85) };
    private bool _resetting;

    public QuickSearchBox(string text, Action<string> changed)
    {
        Height = 27;
        _input = new TextBox
        {
            Style = (Style)Application.Current.FindResource("DarkTextBox"),
            Height = 27, FontSize = 11.5, Padding = new Thickness(6, 3, 6, 3),
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(52, 65, 81)),
            Text = text,
            ToolTip = "Filter crafts by item or character name"
        };
        _placeholder = new TextBlock
        {
            Text = "Quick-Search", FontSize = 11.5,
            Foreground = new SolidColorBrush(Color.FromRgb(145, 158, 173)),
            Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        Children.Add(_input);
        Children.Add(_placeholder);
        void UpdateHint() => _placeholder.Visibility =
            _input.Text.Length == 0 && !_input.IsKeyboardFocusWithin
                ? Visibility.Visible : Visibility.Collapsed;
        _delay.Tick += (_, _) =>
        {
            _delay.Stop();
            if (IsLoaded) changed(_input.Text);
        };
        _input.GotKeyboardFocus += (_, _) => UpdateHint();
        _input.LostKeyboardFocus += (_, _) => UpdateHint();
        _input.TextChanged += (_, _) =>
        {
            UpdateHint();
            if (_resetting) return;
            _delay.Stop();
            _delay.Start();
        };
        Unloaded += (_, _) => _delay.Stop();
        UpdateHint();
    }

    public void Reset()
    {
        _delay.Stop();
        _resetting = true;
        try { _input.Text = ""; }
        finally { _resetting = false; }
    }
}
