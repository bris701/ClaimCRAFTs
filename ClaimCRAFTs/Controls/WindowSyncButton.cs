using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaimCRAFTs.Controls;

/// <summary>
/// A right-aligned informational label with a bare clickable padlock glyph.
/// No enclosing square button chrome; the control survives summary updates.
/// </summary>
public sealed class WindowSyncButton : StackPanel
{
    private readonly Path _shackle;
    private readonly Border _body;
    private readonly Button _button;
    private readonly Action<bool> _changed;
    private bool _locked;

    public WindowSyncButton(bool locked, Action<bool> changed)
    {
        _changed = changed;
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Right;
        Margin = new Thickness(0);

        Children.Add(new TextBlock
        {
            Text = "Sync windows",
            Foreground = Brushes.White,
            FontSize = 10.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 3, 0)
        });

        var icon = new Viewbox { Width = 17, Height = 17, Stretch = Stretch.Uniform };
        var vector = new Canvas { Width = 18, Height = 18 };
        _shackle = new Path
        {
            Stroke = Brushes.White, StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        _body = new Border
        {
            Width = 12, Height = 9, CornerRadius = new CornerRadius(1.5)
        };
        Canvas.SetLeft(_body, 3);
        Canvas.SetTop(_body, 8);
        vector.Children.Add(_shackle);
        vector.Children.Add(_body);
        icon.Child = vector;

        // A content-only template removes the button's background rectangle.
        var template = new ControlTemplate(typeof(Button));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        template.VisualTree = presenter;

        _button = new Button
        {
            Template = template,
            Width = 18, Height = 23,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Content = icon,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Focusable = true
        };
        _button.Click += (_, _) => _changed(!_locked);
        Children.Add(_button);
        SetLocked(locked);
    }

    public void SetLocked(bool locked)
    {
        _locked = locked;
        _shackle.Data = Geometry.Parse(locked
            ? "M 5,8 L 5,5 C 5,0 13,0 13,5 L 13,8"
            : "M 5,8 L 5,5 C 5,0 13,0 13,5");
        _body.Background = new SolidColorBrush(Color.FromRgb(
            locked ? (byte)31 : (byte)80,
            locked ? (byte)112 : (byte)94,
            locked ? (byte)70 : (byte)110));
        _button.ToolTip = locked
            ? "Locked: membership filters are synchronized. Click to unlock."
            : "Unlocked: membership filters are independent. Click to synchronize.";
    }
}
