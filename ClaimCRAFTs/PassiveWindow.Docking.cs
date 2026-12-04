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
    private bool _dockConfirmed;

    private void InitializeMagnet()
    {
        _main.LocationChanged += (_, _) => FollowMainIfDocked();
        _main.SizeChanged += (_, _) => FollowMainIfDocked();
        _main.StateChanged += (_, _) => FollowMainIfDocked();
        LocationChanged += (_, _) =>
        {
            if (_dockLocked) FollowMainIfDocked();
            CaptureNormalPlacement();
        };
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
            _main.Width, _main.Height)
        : _main.RestoreBounds;

    private Rect PassiveNormalBounds() => new(Left, Top,
        Width, Height);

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
        // Restore the complete relationship before any geometry event can
        // persist it. In particular, do not overwrite a saved lock with the
        // default false value while following Main during initial placement.
        var savedSide = _settings.PassiveDockSide;
        var savedConfirmed = _settings.PassiveDockConfirmed;
        var savedLocked = _settings.PassiveDockLocked;
        var hasSaved = ValidPassiveRect(_lastNormalBounds);
        _initialPlacementDone = true;
        var main = MainNormalBounds();
        var passive = PassiveNormalBounds();

        if (!hasSaved)
        {
            // First run: position next to Main, but do not establish docking
            // until the user actually drags and releases beside an edge.
            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
            if (main.Right + passive.Width <= virtualRight)
            {
                Left = main.Right; Top = main.Top;
            }
            else if (main.Left - passive.Width >= virtualLeft)
            {
                Left = main.Left - passive.Width; Top = main.Top;
            }
            else
            {
                Left = main.Left; Top = main.Bottom;
            }
        }
        else if (savedConfirmed &&
                 savedSide is string saved &&
                 Enum.TryParse<DockSide>(saved, out var dock) && dock != DockSide.None)
        {
            _dockSide = dock;
            _dockConfirmed = true;
            _dockLocked = savedLocked;
            FollowMainIfDocked();
        }
        // Old settings may contain an automatically inferred side. They remain
        // detached unless a confirmed docking relationship was explicitly saved.
        _dockLocked = savedLocked && _dockConfirmed;
        _dockLockButton?.SetLocked(_dockLocked);
        CaptureNormalPlacement();
    }

    private void FollowMainIfDocked()
    {
        if (_workspaceFilled || _applyingWorkspace || !_initialPlacementDone || _movingFromMain || _draggingWindow ||
            !_dockConfirmed || _dockSide == DockSide.None || WindowState != WindowState.Normal ||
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
            _dockConfirmed = false;
            CaptureNormalPlacement();
            return;
        }
        _dockSide = NearestDockSide(MainNormalBounds(), PassiveNormalBounds(), 40);
        _dockConfirmed = _dockSide != DockSide.None;
        FollowMainIfDocked();
        CaptureNormalPlacement();
    }

    private void DragWindowWithMagnet()
    {
        if (_dockLocked || _workspaceFilled) return;
        _draggingWindow = true;
        // A window dragged away from Main is free immediately; it can only
        // reattach through a fresh successful snap on release.
        _dockSide = DockSide.None;
        _dockConfirmed = false;
        try { DragMove(); }
        finally
        {
            _draggingWindow = false;
            SnapToMainOnRelease();
            SavePlacement();
        }
    }
}
