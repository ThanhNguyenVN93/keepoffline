using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace KeepOffline.Services;

internal sealed class Account
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

internal sealed class AppSettings
{
    private static readonly JavaScriptSerializer Serializer = new() { MaxJsonLength = int.MaxValue };

    public List<Account> Accounts { get; set; } = new();
    public string LastAccountId { get; set; } = string.Empty;

    /// <summary>Tự lưu snapshot sau khi trang Keep tải xong.</summary>
    public bool AutoSyncOnLoad { get; set; } = true;

    /// <summary>Chu kỳ tự đồng bộ (phút); 0 = tắt.</summary>
    public int SyncIntervalMinutes { get; set; }

    /// <summary>auto | light | dark</summary>
    public string OfflineTheme { get; set; } = "auto";
    /// <summary>"auto" (theo Windows) | "vi" | "en"</summary>
    public string Language { get; set; } = "vi";

    /// <summary>Băm mật khẩu khóa app (rỗng = không khóa).</summary>
    public string LockSalt { get; set; } = string.Empty;
    public string LockHash { get; set; } = string.Empty;

    /// <summary>Tự khóa sau N phút không thao tác; 0 = không tự khóa.</summary>
    public int LockMinutes { get; set; } = 10;

    /// <summary>Đóng cửa sổ thì thu xuống khay hệ thống (vẫn đồng bộ nền).</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>Mở ở chế độ Offline khi khởi động.</summary>
    public bool StartOffline { get; set; }

    /// <summary>Giữ ghi chú đã xóa/đã sửa trên Keep ở bản Offline (đánh dấu "đã xóa") thay vì xóa theo.</summary>
    public bool KeepDeleted { get; set; } = true;

    /// <summary>Hiện thông báo (bong bóng khay) khi có cảnh báo quan trọng.</summary>
    public bool Notify { get; set; } = true;
    /// <summary>Cảnh báo khi ghi chú có vẻ chứa mật khẩu/khóa/số thẻ.</summary>
    public bool WarnSecrets { get; set; } = true;
    /// <summary>Lưu cả ảnh đính kèm (thu nhỏ) vào bản Offline.</summary>
    public bool SaveImages { get; set; } = true;
    /// <summary>Tự hỏi GitHub Releases xem có bản mới (không gửi dữ liệu người dùng).</summary>
    public bool CheckUpdates { get; set; } = true;
    public string LastUpdateCheck { get; set; } = string.Empty;
    public string SkippedVersion { get; set; } = string.Empty;
    /// <summary>Phiên bản đã chạy lần trước (để hiện "Có gì mới" sau khi cập nhật).</summary>
    public string LastRunVersion { get; set; } = string.Empty;

    /// <summary>Phím tắt toàn cục Ctrl+Alt+K để mở app.</summary>
    public bool HotkeyEnabled { get; set; } = true;

    /// <summary>Tự khóa app khi Windows khóa màn hình / ngủ.</summary>
    public bool LockOnWindowsLock { get; set; } = true;

    /// <summary>Khởi động cùng Windows (ẩn dưới khay).</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>Sao lưu tự động: thư mục (rỗng = thư mục mặc định trong dữ liệu app), chu kỳ giờ (0 = tắt), mật khẩu gói (DPAPI, base64).</summary>
    public string BackupDir { get; set; } = string.Empty;
    public int BackupHours { get; set; }
    public string BackupPasswordProtected { get; set; } = string.Empty;
    public string LastBackup { get; set; } = string.Empty;

    public static AppSettings Load()
    {
        AppSettings? s = null;
        try
        {
            if (File.Exists(AppPaths.SettingsFilePath))
            {
                s = Serializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFilePath));
            }
        }
        catch
        {
            // File hỏng: dùng mặc định
        }

        s ??= new AppSettings();
        if (s.Accounts == null || s.Accounts.Count == 0)
        {
            s.Accounts = new List<Account> { new() { Id = AppPaths.DefaultAccountId, Name = "Tài khoản 1" } };
        }
        return s;
    }

    public void Save()
    {
        try
        {
            AppPaths.EnsureDirectories();
            File.WriteAllText(AppPaths.SettingsFilePath, Serializer.Serialize(this));
        }
        catch
        {
            // Không chặn UI nếu không ghi được cấu hình
        }
    }

    public static string NewAccountId() => Guid.NewGuid().ToString("N").Substring(0, 8);
}
