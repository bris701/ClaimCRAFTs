using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ClaimCRAFTs.Models;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private List<string>? _previewPlayers;
    private List<string>? _previewStations;
    private string? _lastPreviewTarget;
    private bool _lastPreviewAfter;

    private void PreviewPlayerMove(string source, string target, bool after)
    {
        if (_snapshot is null || _dragPlayerStation is null || source == target ||
            !_stationViews.TryGetValue(_dragPlayerStation, out var station) ||
            !station.Players.ContainsKey(target) ||
            (_lastPreviewTarget == target && _lastPreviewAfter == after)) return;

        if (_previewPlayers is null)
        {
            var stationName = _dragPlayerStation;
            var owners = _snapshot.Passives
                .Where(c => PassivePresentation.Station(c) == stationName)
                .Select(c => (Id: c.OwnerId, Name: ClaimAccess.OwnerName(
                    _snapshot.Claim, c.OwnerId, c.OwnerName)));
            _previewPlayers = PassivePresentation.PlayerOrder(
                _settings.ForClaim(_snapshot.Claim.Id), owners, stationName).ToList();
        }

        // Skip no-op placements. They previously interrupted ongoing easing,
        // making neighboring cards appear to bounce as the pointer hovered.
        var next = _previewPlayers.ToList();
        if (after)
            PassivePresentation.MoveAfter(next, source, target, next.ToArray());
        else
            PassivePresentation.MoveBefore(next, source, target, next.ToArray());
        _lastPreviewTarget = target;
        _lastPreviewAfter = after;
        if (next.SequenceEqual(_previewPlayers)) return;
        _previewPlayers = next;

        // Only move the player boxes in the category where this drag started.
        // Unrelated stations retain their positions throughout the drag.
        var desired = next.Where(id => station.Players.ContainsKey(id))
            .Select(id => DragLayoutElement(station.Players[id].Card))
            .ToArray();
        ShoveChildrenIntoOrder(station.Panel, desired);
    }

    private void PreviewStationMove(string source, string target, bool after)
    {
        if (_snapshot is null || source == target ||
            (_lastPreviewTarget == target && _lastPreviewAfter == after)) return;
        _lastPreviewTarget = target;
        _lastPreviewAfter = after;
        _previewStations ??= PassivePresentation.StationOrder(
            _settings.ForClaim(_snapshot.Claim.Id)).ToList();
        if (after)
            PassivePresentation.MoveAfter(_previewStations, source, target, _previewStations.ToArray());
        else
            PassivePresentation.MoveBefore(_previewStations, source, target, _previewStations.ToArray());
        var desired = _previewStations.Where(id => _stationViews.ContainsKey(id))
            .Select(id => DragLayoutElement(_stationViews[id].Root)).ToArray();
        ShoveChildrenIntoOrder(CategoriesHost, desired);
    }

    private UIElement DragLayoutElement(UIElement element) =>
        ReferenceEquals(element, _dragGhost) && _dragPlaceholder is not null
            ? _dragPlaceholder : element;

    /// <summary>
    /// Move the placeholder through the real StackPanel/WrapPanel on hover,
    /// so surrounding boxes visibly make room BEFORE mouse release.
    /// The small translation animations start each card from its previous
    /// on-screen position and ease it into its new layout slot.
    /// </summary>
    private static void ShoveChildrenIntoOrder(Panel panel, IReadOnlyList<UIElement> desired)
    {
        if (panel.Children.Count == desired.Count &&
            desired.Where((item, index) => !ReferenceEquals(panel.Children[index], item))
                .Any() == false)
            return;

        // Only animate reasonably sized visible groups. Large/hidden groups
        // still reorder immediately without frame-heavy animation overhead.
        var animate = panel.IsVisible && desired.Count <= 60;
        var before = new Dictionary<FrameworkElement, Point>();
        if (animate)
        {
            foreach (var element in panel.Children.OfType<FrameworkElement>())
            {
                if (!element.IsVisible || element.ActualWidth <= 0) continue;
                try { before[element] = element.TranslatePoint(new Point(), panel); }
                catch (InvalidOperationException) { }
            }
        }

        // Clear any in-flight translation after capturing its currently
        // visible position so rapid successive swaps remain smooth.
        foreach (var element in panel.Children.OfType<FrameworkElement>())
            if (element.RenderTransform is TranslateTransform)
                element.RenderTransform = Transform.Identity;

        AlignChildren(panel.Children, desired);
        if (!animate || before.Count == 0) return;
        panel.UpdateLayout();

        foreach (var (element, oldPosition) in before)
        {
            if (!panel.Children.Contains(element)) continue;
            Point destination;
            try { destination = element.TranslatePoint(new Point(), panel); }
            catch (InvalidOperationException) { continue; }
            var dx = oldPosition.X - destination.X;
            var dy = oldPosition.Y - destination.Y;
            if (Math.Abs(dx) < 1 && Math.Abs(dy) < 1) continue;

            var translation = new TranslateTransform(dx, dy);
            element.RenderTransform = translation;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(275);
            if (Math.Abs(dx) >= 1)
                translation.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(0, duration) { EasingFunction = ease });
            if (Math.Abs(dy) >= 1)
                translation.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(0, duration) { EasingFunction = ease });
        }
    }

    private void CommitPlayerMove(List<string> permanent, string source,
        string target, bool after, IEnumerable<string> known)
    {
        if (_previewPlayers is not null)
        {
            permanent.Clear();
            permanent.AddRange(_previewPlayers);
        }
        else if (after) PassivePresentation.MoveAfter(permanent, source, target, known);
        else PassivePresentation.MoveBefore(permanent, source, target, known);
        _main.OnFilterPreferencesChanged(saveOnly: true);
    }

    private void CommitStationMove(List<string> permanent, string source,
        string target, bool after)
    {
        if (_previewStations is not null)
        {
            permanent.Clear();
            permanent.AddRange(_previewStations);
        }
        else if (after)
            PassivePresentation.MoveAfter(permanent, source, target,
                PassivePresentation.DefaultStations.Append(PassivePresentation.Other));
        else
            PassivePresentation.MoveBefore(permanent, source, target,
                PassivePresentation.DefaultStations.Append(PassivePresentation.Other));
        _main.OnFilterPreferencesChanged(saveOnly: true);
    }

    private void FinishDragPreview()
    {
        _previewPlayers = null;
        _previewStations = null;
        _lastPreviewTarget = null;
        _lastPreviewAfter = false;
        _lastAcceptedPreviewPoint = null;
        // A canceled drag restores the saved order; a successful drag persists it.
        // Both cases reuse the same card instances via incremental reconciliation.
        // No animated translation should leak into the normal saved layout.
        // Each preview only touched one station, but clear any pending easing
        // before restoring the final order on drop/cancel.
        foreach (var station in _stationViews.Values)
            foreach (var child in station.Panel.Children.OfType<FrameworkElement>())
                if (child.RenderTransform is TranslateTransform)
                    child.RenderTransform = Transform.Identity;
        foreach (var child in CategoriesHost.Children.OfType<FrameworkElement>())
            if (child.RenderTransform is TranslateTransform)
                child.RenderTransform = Transform.Identity;
        _snapshotDirty = true;
        Render(force: true);
    }
}
