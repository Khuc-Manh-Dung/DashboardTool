namespace DashboardTool.Core.Interfaces;

/// <summary>
/// Application-wide logger abstraction.
/// </summary>
public interface IAppLogger
{
    string LogFilePath { get; }

    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
    IReadOnlyList<string> GetRecentEntries(int maxCount = 200);
}
