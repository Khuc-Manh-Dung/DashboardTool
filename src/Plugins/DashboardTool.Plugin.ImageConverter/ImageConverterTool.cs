using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Plugin.ImageConverter.Views;

namespace DashboardTool.Plugin.ImageConverter;

public sealed class ImageConverterTool : ITool
{
    public string Id => "image-converter";
    public string Name => "Chuyển đổi ảnh";
    public string Category => "Hình ảnh & Tài liệu";
    public string Icon => "Image24";
    public string Description => "Chuyển đổi hàng loạt JPG, PNG, WebP, HEIC sang JPG/PNG/WebP; đổi kích thước và chỉnh chất lượng.";

    public FrameworkElement CreateView() => new ImageConverterView();
}
