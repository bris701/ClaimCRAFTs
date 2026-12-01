using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaimCRAFTs.Models;

namespace ClaimCRAFTs;

/// <summary>
/// Local pointer-based rearrangement. Unlike WPF's OS drag/drop loop this
/// captures only a mouse within the passive window, never moves its HWND,
/// and commits the nearest valid target when the mouse is released.
/// </summary>
public partial class PassiveWindow
{
    internal const double BoxSnapDistance = 56;
    // The pointer must travel this far beyond its last accepted placement.
    // Avoids rapid back-and-forth swaps when cards animate under the cursor.
    internal const double ReorderHysteresis = 30;
    private const double CenterDeadZone = 15;
    private const double TargetAffinity = 14;
    private string? _dragPlayerStation;
    private Point? _lastAcceptedPreviewPoint;

    private sealed record PointerDrop(string Id, bool After, Border Highlight);
    private PointerDrop? _pointerDrop;
    private Border? _highlightedDrop;
    private Brush? _savedHighlightBrush;

    private void ClearPointerDrop()
    {
        if (_highlightedDrop is not null)
            _highlightedDrop.BorderBrush = _savedHighlightBrush;
        _highlightedDrop = null;
        _savedHighlightBrush = null;
        _pointerDrop = null;
        _lastAcceptedPreviewPoint = null;
    }

    private void UpdatePointerDrop(string type, string source, Point cursor)
    {
        var next = FindPointerDrop(type, source, cursor);
        // The placeholder is already the candidate slot: never retarget
        // because another box slid across the stationary pointer.
        if (_pointerDrop is not null && IsOverDraggedSlot(cursor))
            next = _pointerDrop;

        if (next is not null && _pointerDrop is not null &&
            (next.Id != _pointerDrop.Id || next.After != _pointerDrop.After) &&
            _lastAcceptedPreviewPoint is Point previous &&
            CursorTravel(previous, cursor) < ReorderHysteresis)
        {
            next = _pointerDrop;
        }
        if (next is null) _lastAcceptedPreviewPoint = null;
        if (!ReferenceEquals(next?.Highlight, _highlightedDrop))
        {
            if (_highlightedDrop is not null)
                _highlightedDrop.BorderBrush = _savedHighlightBrush;
            _highlightedDrop = next?.Highlight;
            _savedHighlightBrush = _highlightedDrop?.BorderBrush;
            if (_highlightedDrop is not null)
                _highlightedDrop.BorderBrush = Solid("#54DDEB");
        }
        var changed = next is not null &&
            (_pointerDrop is null || next.Id != _pointerDrop.Id ||
             next.After != _pointerDrop.After);
        _pointerDrop = next;
        if (next is null || source == next.Id || !changed) return;
        _lastAcceptedPreviewPoint = cursor;

        // Preview the exact reorder while dragging rather than waiting until
        // release. The dragged live control is represented by its placeholder
        // in the original panel, so the surrounding cards physically shift.
        if (type == StationDrag)
            PreviewStationMove(source, next.Id, next.After);
        else if (type == PlayerDrag)
            PreviewPlayerMove(source, next.Id, next.After);
    }

    private bool IsOverDraggedSlot(Point cursor)
    {
        if (_dragPlaceholder is null || !_dragPlaceholder.IsVisible) return false;
        try
        {
            var origin = _dragPlaceholder.TranslatePoint(new Point(), CategoryScroll);
            if (_dragPlaceholder.RenderTransform is TranslateTransform motion)
                origin = new Point(origin.X - motion.X, origin.Y - motion.Y);
            return new Rect(origin, new Size(
                _dragPlaceholder.ActualWidth, _dragPlaceholder.ActualHeight))
                .Contains(cursor);
        }
        catch (InvalidOperationException) { return false; }
    }

    private PointerDrop? FindPointerDrop(string type, string source, Point cursor)
    {
        if (cursor.X < 0 || cursor.Y < 0 ||
            cursor.X > CategoryScroll.ActualWidth ||
            cursor.Y > CategoryScroll.ActualHeight) return null;

        PointerDrop? best = null;
        var nearest = BoxSnapDistance;

        void Consider(string id, FrameworkElement element, Border border, bool horizontal)
        {
            if (id == source || !element.IsVisible ||
                element.ActualWidth <= 0 || element.ActualHeight <= 0) return;
            Point origin;
            try { origin = element.TranslatePoint(new Point(), CategoryScroll); }
            catch (InvalidOperationException) { return; }
            // Target the element's LAYOUT slot, not its temporary FLIP
            // translation. Otherwise an animated card becomes a moving target
            // and can repeatedly reverse the intended position.
            if (element.RenderTransform is TranslateTransform animation)
                origin = new Point(origin.X - animation.X, origin.Y - animation.Y);
            var rect = new Rect(origin, new Size(element.ActualWidth, element.ActualHeight));
            var distance = DistanceToBox(rect, cursor);
            if (distance > BoxSnapDistance) return;
            // Keep the currently highlighted candidate through slight cursor
            // movement or another card's easing animation.
            var rank = distance - (_pointerDrop?.Id == id ? TargetAffinity : 0);
            if (rank > nearest) return;
            nearest = rank;
            var center = horizontal ? rect.Left + rect.Width / 2
                                    : rect.Top + rect.Height / 2;
            var coordinate = horizontal ? cursor.X : cursor.Y;
            var after = _pointerDrop?.Id == id &&
                        Math.Abs(coordinate - center) < CenterDeadZone
                ? _pointerDrop.After
                : coordinate >= center;
            best = new PointerDrop(id, after, border);
        }

        if (type == StationDrag)
        {
            foreach (var station in _stationViews.Values)
            {
                if (station.Root is not FrameworkElement element) continue;
                if (element is not StackPanel stack ||
                    stack.Children.Count == 0 ||
                    stack.Children[0] is not Border border) continue;
                Consider(station.Name, element, border, horizontal: false);
            }
        }
        else if (type == PlayerDrag && _dragPlayerStation is not null &&
                 _stationViews.TryGetValue(_dragPlayerStation, out var station))
        {
            // Never consider player boxes from adjacent categories.
            foreach (var (id, player) in station.Players)
                Consider(id, player.Card, player.Card,
                    horizontal: CategoryScroll.ViewportWidth >= 450);
        }
        return best;
    }

    internal static double CursorTravel(Point from, Point to) =>
        (to - from).Length;

    internal static double DistanceToBox(Rect box, Point cursor)
    {
        var dx = Math.Max(0, Math.Max(box.Left - cursor.X, cursor.X - box.Right));
        var dy = Math.Max(0, Math.Max(box.Top - cursor.Y, cursor.Y - box.Bottom));
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private void CommitPointerDrop(string type, string source)
    {
        if (_pointerDrop is not { } target || _snapshot is null ||
            source == target.Id) return;
        var preferences = _settings.ForClaim(_snapshot.Claim.Id);
        if (type == StationDrag)
            CommitStationMove(preferences.StationOrder, source, target.Id, target.After);
        else if (type == PlayerDrag && _dragPlayerStation is not null)
        {
            var station = _dragPlayerStation;
            var known = _snapshot.Passives
                .Where(c => PassivePresentation.Station(c) == station)
                .Select(c => c.OwnerId).Distinct(StringComparer.Ordinal);
            CommitPlayerMove(preferences.EditablePlayerOrderFor(station),
                source, target.Id, target.After, known);
        }
    }
}
