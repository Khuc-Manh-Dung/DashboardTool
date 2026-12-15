using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Launcher
{
    [STAThread]
    private static void Main(string[] args)
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string[] candidates =
        {
            Path.Combine(baseDir, "artifacts", "publish", "win-x64", "DashboardTool.App.exe"),
            Path.Combine(baseDir, "src", "DashboardTool.App", "bin", "Release", "net10.0-windows", "DashboardTool.App.exe"),
            Path.Combine(baseDir, "src", "DashboardTool.App", "bin", "Debug", "net10.0-windows", "DashboardTool.App.exe")
        };

        string targetExe = null;
        foreach (string path in candidates)
        {
            if (File.Exists(path))
            {
                targetExe = path;
                break;
            }
        }

        if (targetExe == null)
        {
            MessageBox.Show(
                "Khong tim thay DashboardTool.App.exe. Hay chay dotnet build hoac scripts\\publish-win-x64.ps1 truoc.",
                "Dashboard Tool",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = targetExe,
            WorkingDirectory = Path.GetDirectoryName(targetExe),
            Arguments = string.Join(" ", args),
            UseShellExecute = true
        });
    }
}
