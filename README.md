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

## Cấu trúc dự án

Giao diện 2 panel: **sidebar trái** (danh sách tài khoản, `Thêm tài khoản`, `Cài đặt`) và **panel phải** (header + WebView2 của tài khoản đang chọn).

- `frm_keepoffline.csproj`: Project `.NET Framework 4.8` (`net48`, `WinExe`, `UseWindowsForms`), dùng `Microsoft.Web.WebView2`.
- `Program.cs`: Entry point.
- `MainForm.cs`: Cửa sổ chính, sidebar, header, thêm/đổi tên/xóa tài khoản (chuột phải vào tài khoản), timer đồng bộ định kỳ.
- `AccountSession.cs`: Mỗi tài khoản có `WebView2` + hồ sơ trình duyệt riêng + file sao lưu mã hóa riêng; điều phối Online/Offline và snapshot.
- `UI/Theme.cs`: Bảng màu sáng/tối dùng chung (cài đặt Giao diện: Tự động theo Windows / Sáng / Tối), áp dụng cho cửa sổ chính, sidebar, hộp thoại, bản Offline và `PreferredColorScheme` của WebView2.
- `UI/Controls.cs`: `StatusPill`, `FlatButton`, `SidebarItem` (avatar chữ cái + chấm trạng thái).
- `UI/SettingsForm.cs`, `UI/PromptForm.cs`: Hộp Cài đặt và hộp nhập tên.
- `UI/TransferForm.cs`: Cửa sổ Xuất/Nhập 2 cột (nguồn → đích) kiểu AirExplorer: chọn từng ghi chú, chép sang bản sao lưu của tài khoản khác, xuất/nhập gói `.keepoffline`.
- Nút **Đẩy lên Keep (tự động)** trong cửa sổ Xuất/Nhập: app mô phỏng gõ vào ô "Take a note" của Keep để tạo ghi chú mới (tiêu đề + nội dung; checklist thành dòng ☐/☑; chưa đẩy màu/nhãn/ghim). Phụ thuộc giao diện Keep nên có thể hỏng khi Google đổi.
- `Services/Log.cs`: Log mỗi lần chạy vào `%LocalAppData%\\KeepOffline\\logs\\yyyyMMdd-HHmmss-001.log`, chỉ giữ 20 file mới nhất; chỉ ghi sự kiện/số lượng, không ghi nội dung ghi chú.
- `Services/NotePackage.cs`: Gói `.keepoffline` mã hóa bằng mật khẩu (PBKDF2 + AES-256-CBC + HMAC-SHA256), mang sang máy khác vẫn mở được.
- `Services/NoteTransfer.cs`: Gộp ghi chú vào kho cục bộ của tài khoản đích (bỏ qua bản trùng, gắn nhãn `↘ <tài khoản nguồn>`).
- `Services/AppPaths.cs`: Mỗi tài khoản có thư mục riêng `%LocalAppData%\KeepOffline\accounts\<id>\` chứa `profile\` (WebView2) và `notes.enc.json`. Dữ liệu cũ tự chuyển vào đây khi khởi động.
- `Services/AppSettings.cs`: Cấu hình + danh sách tài khoản (`settings.json`, không chứa dữ liệu ghi chú).
- `Services/KeepScript.cs`: Script JS trích xuất ghi chú từ DOM Keep.
- `Services/NoteCryptoStorage.cs`: Model `NoteItem`, `ChecklistEntry`, `NotesSnapshot` và đọc/ghi mã hóa DPAPI.
- `Services/OfflinePageBuilder.cs`: HTML bản Offline (chỉ đọc): lưới thẻ, sáng/tối/tự động, Đã ghim/Khác, tìm kiếm (phím `/`), thu gọn ghi chú dài, copy.

### Tính năng bổ sung
- **Khóa app bằng mật khẩu** (`Services/AppLock.cs`, `UI/LockScreen.cs`): PBKDF2 + salt, tự khóa sau N phút không thao tác, nút "Khóa ngay" / `Ctrl+L`. Mật khẩu không khôi phục được (cách cuối: xóa `settings.json`, các ghi chú đã lưu vẫn còn).
- **Đồng bộ nhanh A→B** (trong cửa sổ Xuất/Nhập): chỉ lấy ghi chú nguồn còn thiếu ở đích, lọc theo nhãn, gộp vào bản lưu rồi tự đẩy lên Keep.
- **Đẩy lên Keep đầy đủ** (`Services/KeepPusher.cs`): tiêu đề, nội dung, checklist thật (có tick), ghim, màu nền (chọn màu gần nhất), nhãn.
- **Chốt chặn snapshot**: nếu số ghi chú online sụt quá 30% so với bản Offline thì tự động không ghi đè (bấm tay "Lưu snapshot" sẽ hỏi xác nhận).
- **Tìm trong mọi tài khoản** (`UI/SearchForm.cs`, `Ctrl+F`): tìm không dấu trên tất cả bản lưu offline.
- **Khay hệ thống**: bấm X sẽ thu xuống khay (và khóa nếu đang bật khóa); thoát hẳn bằng menu khay; tắt trong Cài đặt.
- **Lịch sử bản sao lưu** (`UI/HistoryForm.cs`): mỗi lần lưu có thay đổi (cách nhau ≥5 phút, trừ khi số ghi chú giảm) sẽ lưu bản cũ vào `accounts\<id>\history\` (giữ 30 bản), có thể khôi phục các ghi chú đang thiếu.

### Tính năng bổ sung (đợt 2)
- **Giữ ghi chú đã xóa/sửa trên Keep** (`Services/SnapshotMerge.cs`): ghi chú biến mất khỏi Keep được giữ ở bản Offline, đánh dấu "đã xóa" (tối đa 200). Bản Offline có chip lọc "🗑 Đã xóa (n)" và nút **Khôi phục** (giữ như ghi chú thường). Tắt được trong Cài đặt.
- **Lọc trong bản Offline**: chip Ghim / nhãn / màu / đã xóa, kết hợp với ô tìm kiếm.
- **Xuất file đọc được** (`Services/NoteExport.cs`): menu chuột phải tài khoản → Markdown hoặc JSON (không mã hóa, có cảnh báo; lỗi đường dẫn thì dự phòng sang Documents).
- **Sao lưu tự động** (`Services/AutoBackup.cs`): gói `.keepoffline` mỗi N giờ ra thư mục chọn (OneDrive/USB...), giữ 10 bản. Dự phòng: thư mục lỗi → thư mục mặc định; chưa đặt mật khẩu → bản DPAPI. Tray có "Sao lưu ngay".
- **Thông báo khay** khi snapshot bị chặn, sao lưu/đẩy Keep lỗi, phím tắt bị chiếm.
- **Phím tắt toàn cục** Ctrl+Alt+K mở/ẩn app (bị chiếm thì Ctrl+Alt+Shift+K).
- **Tự khóa** khi Windows khóa màn hình hoặc máy ngủ.
- **Khởi động cùng Windows** (`Services/StartupManager.cs`): chạy với `--tray` (ẩn dưới khay); ghi khóa Run trong Registry, dự phòng shortcut thư mục Startup, tự sửa đường dẫn nếu exe bị di chuyển. App chỉ chạy một bản (bản thứ hai đánh thức bản đầu).
- **Kiểm tra tương thích đẩy Keep**: menu chuột phải tài khoản → dò các nút Keep mà việc đẩy cần (không tạo ghi chú).
- **Kiểm thử tự động**: `KeepOffline.exe --selftest` chạy ~45 kiểm tra trên dữ liệu tạm (không đụng dữ liệu thật), kết quả ở `%TEMP%\keepoffline-selftest.txt`, mã thoát 0 = đạt.

### Biểu tượng, ngôn ngữ, thông tin assembly
- **Biểu tượng**: `Assets/app.ico` (tạo bằng `tools/make-icon.ps1`) dùng đồng bộ cho exe, cửa sổ chính, mọi hộp thoại, khay hệ thống và favicon của trang Offline.
- **Ngôn ngữ**: Cài đặt > Giao diện > Ngôn ngữ (Auto theo Windows / Tiếng Việt / English), cần mở lại app. Khóa dịch là câu tiếng Việt gốc (`Loc.T`, bản dịch ở `LocEn.cs`); thiếu bản dịch thì hiện tiếng Việt. Nhật ký (log) luôn tiếng Việt.
- **Assembly info**: khai báo trong `frm_keepoffline.csproj` (Version 1.1.0, Product, Company, Copyright, Description), xem ở Properties > Details của `KeepOffline.exe`.

### Cài đặt
Tự lưu snapshot sau khi Keep tải xong · chu kỳ tự đồng bộ (phút) · giao diện bản Offline (tự động/sáng/tối) · mở ở chế độ Offline khi khởi động · mở thư mục dữ liệu.

## Những việc đã hoàn thành

- Khởi tạo thư mục dự án tại `D:\code\frm_keepoffline` và `git init`.
- Dựng đầy đủ khung source code C# `.NET 4.8` + `WebView2`.
- Khôi phục gói NuGet và build kiểm chứng thành công:
  - Lệnh: `dotnet build -c Release`
  - Kết quả: `0 Warning(s), 0 Error(s)` -> `D:\code\frm_keepoffline\bin\Release\net48\KeepOffline.exe`.
- Tạo commit khởi tạo trên Git (`8a6c5ed`).

- Thiết kế lại giao diện: header WinForms tự vẽ + trang Offline mới (dark mode, thẻ bo góc, trạng thái rỗng/không có kết quả).

- Đã chạy thật và kiểm chứng DOM Keep: selector cũ `[role="listitem"]` không khớp (0 kết quả). Script mới dùng `.IZ65Hb-n0tgWb.IZ65Hb-WsjYwc-nUpftc` (thẻ ghi chú), `[aria-label="Title"]` (tiêu đề), `.IZ65Hb-vIzZGf-bVEB4e-qJTHM` (nội dung), `[aria-label="Unpin"]` (ghim), tự cuộn để tải hết ghi chú, ID ổn định theo hash. Đã lưu thành công 3/3 ghi chú, nhận đúng trạng thái ghim.
- Sửa lỗi lưu: `ExecuteScriptAsync` không chờ Promise → chạy script nền rồi thăm dò `window.__keepSnap`.

- Đa tài khoản (mỗi tài khoản một hồ sơ WebView2 + file mã hóa riêng) và hộp Cài đặt.

## Việc cần làm tiếp

- Checklist và nhãn: selector hiện là đoán (`[role="checkbox"]`/`[aria-checked]`, `.IZ65Hb-jfdpUb label`) vì tài khoản test chưa có ghi chú checklist/nhãn/màu — cần kiểm chứng khi có dữ liệu. Lưu ý class Keep (`IZ65Hb-...`) bị Google đổi định kỳ.
- Đẩy lên Keep phụ thuộc giao diện Keep (aria-label tiếng Anh); nếu Google đổi giao diện cần cập nhật `KeepPusher`.


## Tính năng bổ sung (đợt 3)

- **Tìm kiếm nâng cao (bản Offline):** gõ không dấu vẫn ra ("viet nam" → "Việt Nam"), từ khóa được tô sáng, khi đang tìm thì kết quả gồm cả ghi chú đã xóa; có bộ lọc 🆕 7/30 ngày (ghi chú mới thêm kể từ lần sao lưu đầu tiên).
- **Ghi chú nhạy cảm:** quét cục bộ (không gửi đi đâu) các ghi chú trông như chứa mật khẩu, khóa API, JWT, private key, số thẻ (Luhn). Có nhãn 🔑, bộ lọc "Nhạy cảm" và thông báo khi xuất hiện ghi chú mới như vậy (tắt được trong Cài đặt).
- **Kiểm tra bản mới:** mỗi ngày một lần hỏi GitHub Releases (một yêu cầu GET công khai, không gửi dữ liệu người dùng); nút "Kiểm tra bản mới ngay" trong Cài đặt > Cập nhật. Repo riêng tư hoặc chưa có Release thì im lặng.
- **Đồng bộ hai chiều:** nút "⇄ Đồng bộ hai chiều" trong cửa sổ Chép/Nhập: ghi chú mới ở mỗi bên được chép sang bên kia (cả bản sao lưu lẫn Google Keep). Chỉ thêm, không xóa/ghi đè; ghi chú trùng tiêu đề nhưng khác nội dung được giữ cả hai bản và báo xung đột; ghi chú đã xóa không hồi sinh.
- **Ảnh đính kèm:** ảnh trong ghi chú được tải qua CDP, thu nhỏ (≤900px, JPEG) và lưu mã hóa cùng ghi chú, hiện trong bản Offline (tối đa 6 ảnh/ghi chú; tắt được trong Cài đặt). Lưu ý: chưa kiểm chứng với ghi chú có ảnh thật; ảnh không được đẩy lên Keep khi đồng bộ.
- **CI/Release:** `.github/workflows/ci.yml` build + `--selftest` + `tools/check-loc.ps1` (mọi chuỗi `Loc.T` phải có bản dịch). Đẩy tag `v1.2.0` để tự tạo GitHub Release kèm file zip.

## Tự cập nhật + "Có gì mới" (1.3.0)

- Khi có bản mới (kiểm tra mỗi ngày, hoặc nút trong Cài đặt > Cập nhật) app hiện hộp thoại **"Có gì mới"** với ghi chú của bản phát hành và nút **Cập nhật ngay**.
- Cập nhật: tải zip đính kèm Release (chỉ nhận file từ chính repo này, qua https) → giải nén ra thư mục tạm → kiểm tra có `KeepOffline.exe` và phiên bản mới hơn → app thoát, một tập lệnh `.cmd` chờ tiến trình kết thúc, **sao lưu bản cũ**, chép đè, nếu chép lỗi thì **khôi phục bản cũ**, rồi mở lại app. Dữ liệu/cài đặt nằm ở `%LOCALAPPDATA%` nên giữ nguyên.
- Thư mục cài đặt không ghi được (vd. Program Files) thì báo lỗi và bạn tải thủ công.
- Sau khi lên bản mới, app hiện "Keep Offline đã lên bản X" cùng ghi chú một lần.
- Ghi chú Release được `release.yml` tạo từ danh sách commit kể từ tag trước.
- Lưu ý: gói không có chữ ký số; tính toàn vẹn dựa vào việc chỉ tải từ release của repo này.

## Single file (1.3.2)

Gói phát hành chỉ còn một file `KeepOffline.exe` (~1.2 MB): DLL của WebView2 được nhúng trong exe và tự giải ra `%LOCALAPPDATA%\KeepOffline\native` khi chạy. Phiên bản hiện ở dưới tên app trên thanh bên.
