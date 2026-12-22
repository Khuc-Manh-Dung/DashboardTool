using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;

namespace DashboardTool.Core.Helpers;

/// <summary>
/// Helpers for checking Windows Administrator privileges and elevating the current process.
/// </summary>
public static class AdminHelper
{
    public static string? ResolveHardwareHelperPath()
    {
        var sameDirCandidate = Path.Combine(AppContext.BaseDirectory, "DashboardTool.HardwareHelper.exe");
        if (File.Exists(sameDirCandidate))
        {
            return sameDirCandidate;
        }

        var subDirCandidate = Path.Combine(AppContext.BaseDirectory, "HardwareHelper", "DashboardTool.HardwareHelper.exe");
        return File.Exists(subDirCandidate) ? subDirCandidate : null;
    }
    public static bool IsRunAsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static bool TryRestartAsAdmin(string? arguments = null)
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = true,
                Verb = "runas"
            };

            Process.Start(startInfo);
            return true;
        }
        catch (Win32Exception)
        {
            // User declined the UAC prompt or elevation failed.
            return false;
        }
    }
}
