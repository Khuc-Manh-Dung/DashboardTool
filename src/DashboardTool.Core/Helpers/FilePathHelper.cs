using System.IO;

namespace DashboardTool.Core.Helpers;

/// <summary>
/// Helpers for safe file output without overwriting existing files.
/// </summary>
public static class FilePathHelper
{
    /// <summary>
    /// Returns a unique file path by appending _1, _2, ... if the target path already exists.
    /// </summary>
    public static string GetUniqueFilePath(string desiredPath)
    {
        if (string.IsNullOrWhiteSpace(desiredPath))
        {
            throw new ArgumentException("File path cannot be empty.", nameof(desiredPath));
        }

        if (!File.Exists(desiredPath))
        {
            return desiredPath;
        }

        var directory = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(desiredPath);
        var extension = Path.GetExtension(desiredPath);

        var counter = 1;
        while (true)
        {
            var candidate = Path.Combine(directory, $"{fileNameWithoutExtension}_{counter}{extension}");
            if (!File.Exists(candidate))
            {
                return candidate;
            }
            counter++;
        }
    }
}
