using Microsoft.Win32;

namespace BLOODLINE_X.Services;

public sealed record StartupEntry(string Name, string Command, string RegistryLocation);

public sealed class StartupEntriesService
{
    public IReadOnlyList<StartupEntry> ReadEntries()
    {
        var entries = new List<StartupEntry>();
        ReadKey(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "Current user", entries);
        ReadKey(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "All users", entries);
        return entries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static void ReadKey(RegistryKey root, string path, string scope, List<StartupEntry> output)
    {
        try
        {
            using var key = root.OpenSubKey(path, false);
            if (key is null) return;
            foreach (var name in key.GetValueNames())
            {
                var value = key.GetValue(name)?.ToString();
                if (!string.IsNullOrWhiteSpace(value)) output.Add(new StartupEntry(name, value, scope));
            }
        }
        catch { }
    }
}
