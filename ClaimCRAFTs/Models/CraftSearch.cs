namespace ClaimCRAFTs.Models;

public static class CraftSearch
{
    // Match displayed product and resolved character name; never query the API.
    public static bool Matches(string? query, string? item, string? character)
    {
        var text = query?.Trim();
        return string.IsNullOrEmpty(text) ||
            (item?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (character?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
