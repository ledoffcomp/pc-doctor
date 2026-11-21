using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LedovCompDoctor.App.Helpers
{
    public static class WindowAppearanceHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyLightOrangeThemeChrome(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;

                // Light mode chrome to match White & Orange UI
                int useDark = 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));

                // Pure white title bar (#FFFFFF -> COLORREF 0x00FFFFFF)
                int captionColor = 0x00FFFFFF;
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

                // Charcoal title text (#18181B -> COLORREF 0x001B1818)
                int textColor = 0x001B1818;
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref textColor, sizeof(int));

                // Rounded corners on Windows 11
                int cornerPref = 2;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }
            catch
            {
                // Graceful fallback on Windows 10
            }
        }
    }
}
