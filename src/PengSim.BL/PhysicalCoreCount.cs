using System.Runtime.InteropServices;

namespace PengSim.BL;

internal static class PhysicalCoreCount
{
    internal static int Detect()
    {
        if (OperatingSystem.IsLinux())
        {
            return CountLinuxCores();
        }

        if (OperatingSystem.IsWindows())
        {
            return CountWindowsCores();
        }

        if (OperatingSystem.IsMacOS())
        {
            nuint length = sizeof(int);
            if (sysctlbyname("hw.physicalcpu", out var count, ref length, 0, 0) == 0)
            {
                return count;
            }
        }

        return 0;
    }

    private static int CountLinuxCores()
    {
        // Hardware threads on the same core report the same list of CPU IDs.
        try
        {
            var cores = new HashSet<string>();
            foreach (var cpu in Directory.EnumerateDirectories("/sys/devices/system/cpu", "cpu*"))
            {
                if (!int.TryParse(Path.GetFileName(cpu).AsSpan(3), out _))
                {
                    continue;
                }

                var siblings = Path.Combine(cpu, "topology", "core_cpus_list");
                if (File.Exists(siblings))
                {
                    var identifiers = File.ReadAllText(siblings).Trim();
                    if (identifiers.Length > 0)
                    {
                        cores.Add(identifiers);
                    }
                }
            }

            return cores.Count;
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static int CountWindowsCores()
    {
        const int processorCore = 0;
        const int insufficientBuffer = 122;
        var length = 0;
        GetLogicalProcessorInformationEx(processorCore, null, ref length);
        if (Marshal.GetLastPInvokeError() != insufficientBuffer || length <= 0)
        {
            return 0;
        }

        var records = new byte[length];
        if (!GetLogicalProcessorInformationEx(processorCore, records, ref length))
        {
            return 0;
        }

        // Each core record starts with two DWORDs: relationship and record size.
        var count = 0;
        for (var offset = 0; offset < length;)
        {
            offset += BitConverter.ToInt32(records, offset + sizeof(int));
            count++;
        }

        return count;
    }

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relationship, [Out] byte[]? buffer, ref int length);

    [DllImport("libSystem.B.dylib", ExactSpelling = true)]
    private static extern int sysctlbyname(string name, out int value, ref nuint length, nint newValue, nuint newLength);
}
