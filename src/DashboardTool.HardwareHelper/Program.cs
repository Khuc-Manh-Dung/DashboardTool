using System.Diagnostics;
using System.IO.Pipes;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

namespace DashboardTool.HardwareHelper;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "--serve")
        {
            var pipeName = args[1];
            var parentPid = int.TryParse(args[2], out var pid) ? pid : -1;
            RunPipeServer(pipeName, parentPid);
            return 0;
        }

        if (args.Length >= 2 && args[0] == "--system-info")
        {
            File.WriteAllText(args[1], CollectSystemInfoJson());
            return 0;
        }

        if (args.Length >= 3 && args[0] == "--smartctl")
        {
            File.WriteAllText(args[2], CollectSmartctlJson(args[1]));
            return 0;
        }

        return 1;
    }

    private static void RunPipeServer(string pipeName, int parentPid)
    {
        if (parentPid > 0)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    using var parent = Process.GetProcessById(parentPid);
                    parent.WaitForExit();
                }
                catch
                {
                    // Parent already exited
                }
                Environment.Exit(0);
            });
        }

        // Allow non-elevated DashboardTool.App user to connect to this elevated pipe
        var pipeSecurity = new PipeSecurity();
        var authSid = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
        pipeSecurity.AddAccessRule(new PipeAccessRule(authSid, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        var adminSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        pipeSecurity.AddAccessRule(new PipeAccessRule(adminSid, PipeAccessRights.FullControl, AccessControlType.Allow));

        while (true)
        {
            try
            {
                using var server = NamedPipeServerStreamAcl.Create(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.None,
                    0,
                    0,
                    pipeSecurity);

                server.WaitForConnection();

                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                var requestLine = reader.ReadLine();
                if (!string.IsNullOrWhiteSpace(requestLine))
                {
                    var response = HandleRequest(requestLine);
                    writer.WriteLine(response);
                }
            }
            catch
            {
                // Keep serving next connection
            }
        }
    }

    private static string HandleRequest(string requestJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(requestJson);
            var cmd = doc.RootElement.TryGetProperty("command", out var c) ? c.GetString() : null;

            if (cmd == "system-info")
            {
                return CollectSystemInfoJson();
            }

            if (cmd == "smartctl")
            {
                var smartctlPath = doc.RootElement.TryGetProperty("smartctlPath", out var p) ? p.GetString() : null;
                return string.IsNullOrWhiteSpace(smartctlPath) ? "[]" : CollectSmartctlJson(smartctlPath);
            }
        }
        catch
        {
            // Ignore malformed request
        }

        return "[]";
    }

    private static string CollectSystemInfoJson()
    {
        var sensors = new List<SensorDto>();
        var computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
            IsMemoryEnabled = true,
            IsStorageEnabled = true
        };

        try
        {
            computer.Open();
            computer.Accept(new UpdateVisitor());

            foreach (var hw in computer.Hardware)
            {
                Collect(hw, sensors);
                foreach (var sub in hw.SubHardware)
                {
                    Collect(sub, sensors);
                }
            }
        }
        finally
        {
            computer.Close();
        }

        if (!sensors.Any(s => s.HardwareType.Equals("Cpu", StringComparison.OrdinalIgnoreCase)))
        {
            var acpiTemp = ReadCpuTempFromAcpiWmi();
            if (acpiTemp.HasValue)
            {
                sensors.Add(new SensorDto("Cpu", "ACPI Thermal Zone", "CPU / System", acpiTemp.Value));
            }
        }

        return JsonSerializer.Serialize(sensors);
    }

    private static void Collect(IHardware hardware, List<SensorDto> sensors)
    {
        foreach (var s in hardware.Sensors)
        {
            if (s.SensorType != SensorType.Temperature || !s.Value.HasValue)
            {
                continue;
            }

            var val = s.Value.Value;
            if (float.IsNaN(val) || val <= 0f || val > 150f)
            {
                continue;
            }

            sensors.Add(new SensorDto(
                hardware.HardwareType.ToString(),
                hardware.Name,
                s.Name,
                val));
        }
    }

    private static float? ReadCpuTempFromAcpiWmi()
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\WMI");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(
                scope,
                new ObjectQuery("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"));

            foreach (ManagementObject obj in searcher.Get())
            {
                if (obj["CurrentTemperature"] is null) continue;
                var tenthsKelvin = Convert.ToDouble(obj["CurrentTemperature"]);
                var celsius = (float)((tenthsKelvin / 10.0) - 273.15);
                if (celsius > 0f && celsius < 150f) return celsius;
            }
        }
        catch { }

        return null;
    }

    private static string CollectSmartctlJson(string smartctlPath)
    {
        if (!File.Exists(smartctlPath))
        {
            return "[]";
        }

        var scanJson = RunProcess(smartctlPath, "--scan --json");
        var results = new List<SmartctlDeviceResult>();

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(scanJson) ? "{}" : scanJson);
        if (doc.RootElement.TryGetProperty("devices", out var devices) &&
            devices.ValueKind == JsonValueKind.Array)
        {
            foreach (var dev in devices.EnumerateArray())
            {
                var name = dev.TryGetProperty("name", out var n) ? n.GetString() : null;
                var type = dev.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var args = string.IsNullOrWhiteSpace(type)
                    ? $"-a --json \"{name}\""
                    : $"-a -d {type} --json \"{name}\"";

                var rawJson = RunProcess(smartctlPath, args);
                if (!string.IsNullOrWhiteSpace(rawJson))
                {
                    results.Add(new SmartctlDeviceResult(name, rawJson));
                }
            }
        }

        return JsonSerializer.Serialize(results);
    }

    private static string RunProcess(string fileName, string arguments)
    {
        using var p = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };
        p.Start();
        var stdout = p.StandardOutput.ReadToEnd();
        p.WaitForExit(10000);
        return stdout;
    }

    private sealed record SensorDto(string HardwareType, string HardwareName, string SensorName, float Value);
    private sealed record SmartctlDeviceResult(string DeviceName, string RawJson);

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);
        public void VisitHardware(IHardware hardware)
        {
            hardware.Update();
            foreach (var sub in hardware.SubHardware)
            {
                sub.Accept(this);
            }
        }
        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }
}
