using System.IO;
using System.Text.Json;

namespace ClaimCRAFTs.Services;

public sealed class UserSettings
{
    public string? ClaimId { get; set; }
    public string? ClaimName { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public bool LiveEnabled { get; set; } = true;
    public double BackgroundOpacity { get; set; } = 100;
    public double TextOpacity { get; set; } = 100;
    public double TextShade { get; set; }
    // Optional for compatibility with settings files created by earlier versions.
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public double? PassiveWindowLeft { get; set; }
    public double? PassiveWindowTop { get; set; }
    public double? PassiveWindowWidth { get; set; }
    public double? PassiveWindowHeight { get; set; }
    // null means pre-docking settings; None means the user detached the window.
    public string? PassiveDockSide { get; set; }
    // Only explicit user snapping counts as docking. Old inferred side values
    // must not lock independent windows together after an upgrade.
    public bool PassiveDockConfirmed { get; set; }
    public bool PassiveDockLocked { get; set; }
    public bool SyncMembershipFilters { get; set; } = true;
    public AudioPreferences Audio { get; set; } = new();
    public List<SavedClaim> Favorites { get; set; } = [];
    public Dictionary<string, ClaimViewPreferences> ClaimViews { get; set; } = new(StringComparer.Ordinal);

    public ClaimViewPreferences ForClaim(string claimId)
    {
        ClaimViews ??= new(StringComparer.Ordinal);
        return ClaimViews.TryGetValue(claimId, out var value)
            ? value : ClaimViews[claimId] = new ClaimViewPreferences();
    }
}

public sealed class SavedClaim
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Region { get; set; }
}

public sealed class ViewFilters
{
    public bool Members { get; set; } = true;
    public bool NoPermissions { get; set; } = true;
    public bool NonMembers { get; set; } = true;
    public bool AllPlayers { get; set; } = true;
    public List<string> PlayerIds { get; set; } = [];

    public void ShowAllCharacters()
    {
        AllPlayers = true;
        PlayerIds.Clear();
    }

    public void ToggleCharacter(string id)
    {
        if (AllPlayers)
        {
            AllPlayers = false;
            PlayerIds.Clear();
        }
        if (!PlayerIds.Remove(id)) PlayerIds.Add(id);
        // No selected character must never mean an empty/invisible overview.
        if (PlayerIds.Count == 0) ShowAllCharacters();
    }

    public bool Includes(string ownerId, ClaimCRAFTs.Models.OwnerKind kind) =>
        (kind switch
        {
            ClaimCRAFTs.Models.OwnerKind.Member => Members,
            ClaimCRAFTs.Models.OwnerKind.NoPermissions => NoPermissions,
            _ => NonMembers
        }) && (AllPlayers || (PlayerIds?.Contains(ownerId, StringComparer.Ordinal) ?? false));
}

public sealed class ClaimViewPreferences
{
    public ViewFilters Main { get; set; } = new();
    public ViewFilters Passive { get; set; } = new();
    // Legacy per-claim order is retained as a fallback for existing users.
    public List<string> PlayerOrder { get; set; } = [];
    // New independent order for each passive station. Reordering Kilns must
    // never rearrange Smelters, even after the drag is committed.
    public Dictionary<string, List<string>> StationPlayerOrders { get; set; } =
        new(StringComparer.Ordinal);

    public List<string> EditablePlayerOrderFor(string station)
    {
        StationPlayerOrders ??= new(StringComparer.Ordinal);
        if (!StationPlayerOrders.TryGetValue(station, out var order))
        {
            order = new List<string>(PlayerOrder ?? []);
            StationPlayerOrders[station] = order;
        }
        return order;
    }

    // Preferred row capacity is scoped to the claim, station and character.
    public Dictionary<string, Dictionary<string, int>> PassiveCardRows { get; set; } =
        new(StringComparer.Ordinal);

    public int PreferredPassiveRows(string station, string ownerId)
    {
        if (PassiveCardRows is not null &&
            PassiveCardRows.TryGetValue(station, out var owners) && owners is not null &&
            owners.TryGetValue(ownerId, out var rows) && rows > 0) return rows;
        return ClaimCRAFTs.Models.PassiveCardSizing.DefaultRows;
    }

    public void SetPreferredPassiveRows(string station, string ownerId, int rows)
    {
        if (rows < 1) return;
        PassiveCardRows ??= new(StringComparer.Ordinal);
        if (!PassiveCardRows.TryGetValue(station, out var owners) || owners is null)
            PassiveCardRows[station] = owners = new(StringComparer.Ordinal);
        if (rows == ClaimCRAFTs.Models.PassiveCardSizing.DefaultRows)
        {
            owners.Remove(ownerId);
            if (owners.Count == 0) PassiveCardRows.Remove(station);
        }
        else owners[ownerId] = rows;
    }

    public List<string> FavoriteCharacterIds { get; set; } = [];
    public List<string> StationOrder { get; set; } = [];
    public List<string> CollapsedPassiveCategories { get; set; } = [];

    /// <summary>
    /// Restore the standard order and default heights of passive player cards.
    /// Keep favorites, visibility filters, geometry and docking untouched.
    /// </summary>
    public void ResetPassiveLayout()
    {
        StationOrder ??= [];
        PlayerOrder ??= [];
        StationPlayerOrders ??= new(StringComparer.Ordinal);
        CollapsedPassiveCategories ??= [];
        StationOrder.Clear();
        PlayerOrder.Clear();
        StationPlayerOrders.Clear();
        CollapsedPassiveCategories.Clear();
        PassiveCardRows?.Clear();
    }
}

public static class SettingsStore
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaimCRAFTs", "settings.json");

    public static UserSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (Exception) { /* Invalid/unreadable user settings: fall back safely. */ }
        return new();
    }

    public static void Save(UserSettings settings)
    {
        var directory = Path.GetDirectoryName(FilePath)!;
        Directory.CreateDirectory(directory);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tempPath, FilePath, overwrite: true);
    }
}
