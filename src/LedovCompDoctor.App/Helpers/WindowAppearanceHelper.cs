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

        public static void ApplyDarkTelemetryChrome(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;

                // Strict Dark mode chrome to match Field Diagnostic Utility (#0F1319)
                int useDark = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));

                // Obsidian title bar (#0A0E14 -> COLORREF 0x00140E0A)
                int captionColor = 0x00140E0A;
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

                // Cyan / Bright Slate title text (#DFE2EB -> COLORREF 0x00EBE2DF)
                int textColor = 0x00EBE2DF;
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref textColor, sizeof(int));

                // Rounded corners on Windows 11 (2 = DWMWCP_ROUND)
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
