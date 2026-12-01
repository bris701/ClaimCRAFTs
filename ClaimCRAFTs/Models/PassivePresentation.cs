using ClaimCRAFTs.Services;

namespace ClaimCRAFTs.Models;

public sealed record PassiveRow(
    string Station, string OwnerId, string Product, int RecipeId,
    string Status, int Quantity, DateTimeOffset? FinishesAt, IReadOnlyList<string> JobIds);

public static class PassivePresentation
{
    public static readonly string[] DefaultStations =
    [
        "Smelters", "Kilns", "Looms", "Tubs", "Ovens",
        "Apiaries", "Peach Trees", "Casks", "Hutches"
    ];

    public const string Other = "Other / Unknown";

    // Match the physical station's family, ignoring building tier. Unrecognized types
    // are always shown rather than silently discarded.
    public static string Station(PassiveCraft craft)
    {
        var name = craft.BuildingName;
        if (name.Contains("smelt", StringComparison.OrdinalIgnoreCase)) return "Smelters";
        if (name.Contains("kiln", StringComparison.OrdinalIgnoreCase)) return "Kilns";
        if (name.Contains("loom", StringComparison.OrdinalIgnoreCase)) return "Looms";
        if (name.Contains("tub", StringComparison.OrdinalIgnoreCase)) return "Tubs";
        if (name.Contains("oven", StringComparison.OrdinalIgnoreCase)) return "Ovens";
        if (name.Contains("apiar", StringComparison.OrdinalIgnoreCase)) return "Apiaries";
        if (name.Contains("peach", StringComparison.OrdinalIgnoreCase)) return "Peach Trees";
        if (name.Contains("cask", StringComparison.OrdinalIgnoreCase)) return "Casks";
        if (name.Contains("hutch", StringComparison.OrdinalIgnoreCase)) return "Hutches";
        return Other;
    }

    private static long Second(DateTimeOffset? time) =>
        time?.ToUnixTimeSeconds() ?? long.MinValue;

    public static IReadOnlyList<PassiveRow> Rows(IEnumerable<PassiveCraft> crafts)
    {
        // Recipe and tier are part of the key so identically timed crafts of different
        // products never merge. Station IDs are intentionally excluded.
        return crafts.GroupBy(c => (
                Station: Station(c), c.OwnerId, c.RecipeId, c.OutputTier,
                Product: c.ProductName,
                Status: c.Status,
                Finish: c.Status == "Processing" ? Second(c.FinishesAt) : long.MinValue))
            .Select(g => new PassiveRow(g.Key.Station, g.Key.OwnerId,
                g.Key.Product, g.Key.RecipeId, g.Key.Status, g.Count(),
                g.First().FinishesAt, g.Select(c => c.Id).ToArray()))
            .OrderBy(row => row.Status == "Complete" ? 0
                : row.Status == "Processing" ? 1
                : row.Status == "Queued" ? 2 : 3)
            .ThenBy(row => row.Status == "Processing"
                ? row.FinishesAt ?? DateTimeOffset.MaxValue : DateTimeOffset.MinValue)
            .ThenBy(row => row.Product, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<string> StationOrder(ClaimViewPreferences preferences)
    {
        var stored = preferences.StationOrder ?? [];
        return stored.Concat(DefaultStations)
            .Distinct(StringComparer.Ordinal)
            .Concat([Other]).Distinct(StringComparer.Ordinal).ToArray();
    }

    public static IReadOnlyList<string> PlayerOrder(
        ClaimViewPreferences preferences, IEnumerable<(string Id, string Name)> owners,
        string? station = null)
    {
        var players = owners.GroupBy(o => o.Id, StringComparer.Ordinal)
            .Select(g => g.First()).ToArray();
        var ids = players.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var saved = preferences.PlayerOrder ?? [];
        // Migrate implicitly: any station without an override uses the old
        // ordering. A station gains its own saved order only on its first move.
        if (station is not null &&
            preferences.StationPlayerOrders?.TryGetValue(station, out var local) == true)
            saved = local;
        return saved.Where(ids.Contains)
            .Concat(players.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                           .Select(p => p.Id))
            .Distinct(StringComparer.Ordinal).ToArray();
    }

    public static void MoveAfter(List<string> order, string id, string target,
        IEnumerable<string> all)
    {
        if (id == target) return;
        var arranged = order.Concat(all).Distinct(StringComparer.Ordinal).ToList();
        if (!arranged.Contains(id) || !arranged.Contains(target)) return;
        arranged.Remove(id);
        arranged.Insert(arranged.IndexOf(target) + 1, id);
        order.Clear();
        order.AddRange(arranged);
    }

    public static void MoveBefore(List<string> order, string id, string target,
        IEnumerable<string> all)
    {
        if (id == target) return;
        // Materialize the full order before moving, including players currently hidden
        // by filters or with projects in other station categories.
        var arranged = order.Concat(all).Distinct(StringComparer.Ordinal).ToList();
        if (!arranged.Contains(id) || !arranged.Contains(target)) return;
        arranged.Remove(id);
        arranged.Insert(arranged.IndexOf(target), id);
        order.Clear();
        order.AddRange(arranged);
    }
}
