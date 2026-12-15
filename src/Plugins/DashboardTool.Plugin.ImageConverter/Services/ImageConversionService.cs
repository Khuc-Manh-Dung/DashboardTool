using System.IO;
using DashboardTool.Core.Helpers;
using DashboardTool.Plugin.ImageConverter.Models;
using ImageMagick;

namespace DashboardTool.Plugin.ImageConverter.Services;

/// <summary>
/// Handles single and batch image conversion using Magick.NET without overwriting existing files.
/// </summary>
public sealed class ImageConversionService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".heic", ".heif"
    };

    public static bool IsSupportedInputFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        var ext = Path.GetExtension(filePath);
        return SupportedExtensions.Contains(ext);
    }

    public static IEnumerable<string> ExpandPaths(IEnumerable<string> droppedPaths)
    {
        foreach (var path in droppedPaths)
        {
            if (File.Exists(path) && IsSupportedInputFile(path))
            {
                yield return Path.GetFullPath(path);
            }
            else if (Directory.Exists(path))
            {
                foreach (var file in Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories))
                {
                    if (IsSupportedInputFile(file))
                    {
                        yield return Path.GetFullPath(file);
                    }
                }
            }
        }
    }

    public string ConvertSingleFile(string inputPath, ImageConversionOptions options)
    {
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp ảnh nguồn.", inputPath);
        }

        var targetDirectory = string.IsNullOrWhiteSpace(options.OutputDirectory)
            ? (Path.GetDirectoryName(inputPath) ?? Environment.CurrentDirectory)
            : options.OutputDirectory;

        Directory.CreateDirectory(targetDirectory);

        var baseName = Path.GetFileNameWithoutExtension(inputPath);
        var targetExtension = options.OutputFormat switch
        {
            TargetImageFormat.Jpg => ".jpg",
            TargetImageFormat.Png => ".png",
            TargetImageFormat.Webp => ".webp",
            _ => ".jpg"
        };

        var desiredOutputPath = Path.Combine(targetDirectory, baseName + targetExtension);
        var uniqueOutputPath = FilePathHelper.GetUniqueFilePath(desiredOutputPath);

        using var image = new MagickImage(inputPath);

        ApplyResizeIfNeeded(image, options);

        image.Format = options.OutputFormat switch
        {
            TargetImageFormat.Jpg => MagickFormat.Jpeg,
            TargetImageFormat.Png => MagickFormat.Png,
            TargetImageFormat.Webp => MagickFormat.WebP,
            _ => MagickFormat.Jpeg
        };

        image.Quality = (uint)Math.Clamp(options.Quality, 1, 100);
        image.Write(uniqueOutputPath);

        return uniqueOutputPath;
    }

    public async Task ConvertBatchAsync(
        IReadOnlyList<string> inputPaths,
        ImageConversionOptions options,
        IProgress<BatchProgressReport>? progress,
        CancellationToken cancellationToken)
    {
        var total = inputPaths.Count;
        var completed = 0;

        foreach (var inputPath in inputPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            progress?.Report(new BatchProgressReport(
                completed,
                total,
                inputPath,
                "Đang xử lý...",
                null));

            try
            {
                var outputPath = await Task.Run(
                    () => ConvertSingleFile(inputPath, options),
                    cancellationToken);

                completed++;
                progress?.Report(new BatchProgressReport(
                    completed,
                    total,
                    inputPath,
                    "Hoàn thành",
                    outputPath));
            }
            catch (OperationCanceledException)
            {
                progress?.Report(new BatchProgressReport(
                    completed,
                    total,
                    inputPath,
                    "Đã hủy",
                    null));
                throw;
            }
            catch (Exception ex)
            {
                completed++;
                progress?.Report(new BatchProgressReport(
                    completed,
                    total,
                    inputPath,
                    $"Lỗi: {ex.Message}",
                    null));
            }
        }
    }

    private static void ApplyResizeIfNeeded(MagickImage image, ImageConversionOptions options)
    {
        if (options.ResizeMode == ImageResizeMode.None)
        {
            return;
        }

        var width = options.TargetWidth ?? 0;
        var height = options.TargetHeight ?? 0;
        if (width == 0 && height == 0)
        {
            return;
        }

        var geometry = options.ResizeMode == ImageResizeMode.Exact
            ? new MagickGeometry(width > 0 ? width : image.Width, height > 0 ? height : image.Height)
            {
                IgnoreAspectRatio = true
            }
            : new MagickGeometry(width, height)
            {
                IgnoreAspectRatio = false
            };

        image.Resize(geometry);
    }
}
