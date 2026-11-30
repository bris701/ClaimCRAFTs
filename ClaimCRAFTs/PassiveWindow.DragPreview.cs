using System.Windows;
using System.Windows.Controls;
using ClaimCRAFTs.Models;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private List<string>? _previewPlayers;
    private List<string>? _previewStations;
    private bool _dragCommitted;
    private string? _lastPreviewTarget;
    private bool _lastPreviewAfter;

    private void PreviewPlayerMove(string source, string target, bool after)
    {
        if (_snapshot is null || source == target ||
            (_lastPreviewTarget == target && _lastPreviewAfter == after)) return;
        _lastPreviewTarget = target;
        _lastPreviewAfter = after;
        if (_previewPlayers is null)
        {
            var owners = _snapshot.Passives.Select(c =>
                (Id: c.OwnerId, Name: ClaimAccess.OwnerName(
                    _snapshot.Claim, c.OwnerId, c.OwnerName)));
            _previewPlayers = PassivePresentation.PlayerOrder(
                _settings.ForClaim(_snapshot.Claim.Id), owners).ToList();
        }
        if (after)
            PassivePresentation.MoveAfter(_previewPlayers, source, target, _previewPlayers.ToArray());
        else
            PassivePresentation.MoveBefore(_previewPlayers, source, target, _previewPlayers.ToArray());

        // Reorder already-built WPF cards, not their data or their UI trees.
        // Changes appear immediately and propagate to every station category.
        foreach (var station in _stationViews.Values)
        {
            var desired = _previewPlayers
                .Where(id => station.Players.ContainsKey(id))
                .Select(id => (UIElement)station.Players[id].Card)
                .ToArray();
            AlignChildren(station.Panel.Children, desired);
        }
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
            .Select(id => _stationViews[id].Root).ToArray();
        AlignChildren(CategoriesHost.Children, desired);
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
        _dragCommitted = true;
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
        _dragCommitted = true;
        _main.OnFilterPreferencesChanged(saveOnly: true);
    }

    private void FinishDragPreview()
    {
        _previewPlayers = null;
        _previewStations = null;
        _lastPreviewTarget = null;
        _lastPreviewAfter = false;
        // A canceled drag restores the saved order; a successful drag persists it.
        // Both cases reuse the same card instances via incremental reconciliation.
        _snapshotDirty = true;
        Render(force: true);
    }
}
