using System;
using System.Runtime.InteropServices;

namespace MaterialScreen
{
    /// <summary>Thin wrappers around the Win32 system-wide hotkey API.</summary>
    public static class GlobalHotkey
    {
        public const int WmHotkey = 0x0312;
        public const int ErrorHotkeyAlreadyRegistered = 1409;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        public static string GetRegistrationError(int win32Error)
        {
            return win32Error == ErrorHotkeyAlreadyRegistered
                ? "这个快捷键已经被别的程序占用了，换一个试试。"
                : "这个快捷键暂时注册不上，换一个试试。";
        }
    }
}
