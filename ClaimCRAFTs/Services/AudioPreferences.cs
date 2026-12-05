using ClaimCRAFTs.Models;

namespace ClaimCRAFTs.Services;

public sealed class NotificationCharacter
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Selected { get; set; }
    public bool Favorite { get; set; }
}

public sealed class CustomAudio
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class AudioPreferences
{
    public static readonly string[] AllStations = [..PassivePresentation.DefaultStations, PassivePresentation.Other];
    public bool Enabled { get; set; }
    public List<NotificationCharacter> Characters { get; set; } = [];
    public string SoundId { get; set; } = "01-ding";
    public List<CustomAudio> CustomSounds { get; set; } = [];
    public int Repeats { get; set; } = 1;
    public int RepeatDelayMs { get; set; } = 250;
    public int Volume { get; set; } = 70;
    public List<string> Stations { get; set; } = [..AllStations];
    public bool KeepWhenHidden { get; set; } = true;

    public void Normalize()
    {
        Characters = (Characters ?? []).Where(c => c is not null && !string.IsNullOrWhiteSpace(c.Id) &&
            (c.Selected || c.Favorite)).DistinctBy(c => c.Id).ToList();
        CustomSounds = (CustomSounds ?? []).Where(c => c is not null &&
            Guid.TryParseExact(c.Id, "N", out _)).DistinctBy(c => c.Id).ToList();
        Stations = (Stations ?? []).Where(s => AllStations.Contains(s, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal).ToList();
        Repeats = Math.Clamp(Repeats, 1, 10);
        RepeatDelayMs = Math.Clamp(RepeatDelayMs, 0, 5000);
        Volume = Math.Clamp(Volume, 0, 100);
        if (!AudioSounds.BuiltIns.Any(s => s.Id == SoundId) &&
            !CustomSounds.Any(s => s.Id == SoundId)) SoundId = "01-ding";
    }

    public bool Includes(PassiveCraft craft) =>
        Characters.Any(c => c.Selected && c.Id == craft.OwnerId) &&
        Stations.Contains(PassivePresentation.Station(craft), StringComparer.Ordinal);
}
