# KeepOffline (C# .NET Framework 4.8 + WebView2)

Ứng dụng desktop Windows độc lập trình duyệt để sử dụng Google Keep online và tự động sao lưu cục bộ có mã hóa để xem ngoại tuyến (chế độ chỉ đọc).

## Mục tiêu & Luồng hoạt động

1. **Tách biệt hoàn toàn khỏi trình duyệt (Brave/Chrome):**
   - `WebView2` sử dụng `UserDataFolder` riêng tại `%LocalAppData%\KeepOffline\.webview_profile` (thư mục ẩn).
   - Xóa cookie/session trên Brave hoặc Chrome không làm mất phiên đăng nhập Google trong app.
2. **Online Mode:**
   - Mở `https://keep.google.com/` trong `WebView2`.
   - Khi tải xong trang, chạy script trích xuất danh sách ghi chú hiện có và lưu thành bản sao lưu cục bộ.
3. **Mã hóa dữ liệu cục bộ:**
   - Dữ liệu ghi chú được lưu vào `%LocalAppData%\KeepOffline\notes.enc.json`.
   - Mã hóa bằng **Windows DPAPI** (`ProtectedData.Protect` với `DataProtectionScope.CurrentUser`), chỉ tài khoản Windows hiện tại mới giải mã được.
4. **Offline Mode (Chỉ đọc):**
   - Khi không có kết nối mạng hoặc tải trang Keep thất bại, ứng dụng tự động chuyển sang giao diện HTML cục bộ dựng từ `notes.enc.json`.
   - Hỗ trợ tìm kiếm tức thì theo tiêu đề/nội dung và copy nhanh nội dung ghi chú.

## Cấu trúc dự án (`D:\code\frm_keepoffline`)

- `frm_keepoffline.csproj`: Project `.NET Framework 4.8` (`net48`, `WinExe`, `UseWindowsForms`), dùng `Microsoft.Web.WebView2` (`1.0.2903.40`), `System.Security` và `System.Web.Extensions`.
- `Program.cs`: Entry point khởi chạy `MainForm`.
- `MainForm.cs`: Cửa sổ chính với header phẳng hiện đại (logo, status pill màu theo trạng thái Online/Offline, nút `Lưu snapshot`, `Bản Offline`, `Tải lại Keep`) và điều phối `WebView2` giữa chế độ Online / Offline.
- `Services/AppPaths.cs`: Quản lý và tạo các thư mục ẩn `%LocalAppData%\KeepOffline` và `.webview_profile`.
- `Services/NoteCryptoStorage.cs`: Định nghĩa model `NoteItem`, `ChecklistEntry`, `NotesSnapshot` và cơ chế đọc/ghi mã hóa DPAPI.
- `Services/OfflinePageBuilder.cs`: Sinh giao diện HTML dạng lưới masonry cho chế độ Offline (chỉ đọc): tự động sáng/tối, phân nhóm Đã ghim/Khác, tìm kiếm (phím `/`), checklist, nhãn, copy.
- `.gitignore`: Loại trừ `bin/`, `obj/`, `.vs/`, file tạm người dùng.

## Những việc đã hoàn thành

- Khởi tạo thư mục dự án tại `D:\code\frm_keepoffline` và `git init`.
- Dựng đầy đủ khung source code C# `.NET 4.8` + `WebView2`.
- Khôi phục gói NuGet và build kiểm chứng thành công:
  - Lệnh: `dotnet build -c Release`
  - Kết quả: `0 Warning(s), 0 Error(s)` -> `D:\code\frm_keepoffline\bin\Release\net48\KeepOffline.exe`.
- Tạo commit khởi tạo trên Git (`8a6c5ed`).

- Thiết kế lại giao diện: header WinForms tự vẽ + trang Offline mới (dark mode, thẻ bo góc, trạng thái rỗng/không có kết quả).

## Việc cần làm tiếp (khi chạy thử thực tế)

- Chạy `KeepOffline.exe`, đăng nhập Google Keep và kiểm tra thực tế selector `[role="listitem"]` trong `MainForm.SnapshotNotesAsync()` xem đã lấy đủ tiêu đề, nội dung, checklist, nhãn và trạng thái ghim từ DOM của `keep.google.com` hay chưa.
- Bổ sung (nếu cần): System Tray, tự động đồng bộ định kỳ theo timer, và nút xuất/sao lưu thủ công.
