using System.Windows;

namespace ClaimCRAFTs;

/// <summary>
/// A single, persisted docking relationship with Main. The companion follows
/// Main only while magnetically attached; drag far enough away to detach.
/// Magnets are available on all four sides without restricting free placement.
/// </summary>
public partial class PassiveWindow
{
    internal enum DockSide { None, Left, Right, Top, Bottom }
    private DockSide _dockSide;
    private bool _initialPlacementDone;
    private bool _movingFromMain;
    private bool _draggingWindow;

    private void InitializeMagnet()
    {
        _main.LocationChanged += (_, _) => FollowMainIfDocked();
        _main.SizeChanged += (_, _) => FollowMainIfDocked();
        _main.StateChanged += (_, _) => FollowMainIfDocked();
        LocationChanged += (_, _) => CaptureNormalPlacement();
        SizeChanged += (_, _) =>
        {
            FollowMainIfDocked();
            CaptureNormalPlacement();
        };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal)
            {
                FollowMainIfDocked();
                CaptureNormalPlacement();
            }
            else SavePlacement();
        };
    }

    private static double SpanOverlap(double a, double aw, double b, double bw) =>
        Math.Max(0, Math.Min(a + aw, b + bw) - Math.Max(a, b));

    private Rect MainNormalBounds() => _main.WindowState == WindowState.Normal
        ? new Rect(_main.Left, _main.Top,
            _main.ActualWidth > 0 ? _main.ActualWidth : _main.Width,
            _main.ActualHeight > 0 ? _main.ActualHeight : _main.Height)
        : _main.RestoreBounds;

    private Rect PassiveNormalBounds() => new(Left, Top,
        ActualWidth > 0 ? ActualWidth : Width,
        ActualHeight > 0 ? ActualHeight : Height);

    internal static DockSide NearestDockSide(Rect main, Rect passive, double radius)
    {
        // Require an overlap on the perpendicular axis to prevent snapping to a
        // distant edge that merely has the same X or Y coordinate.
        var verticalOverlap = SpanOverlap(main.Top, main.Height, passive.Top, passive.Height);
        var horizontalOverlap = SpanOverlap(main.Left, main.Width, passive.Left, passive.Width);
        var verticalEligible = verticalOverlap >= Math.Min(60, Math.Min(main.Height, passive.Height) / 3);
        var horizontalEligible = horizontalOverlap >= Math.Min(80, Math.Min(main.Width, passive.Width) / 3);
        var distance = double.PositiveInfinity;
        var closest = DockSide.None;

        void Consider(DockSide candidate, double gap, bool eligible)
        {
            var diff = Math.Abs(gap);
            if (!eligible || diff > radius || diff >= distance) return;
            distance = diff;
            closest = candidate;
        }
        Consider(DockSide.Right, passive.Left - main.Right, verticalEligible);
        Consider(DockSide.Left, passive.Right - main.Left, verticalEligible);
        Consider(DockSide.Bottom, passive.Top - main.Bottom, horizontalEligible);
        Consider(DockSide.Top, passive.Bottom - main.Top, horizontalEligible);
        return closest;
    }

    private void EnsureInitialPlacement()
    {
        if (_initialPlacementDone) return;
        _initialPlacementDone = true;
        var hasSaved = ValidPassiveRect(_lastNormalBounds);
        var main = MainNormalBounds();
        var passive = PassiveNormalBounds();

        if (!hasSaved)
        {
            // New installations open beside Main; prefer the right side.
            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
            if (main.Right + passive.Width <= virtualRight) _dockSide = DockSide.Right;
            else if (main.Left - passive.Width >= virtualLeft) _dockSide = DockSide.Left;
            else _dockSide = DockSide.Bottom;
            FollowMainIfDocked();
        }
        else if (_settings.PassiveDockSide is string saved &&
                 Enum.TryParse<DockSide>(saved, out var dock))
        {
            _dockSide = dock;
            FollowMainIfDocked();
        }
        else
        {
            // Old settings had only a rectangle. Infer adjacency once.
            _dockSide = NearestDockSide(main, passive, 24);
        }
        CaptureNormalPlacement();
    }

    private void FollowMainIfDocked()
    {
        if (!_initialPlacementDone || _movingFromMain || _draggingWindow ||
            _dockSide == DockSide.None || WindowState != WindowState.Normal ||
            _main.WindowState != WindowState.Normal) return;
        var main = MainNormalBounds();
        var passive = PassiveNormalBounds();
        _movingFromMain = true;
        try
        {
            switch (_dockSide)
            {
                case DockSide.Left:
                    Left = main.Left - passive.Width;
                    Top = main.Top;
                    break;
                case DockSide.Right:
                    Left = main.Right;
                    Top = main.Top;
                    break;
                case DockSide.Top:
                    Left = main.Left;
                    Top = main.Top - passive.Height;
                    break;
                case DockSide.Bottom:
                    Left = main.Left;
                    Top = main.Bottom;
                    break;
            }
        }
        finally { _movingFromMain = false; }
        CaptureNormalPlacement();
    }

    private void SnapToMainOnRelease()
    {
        if (_main.WindowState != WindowState.Normal)
        {
            _dockSide = DockSide.None;
            CaptureNormalPlacement();
            return;
        }
        _dockSide = NearestDockSide(MainNormalBounds(), PassiveNormalBounds(), 30);
        FollowMainIfDocked();
        CaptureNormalPlacement();
    }

    private void DragWindowWithMagnet()
    {
        _draggingWindow = true;
        try { DragMove(); }
        finally
        {
            _draggingWindow = false;
            SnapToMainOnRelease();
            SavePlacement();
        }
    }
}
