using System.Runtime.InteropServices;

namespace PengSim.UI.Rendering;

internal static class WindowsTerminalOutput
{
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int standardHandle);
    [DllImport("kernel32.dll")]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);
    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);

    internal static void Enable()
    {
        if (!OperatingSystem.IsWindows()) return;
        var output = GetStdHandle(-11);
        if (GetConsoleMode(output, out var mode)) SetConsoleMode(output, mode | 4u);
    }
}