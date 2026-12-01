using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace ClaimCRAFTs;

/// <summary>
/// Drag visuals are ordinary WPF controls drawn in the dedicated DragSurface
/// Canvas immediately above the scrolling categories. Previous AdornerLayer
/// previews could silently fail or end up beneath the scroll viewport; this
/// implementation does not depend on adorners or Windows native drag/drop.
/// </summary>
public partial class PassiveWindow
{
    private Border? _dragGhost;
    private Point _dragGrabOffset;

    private void BeginDragGhost(FrameworkElement element, Point grabPosition)
    {
        EndDragGhost();
        var viewportWidth = DragSurface.ActualWidth;
        var viewportHeight = DragSurface.ActualHeight;
        if (viewportWidth < 10 || viewportHeight < 10 ||
            element.ActualWidth < 1 || element.ActualHeight < 1) return;

        var scale = PreviewScale(new Size(element.ActualWidth, element.ActualHeight),
            new Size(viewportWidth, viewportHeight));
        var width = Math.Max(1, element.ActualWidth * scale);
        var height = Math.Max(1, element.ActualHeight * scale);
        _dragGrabOffset = new Point(
            Math.Clamp(grabPosition.X * scale, 0, width - .001),
            Math.Clamp(grabPosition.Y * scale, 0, height - .001));

        UIElement content;
        try
        {
            // Capture BEFORE dimming the original. The snapshot is independent
            // of visual-tree changes and never fades when the source is dimmed.
            var bitmap = Capture(element, width, height);
            content = new Image
            {
                Source = bitmap, Width = width, Height = height,
                Stretch = Stretch.Fill, SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
        }
        catch (Exception)
        {
            // Even if a video driver refuses to render a bitmap, users see a
            // clearly moving box instead of a barely visible selection outline.
            content = new Border
            {
                Width = width, Height = height,
                Background = new SolidColorBrush(Color.FromRgb(32, 42, 55)),
                Child = new TextBlock
                {
                    Text = "Moving box", Foreground = Brushes.White,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
        }

        _dragGhost = new Border
        {
            Width = width, Height = height,
            Child = content,
            BorderBrush = new SolidColorBrush(Color.FromRgb(84, 221, 235)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(Color.FromRgb(26, 32, 43)),
            Opacity = .94,
            IsHitTestVisible = false,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black, Opacity = .48,
                BlurRadius = 12, ShadowDepth = 5, Direction = 270
            }
        };
        RenderOptions.SetBitmapScalingMode(_dragGhost, BitmapScalingMode.HighQuality);
        DragSurface.Children.Add(_dragGhost);
        MoveDragGhostToCursor();
    }

    private static BitmapSource Capture(FrameworkElement source,
        double width, double height)
    {
        var dpi = VisualTreeHelper.GetDpi(source);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            var brush = new VisualBrush(source)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, source.ActualWidth, source.ActualHeight),
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, width, height)
            };
            context.DrawRectangle(brush, null, new Rect(0, 0, width, height));
        }
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(width * dpi.DpiScaleX)),
            Math.Max(1, (int)Math.Ceiling(height * dpi.DpiScaleY)),
            96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        bitmap.Freeze();
        return bitmap;
    }

    private void MoveDragGhostToCursor()
    {
        if (_dragGhost is null) return;
        var point = Mouse.GetPosition(DragSurface);
        var origin = ConfinePreview(point, _dragGrabOffset,
            new Size(_dragGhost.Width, _dragGhost.Height),
            new Size(DragSurface.ActualWidth, DragSurface.ActualHeight));
        Canvas.SetLeft(_dragGhost, origin.X);
        Canvas.SetTop(_dragGhost, origin.Y);
    }

    private void EndDragGhost()
    {
        if (_dragGhost is not null)
        {
            DragSurface.Children.Remove(_dragGhost);
            _dragGhost.Effect = null;
        }
        _dragGhost = null;
    }

    internal static double PreviewScale(Size source, Size viewport)
    {
        if (source.Width <= 0 || source.Height <= 0 ||
            viewport.Width <= 0 || viewport.Height <= 0) return 1;
        return Math.Min(1, Math.Min(
            Math.Max(1, viewport.Width - 8) / source.Width,
            Math.Max(1, viewport.Height - 8) / source.Height));
    }

    internal static Point ConfinePreview(
        Point pointer, Point grabOffset, Size box, Size viewport)
    {
        return new Point(
            Math.Clamp(pointer.X - grabOffset.X, 0, Math.Max(0, viewport.Width - box.Width)),
            Math.Clamp(pointer.Y - grabOffset.Y, 0, Math.Max(0, viewport.Height - box.Height)));
    }
}
