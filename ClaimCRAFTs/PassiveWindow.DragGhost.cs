using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ClaimCRAFTs;

/// <summary>
/// Drag the ACTUAL player/station WPF element on a dedicated, clipped overlay.
/// Its original layout slot receives a same-sized placeholder. No bitmap copy,
/// adorner, or operating-system drag/drop is involved.
/// </summary>
public partial class PassiveWindow
{
    private FrameworkElement? _dragGhost;
    private Panel? _dragParent;
    private Border? _dragPlaceholder;
    private Point _dragGrabOffset;
    private double _dragOldWidth;
    private double _dragOldHeight;
    private Thickness _dragOldMargin;
    private Transform? _dragOldTransform;
    private Point _dragOldTransformOrigin;
    private Effect? _dragOldEffect;
    private double _dragOldOpacity;

    private bool BeginDragGhost(FrameworkElement element, Point grabPosition)
    {
        EndDragGhost();
        var parent = element.Parent as Panel;
        var index = parent?.Children.IndexOf(element) ?? -1;
        var viewportWidth = DragSurface.ActualWidth;
        var viewportHeight = DragSurface.ActualHeight;
        if (parent is null || index < 0 ||
            viewportWidth < 10 || viewportHeight < 10 ||
            element.ActualWidth < 1 || element.ActualHeight < 1) return false;

        var width = element.ActualWidth;
        var height = element.ActualHeight;
        var scale = PreviewScale(new Size(width, height),
            new Size(viewportWidth, viewportHeight));
        _dragParent = parent;
        _dragOldWidth = element.Width;
        _dragOldHeight = element.Height;
        _dragOldMargin = element.Margin;
        _dragOldTransform = element.RenderTransform;
        _dragOldTransformOrigin = element.RenderTransformOrigin;
        _dragOldEffect = element.Effect;
        _dragOldOpacity = element.Opacity;
        _dragGrabOffset = new Point(
            Math.Clamp(grabPosition.X * scale, 0, Math.Max(0, width * scale - .001)),
            Math.Clamp(grabPosition.Y * scale, 0, Math.Max(0, height * scale - .001)));

        // Preserve the original wrap/stack arrangement while the live element
        // is temporarily reparented to the overlay.
        _dragPlaceholder = new Border
        {
            Width = width, Height = height, Margin = element.Margin,
            VerticalAlignment = element.VerticalAlignment,
            CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(84, 221, 235)),
            Background = new SolidColorBrush(Color.FromArgb(35, 54, 71, 91)),
            IsHitTestVisible = false
        };
        parent.Children.RemoveAt(index);
        parent.Children.Insert(index, _dragPlaceholder);

        // A live element is always visible with its complete contents. This
        // also avoids the blank/partially rendered screenshots seen with the
        // previous AdornerLayer and RenderTargetBitmap methods.
        element.Width = width;
        element.Height = height;
        element.Margin = new Thickness(0);
        element.RenderTransform = new ScaleTransform(scale, scale);
        element.RenderTransformOrigin = new Point(0, 0);
        element.Opacity = .97;
        element.Effect = new DropShadowEffect
        {
            Color = Colors.Black, Opacity = .52,
            BlurRadius = 13, ShadowDepth = 5, Direction = 270
        };
        _dragGhost = element;
        try
        {
            DragSurface.Children.Add(element);
            MoveDragGhostToCursor();
            return true;
        }
        catch (Exception)
        {
            // Recover the original card if the overlay cannot accept it.
            EndDragGhost();
            return false;
        }
    }

    private void MoveDragGhostToCursor()
    {
        if (_dragGhost is null) return;
        var scale = _dragGhost.RenderTransform is ScaleTransform transform
            ? transform.ScaleX : 1;
        var point = Mouse.GetPosition(DragSurface);
        var origin = ConfinePreview(point, _dragGrabOffset,
            new Size(_dragGhost.Width * scale, _dragGhost.Height * scale),
            new Size(DragSurface.ActualWidth, DragSurface.ActualHeight));
        Canvas.SetLeft(_dragGhost, origin.X);
        Canvas.SetTop(_dragGhost, origin.Y);
    }

    private void EndDragGhost()
    {
        if (_dragGhost is not { } element) return;
        DragSurface.Children.Remove(element);
        element.Width = _dragOldWidth;
        element.Height = _dragOldHeight;
        element.Margin = _dragOldMargin;
        element.RenderTransform = _dragOldTransform ?? Transform.Identity;
        element.RenderTransformOrigin = _dragOldTransformOrigin;
        element.Opacity = _dragOldOpacity;
        element.Effect = _dragOldEffect;

        if (_dragParent is not null)
        {
            var slot = _dragPlaceholder is null ? -1
                : _dragParent.Children.IndexOf(_dragPlaceholder);
            if (slot >= 0)
            {
                _dragParent.Children.RemoveAt(slot);
                _dragParent.Children.Insert(slot, element);
            }
            else _dragParent.Children.Add(element);
        }
        _dragGhost = null;
        _dragParent = null;
        _dragPlaceholder = null;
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
