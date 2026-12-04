using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ClaimCRAFTs;

internal static class WindowIcon
{
    // Keep a consistent taskbar identity across versions of the standalone EXE.
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, uint count);
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    public static void SetApplicationIdentity()
    {
        try { _ = SetCurrentProcessExplicitAppUserModelID("ClaimCRAFTs.Desktop"); }
        catch (Exception) { /* Icon identity must never prevent startup. */ }
    }

    public static void ApplyNative(Window window)
    {
        var big = new IntPtr[1];
        var small = new IntPtr[1];
        window.SourceInitialized += (_, _) =>
        {
            try
            {
                var path = Environment.ProcessPath;
                if (path is null || !Path.GetFileName(path).Equals("ClaimCRAFTs.exe", StringComparison.OrdinalIgnoreCase)) return;
                if (ExtractIconEx(path, 0, big, small, 1) != 1) return;
                var hwnd = new WindowInteropHelper(window).Handle;
                if (big[0] != IntPtr.Zero) SendMessage(hwnd, 0x0080, new IntPtr(1), big[0]);
                if (small[0] != IntPtr.Zero) SendMessage(hwnd, 0x0080, IntPtr.Zero, small[0]);
            }
            catch (Exception) { /* Keep the existing WPF resource icon as fallback. */ }
        };
        window.Closed += (_, _) =>
        {
            if (big[0] != IntPtr.Zero) DestroyIcon(big[0]);
            if (small[0] != IntPtr.Zero && small[0] != big[0]) DestroyIcon(small[0]);
        };
    }
}
