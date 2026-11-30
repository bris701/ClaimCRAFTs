using System.Windows;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private enum DockSide { None, Left, Right }

    private DockSide _dockSide;
    private bool _initialPlacementDone;
    private bool _movingFromMain;
    private bool _draggingWindow;

    private void InitializeMagnet()
    {
        Loaded += (_, _) => EnsureInitialPlacement();
        _main.LocationChanged += (_, _) => FollowMainIfDocked();
        _main.SizeChanged += (_, _) => FollowMainIfDocked();
        _main.StateChanged += (_, _) => FollowMainIfDocked();
        SizeChanged += (_, _) => FollowMainIfDocked();
    }

    private void EnsureInitialPlacement()
    {
        if (_initialPlacementDone) return;
        _initialPlacementDone = true;
        var hasSaved = _settings.PassiveWindowLeft is double &&
                       _settings.PassiveWindowTop is double;
        if (!hasSaved)
        {
            // Prefer a side-by-side pair without hiding the main window.
            var right = _main.Left + _main.ActualWidth;
            var left = _main.Left - (ActualWidth > 0 ? ActualWidth : Width);
            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
            _dockSide = right + (ActualWidth > 0 ? ActualWidth : Width) <= virtualRight || left < virtualLeft
                ? DockSide.Right : DockSide.Left;
            Top = _main.Top;
            Left = _dockSide == DockSide.Right ? right : left;
        }
        else
        {
            // A previously docked pair stays docked across launches. A deliberately
            // detached window keeps its own location.
            var right = _main.Left + _main.ActualWidth;
            var left = _main.Left - (ActualWidth > 0 ? ActualWidth : Width);
            if (Math.Abs(Top - _main.Top) <= 24)
            {
                if (Math.Abs(Left - right) <= 24) _dockSide = DockSide.Right;
                else if (Math.Abs(Left - left) <= 24) _dockSide = DockSide.Left;
            }
        }
        FollowMainIfDocked();
    }

    private void FollowMainIfDocked()
    {
        if (!_initialPlacementDone || _movingFromMain || _draggingWindow ||
            _dockSide == DockSide.None || _main.WindowState != WindowState.Normal ||
            WindowState != WindowState.Normal) return;
        _movingFromMain = true;
        try
        {
            Top = _main.Top;
            Left = _dockSide == DockSide.Right
                ? _main.Left + _main.ActualWidth
                : _main.Left - (ActualWidth > 0 ? ActualWidth : Width);
        }
        finally { _movingFromMain = false; }
    }

    private void SnapToMainOnRelease()
    {
        var right = _main.Left + _main.ActualWidth;
        var left = _main.Left - (ActualWidth > 0 ? ActualWidth : Width);
        const double magnetDistance = 26;
        if (_main.WindowState != WindowState.Normal ||
            Math.Abs(Top - _main.Top) > 60)
        {
            _dockSide = DockSide.None;
            return;
        }
        if (Math.Abs(Left - right) <= magnetDistance)
            _dockSide = DockSide.Right;
        else if (Math.Abs(Left - left) <= magnetDistance)
            _dockSide = DockSide.Left;
        else
            _dockSide = DockSide.None;
        FollowMainIfDocked();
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
