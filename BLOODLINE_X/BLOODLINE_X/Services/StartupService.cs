using Microsoft.Win32;

namespace BLOODLINE_X.Services;

public sealed class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValue = "ItzCyrus Macro";

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            return key?.GetValue(AppValue) is string;
        }
        catch { return false; }
    }

    public void SetEnabled(bool enabled, bool startMinimized = false)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (key is null) throw new InvalidOperationException("Windows startup settings could not be opened.");
        if (enabled)
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable)) throw new InvalidOperationException("Executable path is unavailable.");
            var args = startMinimized ? " --minimized" : "";
            key.SetValue(AppValue, $"\"{executable}\"{args}");
        }
        else key.DeleteValue(AppValue, false);
    }
}
