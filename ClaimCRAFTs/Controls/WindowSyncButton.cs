using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaimCRAFTs.Controls;

/// <summary>Text is informational. Only the small padlock is clickable.</summary>
public sealed class WindowSyncButton : StackPanel
{
    public WindowSyncButton(bool locked, Action<bool> changed)
    {
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new Thickness(3, 0, 0, 0);

        Children.Add(new TextBlock
        {
            Text = "Sync windows",
            Foreground = Brushes.White,
            FontSize = 10.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0)
        });

        var icon = new Viewbox { Width = 15, Height = 15 };
        var vector = new Canvas { Width = 18, Height = 18 };
        var shackle = new Path
        {
            Data = Geometry.Parse(locked
                ? "M 5,8 L 5,5 C 5,0 13,0 13,5 L 13,8"
                : "M 5,8 L 5,5 C 5,0 13,0 13,5"),
            Stroke = Brushes.White, StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        var body = new Border
        {
            Width = 12, Height = 9, CornerRadius = new CornerRadius(1.5),
            Background = new SolidColorBrush(Color.FromRgb(
                locked ? (byte)31 : (byte)80,
                locked ? (byte)112 : (byte)94,
                locked ? (byte)70 : (byte)110))
        };
        Canvas.SetLeft(body, 3);
        Canvas.SetTop(body, 8);
        vector.Children.Add(shackle);
        vector.Children.Add(body);
        icon.Child = vector;

        var button = new Button
        {
            Style = (Style)Application.Current.FindResource("PrimaryButton"),
            Width = 25, Height = 24, Padding = new Thickness(5, 4, 5, 4),
            Background = Brushes.Transparent, Content = icon,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = locked
                ? "Locked: membership filters are synchronized. Click to unlock."
                : "Unlocked: membership filters are independent. Click to synchronize.",
            Focusable = true
        };
        button.Click += (_, _) => changed(!locked);
        Children.Add(button);
    }
}
