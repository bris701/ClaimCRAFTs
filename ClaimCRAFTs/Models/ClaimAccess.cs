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

    public static string OwnerName(ClaimDetails claim, string playerId, string? fromCraft)
    {
        if (!string.IsNullOrWhiteSpace(fromCraft)) return fromCraft;
        if (claim.Members.TryGetValue(playerId, out var member)) return member.Name;
        return playerId;
    }
}
