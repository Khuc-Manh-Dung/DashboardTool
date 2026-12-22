using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace DashboardTool.Core.Helpers;

/// <summary>
/// Manages a single persistent elevated HardwareHelper process over a Named Pipe
/// so UAC is prompted at most once per app session.
/// </summary>
public static class HardwareHelperClient
{
    private static readonly SemaphoreSlim SyncLock = new(1, 1);
    private static readonly string PipeName = $"DashboardTool.HardwareHelper.{Environment.ProcessId}";
    private static Process? _helperProcess;
    private static bool _userDeclinedUac;
    private static bool _helperStartupFailed;

    public static async Task<string?> SendRequestAsync(object payload, CancellationToken cancellationToken = default)
    {
        var helperPath = AdminHelper.ResolveHardwareHelperPath();
        if (helperPath is null)
        {
            return null;
        }

        await SyncLock.WaitAsync(cancellationToken);
        try
        {
            if (_userDeclinedUac || _helperStartupFailed)
            {
                return null;
            }

            if (_helperProcess is null || _helperProcess.HasExited)
            {
                try
                {
                    _helperProcess = Process.Start(new ProcessStartInfo
                    {
                        FileName = helperPath,
                        Arguments = $"--serve \"{PipeName}\" {Environment.ProcessId}",
                        UseShellExecute = true,
                        Verb = "runas",
                        WindowStyle = ProcessWindowStyle.Hidden
                    });
                }
                catch (Win32Exception)
                {
                    _userDeclinedUac = true;
                    return null;
                }

                if (_helperProcess is null)
                {
                    return null;
                }
            }

            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(10000);

            while (true)
            {
                if (_helperProcess.HasExited)
                {
                    // Prevent endless UAC prompt loops if the helper exits immediately on startup
                    _helperStartupFailed = true;
                    return null;
                }

                try
                {
                    await client.ConnectAsync(300, connectCts.Token);
                    break;
                }
                catch (TimeoutException) when (!connectCts.IsCancellationRequested)
                {
                    // Helper is still starting up; loop and check HasExited again
                }
            }

            using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, Encoding.UTF8, leaveOpen: true);

            var requestJson = JsonSerializer.Serialize(payload);
            await writer.WriteLineAsync(requestJson.AsMemory(), cancellationToken);
            return await reader.ReadLineAsync(cancellationToken);
        }
        catch
        {
            return null;
        }
        finally
        {
            SyncLock.Release();
        }
    }
}
