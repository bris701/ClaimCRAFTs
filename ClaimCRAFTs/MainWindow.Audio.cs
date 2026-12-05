using System.Windows;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

public partial class MainWindow
{
    private readonly PassiveNotifications _notificationTracker = new();
    private readonly AudioPlayback _audioPlayback = new();
    private int _notificationEpoch;
    private bool _notificationGate;
    private DateTimeOffset _lastNotificationConfirmation = DateTimeOffset.MinValue;
    private AudioPreferences Audio => _settings.Audio;
    private bool PassivesShown => _passiveWindow?.IsVisible == true &&
        _passiveWindow.WindowState == WindowState.Normal && WindowState == WindowState.Normal;
    private bool ShouldNotify => !_closing && _settings.LiveEnabled && _selectedClaimId is not null &&
        Audio.Enabled && Audio.Characters.Any(c => c.Selected) && Audio.Stations.Count > 0 &&
        (Audio.KeepWhenHidden || PassivesShown);

    private void ResetNotificationTracking(bool requestRefresh = true)
    {
        _notificationEpoch++;
        _notificationGate = ShouldNotify;
        _notificationTracker.Reset();
        _lastNotificationConfirmation = DateTimeOffset.MinValue;
        _audioPlayback.Stop(includePreview: false);
        if (requestRefresh && _notificationGate) RequestRefresh();
    }

    private void ReconcileNotificationGate()
    {
        if (_closing || !_appearanceReady) return;
        if (_notificationGate != ShouldNotify) ResetNotificationTracking();
    }

    private void ObservePassiveNotifications(CraftSnapshot snapshot)
    {
        if (!ShouldNotify || snapshot.Claim.Id != _selectedClaimId) return;
        _notificationTracker.Observe(snapshot.Passives.Where(Audio.Includes), DateTimeOffset.UtcNow);
        TryPlayNotification();
    }

    private void NotificationHeartbeat()
    {
        ReconcileNotificationGate();
        if (!ShouldNotify) return;
        var now = DateTimeOffset.UtcNow;
        // Confirm overdue rows using the same existing throttled refresh queue.
        // Do not infer completion from a countdown, and never poll when paused.
        if (_notificationTracker.NeedsConfirmation(now) &&
            now - _lastNotificationConfirmation >= TimeSpan.FromSeconds(5) &&
            !_refreshRunning)
        {
            _lastNotificationConfirmation = now;
            RequestRefresh();
        }
        TryPlayNotification();
    }

    private void TryPlayNotification()
    {
        if (!ShouldNotify || _audioPlayback.Busy || !_notificationTracker.TakeReady(DateTimeOffset.UtcNow)) return;
        _ = PlayAudioAsync(preview: false);
    }

    private async Task PlayAudioAsync(bool preview)
    {
        if (_audioPlayback.Busy) return;
        UpdatePreviewButton(true);
        try { await _audioPlayback.PlayAsync(Audio, preview); }
        catch (Exception ex) { SetAudioStatus("Playback failed: " + ex.Message); }
        finally
        {
            UpdatePreviewButton(false);
            if (!_closing) TryPlayNotification();
        }
    }

    private void ShutdownAudio()
    {
        CloseAudioPopups();
        _notificationTracker.Reset();
        _audioPlayback.Stop();
    }

    private readonly Dictionary<string, (DateTimeOffset At, IReadOnlyList<NotificationCharacter> Results)> _playerSearchCache =
        new(StringComparer.OrdinalIgnoreCase);

    private async Task<IReadOnlyList<NotificationCharacter>> SearchNotificationPlayersAsync(string query,
        CancellationToken token)
    {
        if (_playerSearchCache.TryGetValue(query, out var cached) &&
            DateTimeOffset.UtcNow - cached.At < TimeSpan.FromMinutes(2)) return cached.Results;
        await _httpThrottle.WaitAsync(token);
        try
        {
            var delay = _lastRequestAt.AddSeconds(5) - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero) await Task.Delay(delay, token);
            _lastRequestAt = DateTimeOffset.UtcNow;
        }
        finally { _httpThrottle.Release(); }
        var players = await _api.SearchPlayersAsync(query, token);
        if (_playerSearchCache.Count >= 64) _playerSearchCache.Clear();
        _playerSearchCache[query] = (DateTimeOffset.UtcNow, players);
        return players;
    }
}
