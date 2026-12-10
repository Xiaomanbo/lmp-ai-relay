using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

internal static class StopLmp
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GenerateConsoleCtrlEvent(uint dwCtrlEvent, uint dwProcessGroupId);

    private static int Main(string[] args)
    {
        if (args.Length < 2) return 1;

        var pid = uint.Parse(args[0]);
        var resultFile = args[1];

        FreeConsole();

        if (!AttachConsole(pid))
        {
            File.WriteAllText(resultFile, "ATTACH_FAILED:" + Marshal.GetLastWin32Error());
            return 2;
        }

        SetConsoleCtrlHandler(IntPtr.Zero, true);
        var sent = GenerateConsoleCtrlEvent(0, 0);
        Thread.Sleep(4000);
        FreeConsole();

        File.WriteAllText(resultFile, "SENT:" + sent);
        return 0;
    }
}
