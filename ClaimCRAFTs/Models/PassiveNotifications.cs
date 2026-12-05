namespace ClaimCRAFTs.Models;

/// <summary>Pure snapshot transition and batching logic. All times are supplied
/// by the caller; no timers, networking or UI dependencies.</summary>
public sealed class PassiveNotifications
{
    private Dictionary<string, PassiveCraft>? _previous;
    private readonly HashSet<string> _notified = new(StringComparer.Ordinal);
    private DateTimeOffset? _deadline;
    private bool _ready;
    public bool HasBaseline => _previous is not null;
    public bool HasPending => _deadline.HasValue;
    public DateTimeOffset? Deadline => _deadline;

    public static TimeSpan GroupingWindow(double? seconds) =>
        TimeSpan.FromSeconds(Math.Clamp(seconds is double duration && double.IsFinite(duration)
            ? duration * .01 : 10, 10, 60));

    private static bool Complete(PassiveCraft craft) =>
        craft.Status.Equals("Complete", StringComparison.OrdinalIgnoreCase) ||
        craft.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase);

    public void Reset()
    {
        _previous = null;
        _notified.Clear();
        _deadline = null;
        _ready = false;
    }

    // Only observed transitions are evidence of a new completion. Initial
    // complete rows and disappearing/collected jobs never generate an alarm.
    public void Observe(IEnumerable<PassiveCraft> crafts, DateTimeOffset now)
    {
        var next = crafts.GroupBy(c => c.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        if (_previous is not null)
        {
            var completed = next.Values.Where(c => Complete(c) &&
                _previous.TryGetValue(c.Id, out var old) && !Complete(old) &&
                (old.Status.Equals("Processing", StringComparison.OrdinalIgnoreCase) ||
                 old.Status.Equals("Queued", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(c => _previous[c.Id].FinishesAt ?? now)
                .ThenBy(c => c.Id, StringComparer.Ordinal);
            foreach (var craft in completed)
            {
                if (!_notified.Add(craft.Id)) continue;
                // One pending batch, even when playback is occupied. No new
                // completion may extend its original deadline.
                if (!_deadline.HasValue)
                    _deadline = now + GroupingWindow(_previous[craft.Id].DurationSeconds ?? craft.DurationSeconds);
            }
        }
        // IDs no longer present cannot trigger from a future first appearance.
        // Retain dedupe while an ID remains in the selected claim.
        _notified.IntersectWith(next.Keys);
        _previous = next;
        UpdateReady(now);
    }

    public bool NeedsConfirmation(DateTimeOffset now) =>
        _previous?.Values.Any(c => c.FinishesAt is DateTimeOffset end && end <= now) == true;

    private void UpdateReady(DateTimeOffset now)
    {
        if (!_deadline.HasValue || _ready) return;
        // An overdue Processing row is still unconfirmed and may arrive via
        // the next throttled REST reconciliation. Never wait beyond deadline.
        _ready = now >= _deadline.Value ||
            _previous?.Values.Any(c => c.FinishesAt is DateTimeOffset end &&
                end <= _deadline.Value) != true;
    }

    public bool TakeReady(DateTimeOffset now)
    {
        UpdateReady(now);
        if (!_ready) return false;
        _ready = false;
        _deadline = null;
        return true;
    }
}
