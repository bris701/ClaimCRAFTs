namespace ClaimCRAFTs.Models;

public sealed record ClaimOption(string Id, string Name, int Region, int? Tier);
public sealed record ClaimMember(string Id, string Name, bool CanUseStorage);

public sealed record ClaimDetails(
    string Id,
    string Name,
    string OwnerId,
    IReadOnlyDictionary<string, ClaimMember> Members);

public enum OwnerKind { Member, NoPermissions, NonMember }

public sealed record CraftProject(
    string Id,
    string OwnerId,
    string OwnerName,
    string BuildingName,
    IReadOnlyList<long> FunctionIds,
    string RecipeName,
    long Quantity,
    long? Progress,
    long? ProgressTotal,
    string Status,
    DateTimeOffset? LockExpiration,
    string? OutputName)
{
    public int? ProgressPercent => Progress is >= 0 && ProgressTotal is > 0
        ? (int)Math.Clamp(Math.Floor((decimal)Progress.Value * 100 / ProgressTotal.Value + .5m), 0, 100)
        : null;

    public bool IsFinished => string.Equals(Status, "Complete", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Status, "Completed", StringComparison.OrdinalIgnoreCase)
        || ProgressPercent == 100;
}

public sealed record CraftSnapshot(
    ClaimDetails Claim, IReadOnlyList<CraftProject> Projects, IReadOnlyList<PassiveCraft> Passives);

public sealed record PassiveCraft(
    string Id, string BuildingId, string BuildingName, IReadOnlyList<long> FunctionIds,
    string OwnerId, string OwnerName, int RecipeId, string RecipeName, string? OutputName,
    int? OutputTier, string Status, DateTimeOffset? Timestamp, double? DurationSeconds, long? Slot)
{
    public IReadOnlyList<string> OutputNames { get; init; } = [];

    public DateTimeOffset? FinishesAt =>
        Status.Equals("Processing", StringComparison.OrdinalIgnoreCase) &&
        Timestamp is DateTimeOffset started && DurationSeconds is double seconds &&
        double.IsFinite(seconds) && seconds >= 0 && seconds < 315360000
            ? started.AddSeconds(seconds) : null;

    public string ProductName
    {
        get
        {
            var name = (OutputNames.Count > 1 ? string.Join(" + ", OutputNames) : OutputName ?? RecipeName).Trim();
            while (name.EndsWith(" Output", StringComparison.OrdinalIgnoreCase))
                name = name[..^" Output".Length].TrimEnd();
            return name;
        }
    }
}

public sealed record LiveMessage(
    string Type, string? ClaimId, string? CraftId, long? Progress, DateTimeOffset? LockExpiration,
    string? Status = null, long? Slot = null, DateTimeOffset? Timestamp = null);
