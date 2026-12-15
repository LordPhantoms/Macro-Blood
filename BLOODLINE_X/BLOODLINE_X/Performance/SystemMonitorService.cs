using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace BLOODLINE_X.Performance;

public sealed record SystemMonitorSnapshot(double CpuPercent, double RamPercent, ulong TotalRamBytes, ulong AvailableRamBytes, string CpuName, int LogicalProcessors, string WindowsVersion);
public sealed record ProcessUsage(string Name, int ProcessId, long WorkingSetBytes);

public sealed class SystemMonitorService
{
    private ulong _lastIdle;
    private ulong _lastKernel;
    private ulong _lastUser;
    private bool _hasSample;

    public SystemMonitorSnapshot GetSnapshot()
    {
        var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref memory)) throw new InvalidOperationException("Windows memory status could not be read.");

        var cpu = 0d;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var idleNow = ToUInt64(idle);
            var kernelNow = ToUInt64(kernel);
            var userNow = ToUInt64(user);
            if (_hasSample)
            {
                var idleDelta = idleNow - _lastIdle;
                var totalDelta = (kernelNow - _lastKernel) + (userNow - _lastUser);
                if (totalDelta > 0) cpu = Math.Clamp(100d * (1d - (double)idleDelta / totalDelta), 0, 100);
            }
            _lastIdle = idleNow; _lastKernel = kernelNow; _lastUser = userNow; _hasSample = true;
        }

        var used = memory.TotalPhysical - memory.AvailablePhysical;
        var ramPercent = memory.TotalPhysical == 0 ? 0 : (double)used / memory.TotalPhysical * 100;
        return new SystemMonitorSnapshot(cpu, ramPercent, memory.TotalPhysical, memory.AvailablePhysical,
            GetCpuName(), Environment.ProcessorCount, Environment.OSVersion.VersionString);
    }

    public IReadOnlyList<ProcessUsage> GetTopProcesses(int count = 6)
    {
        var list = new List<ProcessUsage>();
        foreach (var process in Process.GetProcesses())
        {
            try { list.Add(new ProcessUsage(process.ProcessName, process.Id, process.WorkingSet64)); }
            catch (Exception) { }
            finally { process.Dispose(); }
        }
        return list.OrderByDescending(x => x.WorkingSetBytes).Take(Math.Clamp(count, 1, 20)).ToArray();
    }

    public string GetGpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (key is null) return "Not available";
            foreach (var name in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(name);
                var desc = sub?.GetValue("DriverDesc") as string;
                if (!string.IsNullOrWhiteSpace(desc)) return desc;
            }
        }
        catch { }
        return "Not available";
    }


    public string GetGamingModeStatus()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar", false);
            if (key is null) return "Not exposed by this Windows build";
            var value = key.GetValue("AutoGameModeEnabled") ?? key.GetValue("AllowAutoGameMode");
            if (value is int intValue) return intValue != 0 ? "Enabled (registry setting)" : "Disabled (registry setting)";
            if (value is long longValue) return longValue != 0 ? "Enabled (registry setting)" : "Disabled (registry setting)";
        }
        catch { }
        return "Status unavailable — review Windows Settings";
    }

    private static string GetCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return key?.GetValue("ProcessorNameString") as string ?? "Processor information unavailable";
        }
        catch { return "Processor information unavailable"; }
    }

    private static ulong ToUInt64(System.Runtime.InteropServices.ComTypes.FILETIME value) =>
        ((ulong)(uint)value.dwHighDateTime << 32) | (uint)value.dwLowDateTime;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out System.Runtime.InteropServices.ComTypes.FILETIME idleTime,
        out System.Runtime.InteropServices.ComTypes.FILETIME kernelTime, out System.Runtime.InteropServices.ComTypes.FILETIME userTime);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
