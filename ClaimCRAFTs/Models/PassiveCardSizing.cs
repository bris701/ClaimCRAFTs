namespace ClaimCRAFTs.Models;

public static class PassiveCardSizing
{
    public const int DefaultRows = 5;
    // Every craft line has the same height, including its breathing room.
    public const double RowHeight = 18;

    public static int VisibleRows(int available, int preferred) =>
        Math.Min(Math.Max(0, available), preferred > 0 ? preferred : DefaultRows);

    public static int SnapRows(int initialRows, double delta, int available)
    {
        if (available <= 0) return 0;
        if (!double.IsFinite(delta)) return Math.Clamp(initialRows, 1, available);
        var target = initialRows + Math.Round(delta / RowHeight, MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(target, 1d, available);
    }
}
