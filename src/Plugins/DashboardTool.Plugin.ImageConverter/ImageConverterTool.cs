using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.ImageConverter.Views;

namespace DashboardTool.Plugin.ImageConverter;

public sealed class ImageConverterTool : ITool
{
    public string Id => "image-converter";
    public string Name => "Image Converter";
    public string Category => "Images & Documents";
    public string Icon => "Image24";
    public string Description => "Batch convert JPG, PNG, WebP, HEIC to JPG/PNG/WebP; resize and adjust quality.";

    public FrameworkElement CreateView() => new ImageConverterView();
}
