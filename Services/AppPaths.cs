using System;
using System.Collections.Generic;
using System.IO;

namespace KeepOffline.Services;

internal static class AppPaths
{
    public const string DefaultAccountId = "default";

    // KEEPOFFLINE_DATA: thư mục dữ liệu thay thế (dùng cho kiểm thử tự động, không đụng dữ liệu thật)
    public static string BaseDir { get; } = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KEEPOFFLINE_DATA"))
        ? Environment.GetEnvironmentVariable("KEEPOFFLINE_DATA")!
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeepOffline");

    public static string SettingsFilePath { get; } = Path.Combine(BaseDir, "settings.json");

    public static string AccountsDir { get; } = Path.Combine(BaseDir, "accounts");

    /// <summary>Thư mục riêng của một tài khoản: chứa hồ sơ trình duyệt (profile) và ghi chú đã mã hóa (notes.enc.json).</summary>
    public static string AccountDir(string accountId) => Path.Combine(AccountsDir, accountId);

    private static string NewProfileDir(string id) => Path.Combine(AccountDir(id), "profile");
    private static string NewNotesPath(string id) => Path.Combine(AccountDir(id), "notes.enc.json");

    // Đường dẫn cũ (trước khi tách thư mục riêng cho từng tài khoản)
    private static string LegacyProfileDir(string id) => id == DefaultAccountId
        ? Path.Combine(BaseDir, ".webview_profile")
        : Path.Combine(BaseDir, ".webview_profile_" + id);

    private static string LegacyNotesPath(string id) => id == DefaultAccountId
        ? Path.Combine(BaseDir, "notes.enc.json")
        : Path.Combine(BaseDir, "notes_" + id + ".enc.json");

    /// <summary>Nếu chưa chuyển được dữ liệu cũ (bị khóa...), tạm dùng đường dẫn cũ để không mất phiên đăng nhập.</summary>
    public static string ProfileDir(string id) =>
        !Directory.Exists(NewProfileDir(id)) && Directory.Exists(LegacyProfileDir(id)) ? LegacyProfileDir(id) : NewProfileDir(id);

    public static string NotesPath(string id) =>
        !File.Exists(NewNotesPath(id)) && File.Exists(LegacyNotesPath(id)) ? LegacyNotesPath(id) : NewNotesPath(id);

    /// <summary>Mọi đường dẫn có thể thuộc về tài khoản (để xóa sạch khi gỡ tài khoản).</summary>
    public static IEnumerable<string> AllPathsOf(string id)
    {
        yield return AccountDir(id);
        yield return LegacyProfileDir(id);
        yield return LegacyNotesPath(id);
    }

    public static void EnsureDirectories()
    {
        EnsureHiddenDirectory(BaseDir);
        Directory.CreateDirectory(AccountsDir);
    }

    /// <summary>Chuyển dữ liệu cũ vào thư mục riêng của từng tài khoản (chạy một lần, lỗi thì bỏ qua).</summary>
    public static void MigrateLegacy(IEnumerable<string> accountIds)
    {
        EnsureDirectories();
        foreach (string id in accountIds)
        {
            try
            {
                Directory.CreateDirectory(AccountDir(id));
                if (Directory.Exists(LegacyProfileDir(id)) && !Directory.Exists(NewProfileDir(id)))
                {
                    Directory.Move(LegacyProfileDir(id), NewProfileDir(id));
                }
                if (File.Exists(LegacyNotesPath(id)) && !File.Exists(NewNotesPath(id)))
                {
                    File.Move(LegacyNotesPath(id), NewNotesPath(id));
                }
            }
            catch
            {
                // Giữ đường dẫn cũ, thử lại lần khởi động sau
            }
        }
    }

    public static void EnsureHiddenDirectory(string path)
    {
        var dir = Directory.CreateDirectory(path);
        if ((dir.Attributes & FileAttributes.Hidden) == 0)
        {
            dir.Attributes |= FileAttributes.Hidden;
        }
    }
}
