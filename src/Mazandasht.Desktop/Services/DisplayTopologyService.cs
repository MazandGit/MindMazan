using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace Mazandasht.Desktop.Services
{
    public static class DisplayTopologyService
    {
        public static int ScreenCount { get { return Forms.Screen.AllScreens.Length; } }

        public static Forms.Screen GetPrimaryScreen()
        {
            return Forms.Screen.AllScreens.FirstOrDefault(s => s.Primary);
        }

        public static Forms.Screen GetScreenByKey(string displayKey)
        {
            if (string.Equals(displayKey, "PRIMARY", StringComparison.OrdinalIgnoreCase))
                return GetPrimaryScreen();
            if (string.Equals(displayKey, "SECONDARY", StringComparison.OrdinalIgnoreCase))
                return GetSecondaryScreen();
            throw new ArgumentException("شناسه نمایشگر معتبر نیست.", nameof(displayKey));
        }

        public static string GetDisplayKeyForWindow(Window window)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return GetSecondaryScreen() == null ? "PRIMARY" : "SECONDARY";
            var screen = Forms.Screen.FromHandle(handle);
            return screen.Primary ? "PRIMARY" : "SECONDARY";
        }

        public static Forms.Screen GetSecondaryScreen()
        {
            return Forms.Screen.AllScreens
                .Where(s => !s.Primary)
                .OrderBy(s => s.Bounds.X)
                .ThenBy(s => s.Bounds.Y)
                .FirstOrDefault();
        }

        public static void PlaceOnScreen(Window window, Forms.Screen screen)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            if (screen == null) throw new ArgumentNullException(nameof(screen));

            var bounds = screen.Bounds;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = bounds.Left;
            window.Top = bounds.Top;
            window.Width = bounds.Width;
            window.Height = bounds.Height;
            // Borderless exact monitor bounds cover the taskbar as a true TV-wall surface.
            window.WindowState = WindowState.Normal;
        }

        public static string DescribeScreens()
        {
            return string.Join(" | ", Forms.Screen.AllScreens.Select((s, i) =>
                "نمایشگر " + (i + 1) + (s.Primary ? " (اصلی)" : "")
                + ": " + s.Bounds.Width + "×" + s.Bounds.Height
                + " @ " + s.Bounds.X + "," + s.Bounds.Y));
        }
    }
}
