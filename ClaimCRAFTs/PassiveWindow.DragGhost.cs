using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClaimCRAFTs;

/// <summary>
/// A single bitmap captured at drag start. The lightweight overlay follows the
/// pointer, while the actual cards/categories are reordered using existing WPF
/// controls. No per-frame bitmap rendering or additional windows are required.
/// </summary>
public partial class PassiveWindow
{
    private DragGhostAdorner? _dragGhost;
    private AdornerLayer? _dragLayer;

    private void BeginDragGhost(FrameworkElement element, Point grabPosition)
    {
        EndDragGhost();
        var layer = AdornerLayer.GetAdornerLayer(CategoryScroll);
        if (layer is null || element.ActualWidth < 1 || element.ActualHeight < 1)
            return;
        try
        {
            _dragGhost = new DragGhostAdorner(CategoryScroll, element, grabPosition);
            _dragLayer = layer;
            layer.Add(_dragGhost);
            MoveDragGhostToCursor();
        }
        catch (Exception)
        {
            // The visual preview is optional; the real drop/reorder still works
            // if a display driver cannot capture the snapshot.
            EndDragGhost();
        }
    }

    private void DragGhostRendering(object? sender, EventArgs e) => MoveDragGhostToCursor();

    private void MoveDragGhostToCursor()
    {
        if (_dragGhost is null || _dragLayer is null || !GetCursorPos(out var cursor))
            return;
        var local = CategoryScroll.PointFromScreen(new Point(cursor.X, cursor.Y));
        _dragGhost.SetPosition(local);
        _dragLayer.Update(CategoryScroll);
    }

    private void EndDragGhost()
    {
        if (_dragGhost is not null) _dragLayer?.Remove(_dragGhost);
        _dragGhost = null;
        _dragLayer = null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorPoint { public int X, Y; }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out CursorPoint point);
}

/// <summary>
/// Scales entire station/player boxes to fit the scroll viewport so the
/// whole box is visible while preventing enormous bitmap allocations.
/// </summary>
internal sealed class DragGhostAdorner : Adorner
{
    private readonly VisualCollection _children;
    private readonly Border _ghost;
    private readonly Point _anchor;
    private Point _cursor;
    private readonly double _width;
    private readonly double _height;

    public DragGhostAdorner(UIElement adorned, FrameworkElement source, Point anchor)
        : base(adorned)
    {
        IsHitTestVisible = false;
        // Always capture the ENTIRE station/player box, not just its top-left
        // 350x170 fragment. Scale oversized stations down as a whole so drag
        // bitmaps remain bounded even when a station has hundreds of crafts.
        var sourceWidth = Math.Max(1, source.ActualWidth);
        var sourceHeight = Math.Max(1, source.ActualHeight);
        var viewportWidth = Math.Max(1, adorned.RenderSize.Width - 10);
        var viewportHeight = Math.Max(1, adorned.RenderSize.Height - 10);
        var scale = Math.Min(1, Math.Min(viewportWidth / sourceWidth, viewportHeight / sourceHeight));
        _width = Math.Max(1, sourceWidth * scale);
        _height = Math.Max(1, sourceHeight * scale);
        _anchor = new Point(Math.Clamp(anchor.X * scale, 0, _width - 1),
                            Math.Clamp(anchor.Y * scale, 0, _height - 1));
        var bitmap = Capture(source, sourceWidth, sourceHeight, _width, _height);
        _ghost = new Border
        {
            Child = new Image { Source = bitmap, Width = _width, Height = _height,
                                Stretch = Stretch.Fill },
            Width = _width, Height = _height,
            BorderBrush = new SolidColorBrush(Color.FromRgb(135, 148, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Background = new SolidColorBrush(Color.FromRgb(26, 32, 43)),
            Opacity = .90,
            IsHitTestVisible = false
        };
        _children = new VisualCollection(this) { _ghost };
    }

    private static ImageSource Capture(FrameworkElement source, double sourceWidth,
        double sourceHeight, double width, double height)
    {
        var dpi = VisualTreeHelper.GetDpi(source);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            var brush = new VisualBrush(source)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(0, 0, sourceWidth, sourceHeight),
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

    public void SetPosition(Point position)
    {
        // The entire scaled box stays inside the Passives scroll viewport.
        var maxX = Math.Max(0, AdornedElement.RenderSize.Width - _width);
        var maxY = Math.Max(0, AdornedElement.RenderSize.Height - _height);
        _cursor = new Point(
            Math.Clamp(position.X - _anchor.X, 0, maxX) + _anchor.X,
            Math.Clamp(position.Y - _anchor.Y, 0, maxY) + _anchor.Y);
        InvalidateArrange();
    }

    protected override int VisualChildrenCount => _children.Count;
    protected override Visual GetVisualChild(int index) => _children[index];

    protected override Size MeasureOverride(Size constraint)
    {
        _ghost.Measure(new Size(_width, _height));
        return new Size(_width, _height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _ghost.Arrange(new Rect(0, 0, _width, _height));
        return finalSize;
    }

    public override GeneralTransform GetDesiredTransform(GeneralTransform transform)
    {
        var group = new GeneralTransformGroup();
        group.Children.Add(transform);
        group.Children.Add(new TranslateTransform(_cursor.X - _anchor.X,
                                                 _cursor.Y - _anchor.Y));
        return group;
    }
}
