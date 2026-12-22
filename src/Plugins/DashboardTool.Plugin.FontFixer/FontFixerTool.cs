using System.Windows;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using DashboardTool.Plugin.FontFixer.Views;

namespace DashboardTool.Plugin.FontFixer;

public sealed class FontFixerTool : ITool
{
    public string Id => "vietnamese-font-fixer";
    public string Name => AppLanguageManager.T("Vietnamese Font Fixer", "Sửa lỗi font tiếng Việt");
    public string Category => AppLanguageManager.T("Images & Documents", "Hình ảnh & Tài liệu");
    public string Icon => "TextFont24";
    public string Description => AppLanguageManager.T(
        "Convert TCVN3 (ABC), VNI Windows, decomposed Unicode, and broken UTF-8 text or Office files to Unicode.",
        "Chuyển văn bản hoặc tệp Word/Excel từ TCVN3, VNI Windows, Unicode tổ hợp và lỗi UTF-8 sang Unicode chuẩn.");
    public int Order => 120;

    public FrameworkElement CreateView() => new FontFixerView();
}
