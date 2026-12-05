using System.Windows;
using System.Windows.Controls;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private sealed record PlayerView(
        Border Card, int Signature,
        IReadOnlyList<(TextBlock Label, DateTimeOffset Finish)> Timers);

    private sealed class StationView(
        UIElement root, WrapPanel panel, Button title, string name)
    {
        public UIElement Root { get; } = root;
        public WrapPanel Panel { get; } = panel;
        public Button Title { get; } = title;
        public string Name { get; } = name;
        public Dictionary<string, PlayerView> Players { get; } =
            new(StringComparer.Ordinal);
    }

    private readonly Dictionary<string, StationView> _stationViews =
        new(StringComparer.Ordinal);
    private string? _renderedClaimId;
    private TextBlock? _readyCounter;
    private TextBlock? _processingCounter;
    private TextBlock? _queuedCounter;

    private void RefreshSummaryCounts(IReadOnlyList<PassiveCraft> crafts)
    {
        if (_readyCounter is not null)
            _readyCounter.Text = $"Ready: {crafts.Count(c => c.Status == "Complete"):N0}";
        if (_processingCounter is not null)
            _processingCounter.Text = $"Processing: {crafts.Count(c => c.Status == "Processing"):N0}";
        if (_queuedCounter is not null)
            _queuedCounter.Text = $"Queued: {crafts.Count(c => c.Status == "Queued"):N0}";
    }

    private static int PlayerSignature(string name, OwnerKind kind,
        IReadOnlyList<PassiveRow> rows)
    {
        var hash = new HashCode();
        hash.Add(name, StringComparer.Ordinal);
        hash.Add(kind);
        foreach (var row in rows)
        {
            hash.Add(row.Product, StringComparer.Ordinal);
            hash.Add(row.RecipeId);
            hash.Add(row.Status, StringComparer.Ordinal);
            hash.Add(row.Quantity);
            hash.Add(row.FinishesAt);
        }
        return hash.ToHashCode();
    }

    private void ReconcileCategory(StationView view, IReadOnlyList<PassiveRow> rows,
        IReadOnlyList<string> ownerOrder, IReadOnlyDictionary<string, string> ownerNames,
        ClaimViewPreferences prefs)
    {
        var currentClaim = _snapshot?.Claim ?? throw new InvalidOperationException("Passive snapshot is missing.");
        var byPlayer = rows.GroupBy(row => row.OwnerId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
        var next = new Dictionary<string, PlayerView>(StringComparer.Ordinal);
        var desiredCards = new List<UIElement>();
        foreach (var id in ownerOrder)
        {
            if (!byPlayer.TryGetValue(id, out var items)) continue;
            var ownerName = ownerNames.GetValueOrDefault(id, id);
            var signature = PlayerSignature(ownerName,
                ClaimAccess.Classify(currentClaim, id), items);
            PlayerView cell;
            if (view.Players.TryGetValue(id, out var previous) &&
                previous.Signature == signature)
            {
                cell = previous;
                _timers.AddRange(cell.Timers);
            }
            else
            {
                var timerStart = _timers.Count;
                var card = BuildPlayerCard(id, ownerName, items, ownerOrder, prefs);
                if (previous is not null) RestoreCardScroll(previous.Card, card);
                cell = new PlayerView(card, signature,
                    _timers.Skip(timerStart).ToArray());
            }
            next[id] = cell;
            _cards.Add(cell.Card);
            desiredCards.Add(cell.Card);
        }
        view.Players.Clear();
        foreach (var (id, player) in next) view.Players.Add(id, player);
        AlignChildren(view.Panel.Children, desiredCards);
        var collapsed = prefs.CollapsedPassiveCategories.Contains(view.Name);
        var title = $"{(collapsed ? "▸" : "▾")} {view.Name} ({rows.Sum(r => r.Quantity)})";
        if (!Equals(view.Title.Content, title)) view.Title.Content = title;
    }

    private static void AlignChildren(UIElementCollection children,
        IReadOnlyList<UIElement> ordered)
    {
        // Remove obsolete/replaced elements first. Otherwise replacing card
        // A with A' also removes and reinserts every following card before
        // the obsolete A is finally discarded, disrupting the whole row.
        var retained = ordered.ToHashSet();
        for (var index = children.Count - 1; index >= 0; index--)
            if (!retained.Contains(children[index])) children.RemoveAt(index);
        for (var index = 0; index < ordered.Count; index++)
        {
            var desired = ordered[index];
            if (index < children.Count && ReferenceEquals(children[index], desired))
                continue;
            if (children.Contains(desired)) children.Remove(desired);
            children.Insert(index, desired);
        }
        while (children.Count > ordered.Count)
            children.RemoveAt(children.Count - 1);
    }
}
