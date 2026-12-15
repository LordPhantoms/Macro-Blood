using System.Diagnostics;

namespace BLOODLINE_X.Services;

public static class WindowsLauncher
{
    public static void OpenSettings(string uri)
    {
        try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (Exception ex) { throw new InvalidOperationException("Could not open the Windows Settings page: " + ex.Message, ex); }
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { throw new InvalidOperationException("Could not open the link: " + ex.Message, ex); }
    }
}
