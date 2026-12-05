using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ClaimCRAFTs.Controls;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private bool _dockLocked;
    private bool _applyingWorkspace;
    private WindowSyncButton? _dockLockButton;

    private void InitializeWorkspaceControls()
    {
        _dockLockButton = new WindowSyncButton(false, SetDockLocked);
        DockLockHost.Content = _dockLockButton;
    }

    private void SetDockLocked(bool locked)
    {
        if (_applyingWorkspace || _dragSessionActive || _cardResizeActive) return;
        if (locked && (!_dockConfirmed || _dockSide == DockSide.None))
        {
            if (!TryDockDetached())
            {
                MessageBox.Show(this, "There is not enough usable screen space to dock both windows.",
                    "ClaimCRAFTs", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }
        _dockLocked = locked;
        _dockLockButton?.SetLocked(locked);
        FollowMainIfDocked();
        CaptureNormalPlacement();
        SavePlacement();
    }

    private static void ApplyBounds(Window window, Rect bounds)
    {
        window.Width = bounds.Width;
        window.Height = bounds.Height;
        window.Left = bounds.Left;
        window.Top = bounds.Top;
    }

    private static Rect ExplicitBounds(Window window) =>
        new(window.Left, window.Top, window.Width, window.Height);

    private bool TryDockDetached()
    {
        if (!TryGetMainWorkArea(out var work)) return false;
        var main = ExplicitBounds(_main);
        var passive = ExplicitBounds(this);
        if (!TryAdjacentDock(work, main, passive, MinWidth, MinHeight,
                             out var side, out var destination))
        {
            // If Main is too close to all available edges, fit the pair into
            // the current monitor without unnecessarily making them full-height.
            if (!TryWorkspaceLayout(work, main, _main.MinWidth, _main.MinHeight,
                    MinWidth, MinHeight, DockSide.Right, out var m, out var p, out side))
                return false;
            if (side is DockSide.Left or DockSide.Right)
            {
                m.Height = Math.Clamp(main.Height, _main.MinHeight, work.Height);
                p.Height = Math.Clamp(passive.Height, MinHeight, work.Height);
            }
            else
            {
                m.Width = Math.Clamp(main.Width, _main.MinWidth, work.Width);
                p.Width = Math.Clamp(passive.Width, MinWidth, work.Width);
            }
            _applyingWorkspace = true;
            try { ApplyBounds(_main, m); ApplyBounds(this, p); }
            finally { _applyingWorkspace = false; }
        }
        else
        {
            _applyingWorkspace = true;
            try { ApplyBounds(this, destination); }
            finally { _applyingWorkspace = false; }
        }
        _dockSide = side;
        _dockConfirmed = true;
        return true;
    }

    internal static bool TryAdjacentDock(Rect work, Rect main, Rect passive,
        double minWidth, double minHeight, out DockSide side, out Rect bounds)
    {
        var best = double.PositiveInfinity;
        var chosen = DockSide.None;
        var result = Rect.Empty;
        void Consider(DockSide candidate, double spaceWidth, double spaceHeight)
        {
            if (spaceWidth < minWidth || spaceHeight < minHeight) return;
            var w = Math.Min(passive.Width, spaceWidth);
            var h = Math.Min(passive.Height, spaceHeight);
            var x = candidate switch
            {
                DockSide.Left => main.Left - w,
                DockSide.Right => main.Right,
                _ => main.Left
            };
            var y = candidate switch
            {
                DockSide.Top => main.Top - h,
                DockSide.Bottom => main.Bottom,
                _ => main.Top
            };
            var rect = new Rect(x, y, w, h);
            if (!work.Contains(rect)) return;
            var distance = (rect.TopLeft - passive.TopLeft).Length;
            if (distance >= best) return;
            best = distance;
            chosen = candidate;
            result = rect;
        }
        Consider(DockSide.Left, main.Left - work.Left, work.Bottom - main.Top);
        Consider(DockSide.Right, work.Right - main.Right, work.Bottom - main.Top);
        Consider(DockSide.Top, work.Right - main.Left, main.Top - work.Top);
        Consider(DockSide.Bottom, work.Right - main.Left, work.Bottom - main.Bottom);
        side = chosen;
        bounds = result;
        return chosen != DockSide.None;
    }

    // Pure geometry: respect the taskbar/work area and keep the two windows
    // disjoint. Prefer the existing side, with a stacked fallback on narrow screens.
    internal static bool TryWorkspaceLayout(Rect work, Rect main,
        double mainMinWidth, double mainMinHeight, double passiveMinWidth,
        double passiveMinHeight, DockSide preferredSide,
        out Rect mainBounds, out Rect passiveBounds, out DockSide side)
    {
        mainBounds = passiveBounds = Rect.Empty;
        side = DockSide.None;
        if (work.IsEmpty || work.Width <= 0 || work.Height <= 0) return false;
        var canHorizontal = work.Width >= mainMinWidth + passiveMinWidth &&
                            work.Height >= Math.Max(mainMinHeight, passiveMinHeight);
        var canVertical = work.Height >= mainMinHeight + passiveMinHeight &&
                          work.Width >= Math.Max(mainMinWidth, passiveMinWidth);
        if (!canHorizontal && !canVertical) return false;
        var vertical = canVertical && (!canHorizontal ||
            preferredSide is DockSide.Top or DockSide.Bottom);
        if (vertical)
        {
            var height = Math.Clamp(main.Height, mainMinHeight, work.Height - passiveMinHeight);
            var above = preferredSide == DockSide.Top;
            var other = work.Height - height;
            mainBounds = new Rect(work.Left, above ? work.Top + other : work.Top, work.Width, height);
            passiveBounds = new Rect(work.Left, above ? work.Top : mainBounds.Bottom, work.Width, other);
            side = above ? DockSide.Top : DockSide.Bottom;
        }
        else
        {
            var width = Math.Clamp(main.Width, mainMinWidth, work.Width - passiveMinWidth);
            var left = preferredSide == DockSide.Left;
            var other = work.Width - width;
            mainBounds = new Rect(left ? work.Left + other : work.Left, work.Top, width, work.Height);
            passiveBounds = new Rect(left ? work.Left : mainBounds.Right, work.Top, other, work.Height);
            side = left ? DockSide.Left : DockSide.Right;
        }
        return true;
    }

    private void FillWorkspace_Click(object sender, RoutedEventArgs e)
    {
        if (_dragSessionActive || _cardResizeActive || _applyingWorkspace) return;
        if (!TryGetMainWorkArea(out var work)) return;
        var main = ExplicitBounds(_main);
        var passive = ExplicitBounds(this);
        var preferred = _dockConfirmed ? _dockSide :
            passive.Left < main.Left ? DockSide.Left : DockSide.Right;
        if (!TryWorkspaceLayout(work, main, _main.MinWidth, _main.MinHeight,
                MinWidth, MinHeight, preferred, out var m, out var p, out var side))
        {
            MessageBox.Show(this, "This monitor's work area is too small for both windows.",
                "ClaimCRAFTs", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        // A one-shot arrangement, not a special window mode. Suppress
        // geometry events only while applying the two rectangles.
        // Leave the existing lock state and standard window chrome untouched.
        _applyingWorkspace = true;
        try
        {
            _dockSide = side;
            _dockConfirmed = true;
            ApplyBounds(_main, m);
            ApplyBounds(this, p);
        }
        finally { _applyingWorkspace = false; }

        FollowMainIfDocked();
        SavePlacement();
        _main.OnFilterPreferencesChanged(saveOnly: true);
        QueueCardResize();
    }

    private bool TryGetMainWorkArea(out Rect work)
    {
        work = Rect.Empty;
        var hwnd = new WindowInteropHelper(_main).Handle;
        var monitor = MonitorFromWindow(hwnd, 2); // nearest monitor
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info) ||
            !GetWindowRect(hwnd, out var window)) return false;
        var fromDevice = PresentationSource.FromVisual(_main)?.CompositionTarget?.TransformFromDevice
                         ?? Matrix.Identity;
        // Convert offsets relative to the actual Main HWND, not absolute
        // physical coordinates, so negative and mixed-DPI monitor origins work.
        var start = fromDevice.Transform(new Vector(info.Work.Left - window.Left,
                                                    info.Work.Top - window.Top));
        var size = fromDevice.Transform(new Vector(info.Work.Right - info.Work.Left,
                                                  info.Work.Bottom - info.Work.Top));
        if (size.X <= 0 || size.Y <= 0) return false;
        work = new Rect(_main.Left + start.X, _main.Top + start.Y, size.X, size.Y);
        return true;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
}
