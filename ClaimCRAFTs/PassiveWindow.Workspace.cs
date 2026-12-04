using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using ClaimCRAFTs.Controls;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private bool _dockLocked;
    private bool _workspaceFilled;
    private bool _applyingWorkspace;
    private WindowSyncButton? _dockLockButton;
    private Rect _workspaceSavedMain;
    private Rect _workspaceSavedPassive;
    private DockSide _workspaceSavedSide;
    private bool _workspaceSavedConfirmed;
    private WindowChrome? _savedMainChrome;
    private WindowChrome? _savedPassiveChrome;

    internal bool IsWorkspaceFilled => _workspaceFilled || _applyingWorkspace;

    private void InitializeWorkspaceControls()
    {
        _dockLockButton = new WindowSyncButton(false, SetDockLocked);
        DockLockHost.Content = _dockLockButton;
    }

    private void SetDockLocked(bool locked)
    {
        if (_workspaceFilled || _applyingWorkspace || _dragSessionActive) return;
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
        if (_dragSessionActive || _applyingWorkspace) return;
        if (_workspaceFilled)
        {
            RestoreWorkspaceForShutdown();
            return;
        }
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

        _workspaceSavedMain = main;
        _workspaceSavedPassive = passive;
        _workspaceSavedSide = _dockSide;
        _workspaceSavedConfirmed = _dockConfirmed;
        _workspaceFilled = true;
        _applyingWorkspace = true;
        try
        {
            _savedMainChrome = WindowChrome.GetWindowChrome(_main);
            _savedPassiveChrome = WindowChrome.GetWindowChrome(this);
            SetWorkspaceChrome(_main, _savedMainChrome);
            SetWorkspaceChrome(this, _savedPassiveChrome);
            _dockSide = side;
            _dockConfirmed = true;
            ApplyBounds(_main, m);
            ApplyBounds(this, p);
            WorkspaceGlyph.Foreground = new SolidColorBrush(Color.FromRgb(232, 201, 104));
            WorkspaceButton.ToolTip = "Restore Workspace";
            DockLockHost.IsEnabled = false;
        }
        finally { _applyingWorkspace = false; }
        QueueCardResize();
    }

    private static void SetWorkspaceChrome(Window window, WindowChrome? original)
    {
        if (original is null) return;
        var chrome = (WindowChrome)original.Clone();
        chrome.CaptionHeight = 0;
        chrome.ResizeBorderThickness = new Thickness(0);
        WindowChrome.SetWindowChrome(window, chrome);
    }

    // The full-workspace geometry is transient. Closing/hiding Passives or
    // exiting the application returns to the saved normal arrangement.
    internal void RestoreWorkspaceForShutdown()
    {
        if (!_workspaceFilled || _applyingWorkspace) return;
        _applyingWorkspace = true;
        try
        {
            _dockSide = _workspaceSavedSide;
            _dockConfirmed = _workspaceSavedConfirmed;
            ApplyBounds(_main, _workspaceSavedMain);
            ApplyBounds(this, _workspaceSavedPassive);
            WindowChrome.SetWindowChrome(_main, _savedMainChrome);
            WindowChrome.SetWindowChrome(this, _savedPassiveChrome);
            _savedMainChrome = null;
            _savedPassiveChrome = null;
            WorkspaceGlyph.Foreground = new SolidColorBrush(Color.FromRgb(184, 204, 215));
            WorkspaceButton.ToolTip = "Fill Workspace";
            DockLockHost.IsEnabled = true;
            _workspaceFilled = false;
        }
        finally { _applyingWorkspace = false; }
        // Save the restored normal rectangle, never the temporary full-height
        // rectangle from the previous layout pass.
        CaptureNormalPlacement();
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
