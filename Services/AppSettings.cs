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

    /// <summary>Băm mật khẩu khóa app (rỗng = không khóa).</summary>
    public string LockSalt { get; set; } = string.Empty;
    public string LockHash { get; set; } = string.Empty;

    /// <summary>Tự khóa sau N phút không thao tác; 0 = không tự khóa.</summary>
    public int LockMinutes { get; set; } = 10;

    /// <summary>Đóng cửa sổ thì thu xuống khay hệ thống (vẫn đồng bộ nền).</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>Mở ở chế độ Offline khi khởi động.</summary>
    public bool StartOffline { get; set; }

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
