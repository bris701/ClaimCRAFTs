using ClaimCRAFTs.Services;

namespace ClaimCRAFTs.Models;

public static class ClaimAccess
{
    public static OwnerKind Classify(ClaimDetails claim, string playerId)
    {
        if (playerId == claim.OwnerId) return OwnerKind.Member;
        return claim.Members.TryGetValue(playerId, out var member)
            ? member.CanUseStorage ? OwnerKind.Member : OwnerKind.NoPermissions
            : OwnerKind.NonMember;
    }

    // The passive legend counts unique characters, never individual jobs.
    // Membership visibility is deliberately not applied: disabled groups keep
    // their badge totals so users know how many characters are hidden.
    public static int PassiveOwnerCount(
        ClaimDetails claim, IEnumerable<PassiveCraft> jobs,
        ViewFilters filters, OwnerKind kind) =>
        jobs.Where(c => (filters.AllPlayers ||
                         filters.PlayerIds.Contains(c.OwnerId, StringComparer.Ordinal)) &&
                        Classify(claim, c.OwnerId) == kind)
            .Select(c => c.OwnerId)
            .Distinct(StringComparer.Ordinal)
            .Count();

    public static string OwnerName(ClaimDetails claim, string playerId, string? fromCraft)
    {
        if (!string.IsNullOrWhiteSpace(fromCraft)) return fromCraft;
        if (claim.Members.TryGetValue(playerId, out var member)) return member.Name;
        return playerId;
    }
}
