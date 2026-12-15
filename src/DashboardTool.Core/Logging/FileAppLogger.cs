using System.IO;
using System.Text;
using DashboardTool.Core.Interfaces;

namespace DashboardTool.Core.Logging;

/// <summary>
/// Thread-safe file logger that writes daily log files locally and retains recent entries in memory.
/// </summary>
public sealed class FileAppLogger : IAppLogger
{
    private readonly object _syncLock = new();
    private readonly List<string> _recentEntries = [];
    private const int MaxInMemoryEntries = 500;

    public string LogFilePath { get; }

    public FileAppLogger(string? logDirectory = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(logDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DashboardTool",
                "logs")
            : logDirectory;

        Directory.CreateDirectory(baseDir);
        LogFilePath = Path.Combine(baseDir, $"app-{DateTime.Now:yyyyMMdd}.log");
    }

    public void Info(string message) => WriteEntry("INFO", message, null);

    public void Warn(string message) => WriteEntry("WARN", message, null);

    public void Error(string message, Exception? ex = null) => WriteEntry("ERROR", message, ex);

    public IReadOnlyList<string> GetRecentEntries(int maxCount = 200)
    {
        lock (_syncLock)
        {
            if (maxCount <= 0 || _recentEntries.Count == 0)
            {
                return [];
            }

            var skip = Math.Max(0, _recentEntries.Count - maxCount);
            return _recentEntries.Skip(skip).ToList();
        }
    }

    private void WriteEntry(string level, string message, Exception? ex)
    {
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        var line = ex is null
            ? $"[{timestamp}] [{level}] {message}"
            : $"[{timestamp}] [{level}] {message}{Environment.NewLine}{ex}";

        lock (_syncLock)
        {
            _recentEntries.Add(line);
            if (_recentEntries.Count > MaxInMemoryEntries)
            {
                _recentEntries.RemoveAt(0);
            }

            try
            {
                File.AppendAllText(LogFilePath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Avoid crashing the application if the log file is temporarily locked.
            }
        }
    }
}
