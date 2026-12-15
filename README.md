# Dashboard Tool

**Dashboard Tool** là ứng dụng Windows (.NET 10, WPF, Fluent UI) tập hợp các công cụ tiện ích dùng hằng ngày, chạy offline trên máy cá nhân và hỗ trợ nạp plugin động từ thư mục `Plugins/`.

## Tính năng hiện có

1. **Chuyển đổi ảnh** (`DashboardTool.Plugin.ImageConverter`): chuyển đổi hàng loạt JPG, PNG, WebP, HEIC sang JPG/PNG/WebP; đổi kích thước, chỉnh chất lượng, kéo thả, thanh tiến trình, nút hủy, không ghi đè file gốc.
2. **Thông tin máy** (`DashboardTool.Plugin.SystemInfo`): hiển thị CPU, Mainboard, BIOS, RAM, GPU, cảm biến nhiệt độ (WMI + `LibreHardwareMonitorLib`); xuất báo cáo `.txt`.
3. **Sức khỏe ổ đĩa** (`DashboardTool.Plugin.DiskHealth`): đọc tình trạng, nhiệt độ, số giờ chạy, bảng SMART và cảnh báo qua `smartctl --json` (hỗ trợ đặt `smartctl.exe` trong `tools/` hoặc fallback sang Windows Storage WMI).
4. **PDF to Word** (`DashboardTool.Plugin.PdfTools`): chuyển PDF sang Word (`.docx`) qua Microsoft Word (COM) hoặc offline bằng `PdfPig + OpenXml` khi không có Word.
5. **Tạo mã QR** (`DashboardTool.Plugin.QrGenerator`): tạo mã QR offline (Văn bản/Link, Wi-Fi, vCard, VietQR chuẩn EMVCo/NAPAS), chèn logo, xuất PNG/SVG và tạo hàng loạt từ CSV.

---

## Yêu cầu môi trường phát triển

- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (`10.0.x`)
- (Tùy chọn đóng gói bộ cài) [Inno Setup 6](https://jrsoftware.org/isinfo.php)

---

## Cách Build, Chạy thử & Unit Test

Mở PowerShell tại thư mục gốc `d:\DashboardTool`:

```powershell
# Build toàn bộ solution (tự động chép các plugin vào thư mục Plugins/ của App)
dotnet build DashboardTool.slnx

# Chạy toàn bộ unit test
dotnet test DashboardTool.slnx --no-build

# Chạy ứng dụng
dotnet run --project src/DashboardTool.App/DashboardTool.App.csproj
```

---

## Cách Publish (self-contained win-x64) & Tạo bộ cài Inno Setup

1. Chạy script publish (tự động build `Release`, publish `self-contained win-x64` không trimming, và chép toàn bộ plugin vào `artifacts/publish/win-x64/Plugins/`):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish-win-x64.ps1
```

2. Sau khi publish xong, mở file [installer/DashboardTool.iss](installer/DashboardTool.iss) bằng **Inno Setup Compiler** (hoặc chạy `iscc.exe installer\DashboardTool.iss`) để tạo bộ cài tại `artifacts/installer/`.

---

## Cách thêm một Tool (Plugin) mới

Ứng dụng tự động quét thư mục `Plugins/` khi khởi động. **Bạn KHÔNG cần sửa bất kỳ dòng code nào của `DashboardTool.App`.**

### Bước 1: Tạo project mới trong `src/Plugins/`
Tạo thư mục `src/Plugins/DashboardTool.Plugin.MyTool/` và file `.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <UseWPF>true</UseWPF>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\DashboardTool.Core\DashboardTool.Core.csproj">
      <Private>false</Private>
      <ExcludeAssets>runtime</ExcludeAssets>
    </ProjectReference>
  </ItemGroup>

  <!-- Tùy chọn nếu dùng WPF-UI / CommunityToolkit.Mvvm (dùng bản có sẵn của App) -->
  <ItemGroup>
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="WPF-UI" Version="4.3.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>
</Project>
```

### Bước 2: Cài đặt interface `ITool`

```csharp
using System.Windows;
using DashboardTool.Core.Interfaces;

namespace DashboardTool.Plugin.MyTool;

public sealed class MyTool : ITool
{
    public string Id => "my-tool";
    public string Name => "Tên công cụ (tiếng Việt)";
    public string Category => "Tiện ích";
    public string Icon => "Wrench24"; // Tên enum trong Wpf.Ui.Controls.SymbolRegular
    public string Description => "Mô tả ngắn hiển thị trên giao diện.";

    public FrameworkElement CreateView() => new MyToolView();
}
```

### Bước 3: Build & Chạy
Thêm project vào solution (`dotnet sln DashboardTool.slnx add ...`) hoặc build trực tiếp project plugin. File [src/Plugins/Directory.Build.targets](src/Plugins/Directory.Build.targets) sẽ tự động chép DLL và các thư viện riêng của plugin vào `Plugins/DashboardTool.Plugin.MyTool/` của `DashboardTool.App`.

Nếu một plugin bị lỗi khi nạp hoặc khởi tạo, `DashboardTool.App` sẽ tự động ghi chi tiết vào log (`%LocalAppData%\DashboardTool\logs\`) và bỏ qua để ứng dụng vẫn chạy bình thường.
