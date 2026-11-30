using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaimCRAFTs.Controls;

/// <summary>One consistent lightweight lock/unlock control for shared membership filters.</summary>
public sealed class WindowSyncButton : Button
{
    public WindowSyncButton(bool locked, Action<bool> changed)
    {
        Height = 27;
        Padding = new Thickness(7, 3, 7, 3);
        Margin = new Thickness(2, 0, 0, 0);
        BorderThickness = new Thickness(0);
        Background = new SolidColorBrush(Color.FromRgb(41, 51, 66));
        Foreground = Brushes.White;
        FontSize = 10.5;
        Cursor = Cursors.Hand;
        ToolTip = locked
            ? "Locked: membership filters stay in sync. Click to unlock."
            : "Unlocked: each window has separate membership filters. Click to sync.";
        var label = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        var icon = new Viewbox { Width = 14, Height = 14, Margin = new Thickness(0, 0, 5, 0) };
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
            Background = new SolidColorBrush(Color.FromRgb(locked ? (byte)31 : (byte)80,
                locked ? (byte)112 : (byte)94, locked ? (byte)70 : (byte)110))
        };
        Canvas.SetLeft(body, 3); Canvas.SetTop(body, 8);
        vector.Children.Add(shackle);
        vector.Children.Add(body);
        icon.Child = vector;
        label.Children.Add(icon);
        label.Children.Add(new TextBlock
        {
            Text = "Sync windows", Foreground = Brushes.White,
            FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center
        });
        Content = label;
        Click += (_, _) => changed(!locked);
    }
}
