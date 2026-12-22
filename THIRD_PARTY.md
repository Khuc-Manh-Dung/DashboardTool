# Thư viện bên thứ ba & Giấy phép (Third-Party Licenses)

Dashboard Tool chạy hoàn toàn offline và sử dụng các thư viện mã nguồn mở sau:

## 1. Gói NuGet sử dụng trong ứng dụng & plugin

| Thư viện | Phiên bản | Giấy phép | Mục đích |
| --- | --- | --- | --- |
| **WPF-UI** (`lepoco/wpfui`) | `4.3.0` | MIT License | Giao diện Fluent Design (Sáng/Tối) cho WPF |
| **CommunityToolkit.Mvvm** | `8.4.2` | MIT License | Hỗ trợ mô hình MVVM (`ObservableObject`, `RelayCommand`) |
| **Microsoft.Extensions.DependencyInjection** | `10.0.0` | MIT License | Dependency Injection container |
| **System.Management** | `10.0.2` | MIT License | Truy vấn WMI đọc thông tin phần cứng & ổ đĩa Windows |
| **Magick.NET-Q8-AnyCPU** | `15.1.2` | Apache-2.0 License | Chuyển đổi, đổi kích thước và nén ảnh (JPG, PNG, WebP, HEIC) |
| **LibreHardwareMonitorLib** | `0.9.6` | Mozilla Public License 2.0 (MPL-2.0) | Đọc cảm biến nhiệt độ và thông số phần cứng |
| **QRCoder** | `1.9.0` | MIT License | Tạo mã QR offline (PNG/SVG, hỗ trợ UTF-8) |
| **PdfPig** | `0.1.16` | Apache-2.0 License | Trích xuất văn bản từ PDF offline |
| **DocumentFormat.OpenXml** | `3.5.1` | MIT License | Tạo tệp Word (`.docx`) offline không cần Office |

## 2. Gói NuGet chỉ dùng cho Unit Test (không đóng gói kèm bản phát hành)

| Thư viện | Phiên bản | Giấy phép |
| --- | --- | --- |
| **xUnit** | `2.9.3` | Apache-2.0 License |
| **xunit.runner.visualstudio** | `3.0.2` | Apache-2.0 License |
| **Microsoft.NET.Test.Sdk** | `17.13.0` | MIT License |

## 3. Công cụ / Driver ngoài tùy chọn (không tự ý cài đặt)

- **smartmontools (`smartctl.exe`)**: Giấy phép **GPL-2.0-or-later**. Nếu bạn đặt bản portable `smartctl.exe` vào thư mục `Plugins/DashboardTool.Plugin.DiskHealth/tools/` khi phân phối, cần tuân thủ điều khoản GPLv2+ của smartmontools.
- **PawnIO**: Driver đọc cảm biến phần cứng cho `LibreHardwareMonitorLib` (người dùng tự cài đặt khi cần đọc nhiệt độ CPU/Mainboard ở quyền Admin).
- **Microsoft Word (COM)**: Dùng tự động hóa Word cài sẵn trên máy Windows nếu có; không đóng gói kèm bộ cài.

## 4. Bảng mã chuyển đổi tiếng Việt (plugin Sửa lỗi font tiếng Việt)

- **TCVN3 (ABC / TCVN 5712:1993 VN3)**: Tiêu chuẩn quốc gia TCVN 5712:1993, đối chiếu bảng ánh xạ công khai của **VietUnicode** (`https://vietunicode.sourceforge.net/`) và **UniKey** (Phạm Kim Long). Lưu ý giới hạn chuẩn: TCVN3 mã hóa 67 chữ thường và 7 chữ hoa đặc biệt (`Ă Â Ê Ô Ơ Ư Đ`); chữ hoa có dấu thanh phụ thuộc font `.VnXXXH`.
- **VNI Windows**: Bảng mã VNI Software Co., đối chiếu từ **VietUnicode** và **UniKey** (đủ 134 ký tự hoa/thường).
- **Unicode tổ hợp (NFD → NFC)**: Theo tiêu chuẩn **Unicode Standard Annex #15 (UAX #15)**, giấy phép **Unicode License v3**, thực hiện qua API `string.Normalize(NormalizationForm.FormC)` của .NET.
- **UTF-8 đọc nhầm Windows-1252 (CP1252)**: Sử dụng `System.Text.CodePagesEncodingProvider` tích hợp sẵn của .NET (MIT License).
