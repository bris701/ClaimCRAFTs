using System.IO;
using System.Reflection;

namespace ClaimCRAFTs.Services;

public sealed record AudioChoice(string Id, string Name, bool Custom = false);

public static class AudioSounds
{
    public static readonly AudioChoice[] BuiltIns =
    [
        new("01-ding", "Ding"), new("02-car-horn", "Car Horn"),
        new("03-hazard-klaxon", "Hazard Klaxon"), new("04-buzz", "Buzz"),
        new("05-bling", "Bling"), new("06-enchanted-chime", "Enchanted Chime"),
        new("07-mystic-chime", "Mystic Chime"), new("08-facility-alarm-single", "Facility Alarm")
    ];

    private static string CustomDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaimCRAFTs", "Sounds");
    private static string CustomPath(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid custom sound ID.");
        return Path.Combine(CustomDirectory, id + ".wav");
    }

    public static CustomAudio Import(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.Length < 44 || info.Length > 20 * 1024 * 1024 ||
            !info.Extension.Equals(".wav", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a WAV file no larger than 20 MB.");
        using (var stream = File.OpenRead(file))
        {
            Span<byte> header = stackalloc byte[12];
            stream.ReadExactly(header);
            if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..].SequenceEqual("WAVE"u8))
                throw new InvalidDataException("The selected file is not a RIFF/WAVE audio file.");
        }
        var id = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(CustomDirectory);
        File.Copy(file, CustomPath(id));
        return new CustomAudio { Id = id, Name = Path.GetFileNameWithoutExtension(file) };
    }

    public static void Remove(string id) => File.Delete(CustomPath(id));

    // Embedded assets are materialized only for the current playback sequence.
    // MediaPlayer reads a normal local WAV; no external runtime or network needed.
    public static (string Path, bool Temporary) Resolve(string id)
    {
        if (!BuiltIns.Any(s => s.Id == id))
        {
            var custom = CustomPath(id);
            if (!File.Exists(custom)) throw new FileNotFoundException("Custom sound is missing. Import it again.");
            return (custom, false);
        }
        using var resource = typeof(AudioSounds).Assembly.GetManifestResourceStream(
            "ClaimCRAFTs.Assets.Sounds." + id + ".wav") ??
            throw new InvalidDataException("Embedded notification sound is missing.");
        var file = Path.Combine(Path.GetTempPath(), "ClaimCRAFTs-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            using var output = File.Create(file);
            resource.CopyTo(output);
            return (file, true);
        }
        catch { try { File.Delete(file); } catch { } throw; }
    }
}
