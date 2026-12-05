using System.IO;
using System.Windows.Media;

namespace ClaimCRAFTs.Services;

/// <summary>Single UI-dispatcher-owned media player. Asynchronous playback
/// never blocks WPF; a sequence owns the player until canceled or finished.</summary>
internal sealed class AudioPlayback
{
    private CancellationTokenSource? _active;
    private MediaPlayer? _player;
    public bool Busy => _active is not null;
    public bool IsPreview { get; private set; }

    public void Stop(bool includePreview = true)
    {
        if (includePreview || !IsPreview) _active?.Cancel();
    }

    public void SetVolume(int volume)
    {
        if (_player is not null) _player.Volume = Math.Clamp(volume, 0, 100) / 100d;
    }

    public async Task PlayAsync(AudioPreferences preferences, bool preview)
    {
        if (Busy) return;
        using var cancel = new CancellationTokenSource();
        _active = cancel;
        IsPreview = preview;
        var token = cancel.Token;
        var repeats = Math.Clamp(preferences.Repeats, 1, 10);
        var gap = Math.Clamp(preferences.RepeatDelayMs, 0, 5000);
        string? path = null;
        var temporary = false;
        try
        {
            (path, temporary) = AudioSounds.Resolve(preferences.SoundId);
            for (var i = 0; i < repeats; i++)
            {
                token.ThrowIfCancellationRequested();
                var player = new MediaPlayer { Volume = Math.Clamp(preferences.Volume, 0, 100) / 100d };
                _player = player;
                var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                player.MediaOpened += (_, _) => opened.TrySetResult();
                player.MediaEnded += (_, _) => ended.TrySetResult();
                player.MediaFailed += (_, e) =>
                {
                    var error = e.ErrorException ?? new InvalidDataException("Unable to play the selected WAV.");
                    if (!opened.Task.IsCompleted) opened.TrySetException(error);
                    else ended.TrySetException(error);
                };
                try
                {
                    player.Open(new Uri(path, UriKind.Absolute));
                    await opened.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
                    player.Play();
                    // Fail safely if the media subsystem never reports completion.
                    var timeout = player.NaturalDuration.HasTimeSpan
                        ? player.NaturalDuration.TimeSpan + TimeSpan.FromSeconds(15)
                        : TimeSpan.FromMinutes(5);
                    await ended.Task.WaitAsync(timeout, token);
                }
                finally
                {
                    player.Close();
                    _player = null;
                }
                if (i + 1 < repeats && gap > 0) await Task.Delay(gap, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (temporary && path is not null) { try { File.Delete(path); } catch { } }
            _active = null;
            IsPreview = false;
        }
    }
}
