using System;
using System.Runtime.InteropServices;

namespace DiceRoll.Rendering
{
    /// <summary>Включает обработку ANSI-последовательностей в консоли Windows; на остальных системах она есть всегда.</summary>
    internal static class VirtualTerminal
    {
        private const int StdOutputHandle = -11;
        private const uint EnableVirtualTerminalProcessing = 0x0004;

        public static bool TryEnable()
        {
            if (!OperatingSystem.IsWindows())
                return true;

            IntPtr handle = GetStdHandle(StdOutputHandle);

            return GetConsoleMode(handle, out uint mode) &&
                   SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleMode(IntPtr handle, uint mode);
    }
}
