using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.ImageConverter.Views;

namespace DashboardTool.Plugin.ImageConverter;

public sealed class ImageConverterTool : ITool
{
    public string Id => "image-converter";
    public string Name => AppLanguageManager.T("Image Converter", "Chuyển đổi ảnh");
    public string Category => AppLanguageManager.T("Images & Documents", "Hình ảnh & Tài liệu");
    public string Icon => "Image24";
    public string Description => AppLanguageManager.T(
        "Convert images to JPG, PNG, or WebP.",
        "Chuyển đổi ảnh sang định dạng JPG, PNG hoặc WebP.");

    public FrameworkElement CreateView() => new ImageConverterView();
}
