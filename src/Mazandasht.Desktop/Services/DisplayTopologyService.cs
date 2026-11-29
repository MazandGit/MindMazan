using System;
using System.Linq;
using System.Windows;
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

        public static Forms.Screen GetSecondaryScreen()
        {
            return Forms.Screen.AllScreens
                .Where(s => !s.Primary)
                .OrderBy(s => s.Bounds.X)
                .ThenBy(s => s.Bounds.Y)
                .FirstOrDefault();
        }

        public static void PlaceOnScreen(Window window, Forms.Screen screen, bool maximize)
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
