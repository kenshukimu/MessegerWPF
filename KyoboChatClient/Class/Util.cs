using System.Runtime.InteropServices;
using System.Windows;
namespace KyoboChatClient.Class
{
    public static class Util
    {
        [DllImport("user32.dll")]
        public static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        [StructLayout(LayoutKind.Sequential)]
        public struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        public const uint FLASHW_STOP = 0;
        public const uint FLASHW_CAPTION = 0x00000001;
        public const uint FLASHW_TRAY = 0x00000002;
        public const uint FLASHW_ALL = FLASHW_CAPTION | FLASHW_TRAY;
        public const uint FLASHW_TIMER = 0x00000004;
        public const uint FLASHW_TIMERNOFG = 0x0000000C;

        public static void Flash(Window window, uint count = 5)
        {
            var h = new System.Windows.Interop.WindowInteropHelper(window);
            var info = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)),
                hwnd = h.Handle,
                dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG,
                uCount = count,
                dwTimeout = 0
            };
            FlashWindowEx(ref info);
        }
    }
}
