# Dashboard Tool

**Dashboard Tool** là bộ công cụ tiện ích hằng ngày dành cho Windows 10/11 (64-bit), thiết kế theo phong cách **Liquid Glass × Windows Fluent** (hỗ trợ chế độ Sáng/Tối, song ngữ Tiếng Việt / Tiếng Anh và tự chuyển nền đặc khi Windows tắt hiệu ứng trong suốt), chạy hoàn toàn **offline** trên máy cá nhân.

![Trang chủ Dashboard Tool](docs/screenshots/home.jpg?v=3)

## Tải về & Cài đặt

- **Tải bộ cài đặt trực tiếp (Windows 10/11 64-bit)**: [DashboardTool-Setup-win-x64-1.0.0.exe](https://github.com/Khuc-Manh-Dung/DashboardTool/releases/latest/download/DashboardTool-Setup-win-x64-1.0.0.exe)
- **Xem tất cả phiên bản**: [GitHub Releases](https://github.com/Khuc-Manh-Dung/DashboardTool/releases/latest)

## Các công cụ hiện có

### 1. Thông tin máy
- Xem nhanh thông tin phần cứng: **CPU, Mainboard, BIOS, RAM** (chi tiết từng khe cắm), **GPU** và **cảm biến nhiệt độ cập nhật trực tiếp mỗi giây**.
- Bộ cài đã đóng gói sẵn driver **PawnIO** giúp đọc cảm biến nhiệt độ đầy đủ hơn.
- Hỗ trợ làm mới thủ công và xuất báo cáo cấu hình ra tệp `.txt` (tự động gắn tên máy, không ghi đè tệp cũ).

![Thông tin máy](docs/screenshots/system-info.jpg?v=4)

### 2. Sức khỏe ổ đĩa
- Kiểm tra tình trạng sức khỏe ổ cứng/SSD (`PASSED`/`FAILED`, % tuổi thọ còn lại), **nhiệt độ cập nhật liên tục**, **số giờ chạy**, **số lần bật**, **tổng dung lượng đọc/ghi**.
- Hiển thị bảng thông số **SMART** chi tiết và cảnh báo khi có dấu hiệu bất thường.

![Sức khỏe ổ đĩa](docs/screenshots/disk-health.jpg?v=4)

### 3. Chuyển đổi ảnh
- Chuyển đổi hàng loạt ảnh **JPG, PNG, WebP, HEIC** sang **PNG, JPG, WebP** (mặc định xuất **PNG** về thư mục **Downloads**).
- Hỗ trợ kéo thả tệp/thư mục, chọn định dạng riêng cho từng ảnh hoặc **Chuyển đổi tất cả**, mở nhanh ảnh/thư mục xuất, xóa từng dòng và thanh tiến trình kèm nút hủy.
- Tự động đổi tên khi trùng, không ghi đè ảnh gốc.

![Chuyển đổi ảnh](docs/screenshots/image-converter.jpg?v=3)

### 4. PDF to Word
- Chuyển đổi tệp **PDF** sang **Word (`.docx`)** hoàn toàn offline (hỗ trợ cả PDF dạng ảnh scan nhờ **OCR Tiếng Việt**).
- Lưu danh sách các tệp đã chuyển đổi kèm nút mở nhanh tệp và thư mục chứa tệp.

![PDF to Word](docs/screenshots/pdf-to-word.jpg?v=3)

### 5. Tạo mã QR
- Tạo mã QR offline cho **Văn bản / Link**, **Wi-Fi**, **Danh thiếp (vCard)** và **VietQR chuyển khoản** (chuẩn EMVCo/NAPAS).
- Hỗ trợ tiếng Việt có dấu (UTF-8), 4 kiểu dáng mã QR (*Vuông cổ điển, Chấm tròn, Hình thoi, Nối liền mềm mại*), chèn ảnh/logo ở giữa và xem trước trực tiếp.
- Lưu ảnh **PNG / SVG** hoặc copy trực tiếp vào Clipboard.

![Tạo mã QR](docs/screenshots/qr-generator.jpg?v=3)

### 6. Sửa lỗi font tiếng Việt
- Chuyển đổi văn bản và tệp **Word / Excel (`.docx`, `.xlsx`, `.doc`, `.xls`)** từ **TCVN3 (ABC), VNI Windows, Unicode tổ hợp (NFD)** và lỗi **UTF-8 / Windows-1252** sang **Unicode dựng sẵn (NFC)**.
- Tự động gợi ý bảng mã nguồn, tùy chọn chuyển chữ HOA cho font `.VnXXXH`, cảnh báo ký tự đã mất (`?`), không ghi đè tệp gốc.
- Hỗ trợ thao tác nhanh với Clipboard: *Dán từ clipboard, Chuyển đổi, Sao chép kết quả, Xóa*.

![Sửa lỗi font tiếng Việt](docs/screenshots/font-fixer.jpg?v=3)

### 7. Cài đặt
- Chuyển đổi giao diện **Sáng / Tối** và ngôn ngữ hiển thị **Tiếng Việt / English**.

![Cài đặt](docs/screenshots/settings.jpg?v=3)
