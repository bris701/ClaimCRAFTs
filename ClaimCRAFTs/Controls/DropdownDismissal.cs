using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace ClaimCRAFTs.Controls;

/// <summary>
/// A native Popup with StaysOpen=false captures the mouse. Clicking its
/// trigger may auto-close it before the trigger's Click handler executes,
/// causing the handler to reopen it. Keep native placement, but manage
/// dismissal without capturing the mouse away from the trigger.
/// </summary>
internal static class DropdownDismissal
{
    public static void Attach(Popup popup, FrameworkElement anchor)
    {
        popup.StaysOpen = true;
        var host = Window.GetWindow(anchor);
        var app = Application.Current;
        var input = InputManager.Current;

        // IsMouseOver uses WPF hit testing in the appropriate HWND/DPI
        // coordinate space, including when a menu crosses a monitor edge.
        void OnInput(object sender, PreProcessInputEventArgs e)
        {
            if (!popup.IsOpen) return;
            if (e.StagingItem.Input is MouseButtonEventArgs mouse &&
                mouse.ButtonState == MouseButtonState.Pressed)
            {
                if (!anchor.IsMouseOver && popup.Child?.IsMouseOver != true)
                    popup.IsOpen = false;
            }
            else if (e.StagingItem.Input is KeyEventArgs key &&
                     key.IsDown && key.Key == Key.Escape)
            {
                popup.IsOpen = false;
                key.Handled = true;
            }
        }

        void OnAppDeactivated(object? sender, EventArgs e) => popup.IsOpen = false;
        void OnHostDeactivated(object? sender, EventArgs e)
        {
            // Search boxes in the popup can take focus in a separate HWND.
            // Wait for that focus transition before deciding to dismiss.
            anchor.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (popup.IsOpen && host?.IsActive != true &&
                    popup.Child?.IsKeyboardFocusWithin != true)
                    popup.IsOpen = false;
            }), DispatcherPriority.Input);
        }
        void OnHostStateChanged(object? sender, EventArgs e)
        {
            if (host?.WindowState == WindowState.Minimized) popup.IsOpen = false;
        }
        void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!anchor.IsVisible) popup.IsOpen = false;
        }
        void OnUnloaded(object sender, RoutedEventArgs e) => popup.IsOpen = false;
        void Reposition(object? sender, EventArgs e)
        {
            if (!popup.IsOpen) return;
            var offset = popup.HorizontalOffset;
            popup.HorizontalOffset = offset + .1;
            popup.HorizontalOffset = offset;
        }

        input.PreProcessInput += OnInput;
        if (app is not null) app.Deactivated += OnAppDeactivated;
        anchor.IsVisibleChanged += OnVisibilityChanged;
        anchor.Unloaded += OnUnloaded;
        if (host is not null)
        {
            host.Deactivated += OnHostDeactivated;
            host.StateChanged += OnHostStateChanged;
            host.LocationChanged += Reposition;
            host.SizeChanged += Reposition;
        }
        popup.Closed += (_, _) =>
        {
            input.PreProcessInput -= OnInput;
            if (app is not null) app.Deactivated -= OnAppDeactivated;
            anchor.IsVisibleChanged -= OnVisibilityChanged;
            anchor.Unloaded -= OnUnloaded;
            if (host is not null)
            {
                host.Deactivated -= OnHostDeactivated;
                host.StateChanged -= OnHostStateChanged;
                host.LocationChanged -= Reposition;
                host.SizeChanged -= Reposition;
            }
        };
    }
}
