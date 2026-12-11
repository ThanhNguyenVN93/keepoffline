using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace KeepOffline.Services;

/// <summary>Sao lưu định kỳ mọi tài khoản thành gói .keepoffline (mã hóa bằng mật khẩu riêng) ra thư mục chọn trước.</summary>
internal static class AutoBackup
{
    private const int KeepFiles = 10;
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("KeepOffline.Backup.v1");

    public static string DefaultDir => Path.Combine(AppPaths.BaseDir, "backups");

    public static void SetPassword(AppSettings s, string password) =>
        s.BackupPasswordProtected = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(password), Entropy, DataProtectionScope.CurrentUser));

    public static string? GetPassword(AppSettings s)
    {
        if (string.IsNullOrEmpty(s.BackupPasswordProtected)) return null;
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s.BackupPasswordProtected), Entropy, DataProtectionScope.CurrentUser)); }
        catch { return null; }
    }

    public static bool IsDue(AppSettings s)
    {
        if (s.BackupHours <= 0) return false;
        if (!DateTime.TryParse(s.LastBackup, out var last)) return true;
        return DateTime.Now - last >= TimeSpan.FromHours(s.BackupHours);
    }

    /// <summary>Chạy sao lưu. Trả về (số tệp tạo, thư mục đã dùng, ghi chú cảnh báo). Có dự phòng: thư mục chọn lỗi → thư mục mặc định; không có mật khẩu → bản DPAPI.</summary>
    public static (int files, string dir, string? warning) Run(AppSettings s)
    {
        string? warning = null;
        string dir = string.IsNullOrWhiteSpace(s.BackupDir) ? DefaultDir : s.BackupDir;
        if (!TryPrepare(dir))
        {
            warning = Loc.F("Không ghi được vào \"{0}\", đã dùng thư mục mặc định.", dir);
            dir = DefaultDir;
            Directory.CreateDirectory(dir);
        }

        string? pw = GetPassword(s);
        if (pw == null) warning = (warning == null ? "" : warning + " ") + Loc.T("Chưa đặt mật khẩu sao lưu: lưu bản mã hóa DPAPI (chỉ mở được trên Windows/tài khoản này).");

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        int files = 0;
        foreach (var acc in s.Accounts)
        {
            var snap = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(acc.Id));
            if (snap.Notes.Count == 0) continue;
            string safe = new string(acc.Name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            string baseName = $"{safe}-{acc.Id}-{stamp}";
            if (pw != null) NotePackage.Write(Path.Combine(dir, baseName + ".keepoffline"), pw, acc.Name, snap.Notes);
            else File.Copy(AppPaths.NotesPath(acc.Id), Path.Combine(dir, baseName + ".enc.json"), true);
            files++;
            Prune(dir, acc.Id);
        }
        s.LastBackup = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        s.Save();
        Log.Info($"Sao lưu tự động: {files} tệp vào {dir}" + (warning != null ? " (" + warning + ")" : ""));
        return (files, dir, warning);
    }

    private static bool TryPrepare(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            string probe = Path.Combine(dir, ".ko-probe");
            File.WriteAllText(probe, "x");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }

    private static void Prune(string dir, string accountId)
    {
        try
        {
            foreach (var f in new DirectoryInfo(dir).GetFiles("*-" + accountId + "-*").OrderByDescending(x => x.Name).Skip(KeepFiles))
            {
                try { f.Delete(); } catch { }
            }
        }
        catch { }
    }
}
