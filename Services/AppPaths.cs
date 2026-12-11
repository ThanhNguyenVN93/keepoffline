using System;
using System.IO;

namespace KeepOffline.Services;

internal static class AppPaths
{
    /// <summary>Tài khoản đầu tiên dùng lại đường dẫn cũ để giữ nguyên phiên đăng nhập và bản sao lưu đã có.</summary>
    public const string DefaultAccountId = "default";

    public static string BaseDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KeepOffline");

    public static string SettingsFilePath { get; } = Path.Combine(BaseDir, "settings.json");

    public static string ProfileDir(string accountId) => accountId == DefaultAccountId
        ? Path.Combine(BaseDir, ".webview_profile")
        : Path.Combine(BaseDir, ".webview_profile_" + accountId);

    public static string NotesPath(string accountId) => accountId == DefaultAccountId
        ? Path.Combine(BaseDir, "notes.enc.json")
        : Path.Combine(BaseDir, "notes_" + accountId + ".enc.json");

    public static void EnsureDirectories()
    {
        EnsureHiddenDirectory(BaseDir);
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
