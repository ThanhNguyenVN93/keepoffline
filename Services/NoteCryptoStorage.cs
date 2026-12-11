using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace KeepOffline.Services;

internal sealed class NoteItem
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public List<ChecklistEntry> Checklist { get; set; } = new();
    public string Color { get; set; } = "#ffffff";
    public List<string> Labels { get; set; } = new();
    public bool IsPinned { get; set; }

    /// <summary>Tên tài khoản nguồn nếu ghi chú được chép/nhập từ nơi khác (rỗng = ghi chú gốc của tài khoản này).</summary>
    public string ImportedFrom { get; set; } = string.Empty;

    /// <summary>Ghi chú không còn trên Keep online (đã xóa hoặc đã sửa nội dung) nhưng được giữ lại ở bản Offline.</summary>
    public bool DeletedOnKeep { get; set; }
    public string DeletedAt { get; set; } = string.Empty;

    /// <summary>Lần đầu app thấy ghi chú này (rỗng = có từ lần sao lưu đầu tiên hoặc không rõ). Dùng cho bộ lọc "mới thêm".</summary>
    public string FirstSeen { get; set; } = string.Empty;

    /// <summary>Địa chỉ ảnh đính kèm đọc được trên Keep (chỉ để nhận biết đã tải ảnh nào).</summary>
    public List<string> ImageUrls { get; set; } = new();

    /// <summary>Ảnh đính kèm đã thu nhỏ (mã hóa cùng ghi chú).</summary>
    public List<Attachment> Images { get; set; } = new();
}

internal sealed class Attachment
{
    public string Url { get; set; } = string.Empty;
    public string Mime { get; set; } = "image/jpeg";
    public string Data { get; set; } = string.Empty;   // base64
}

internal sealed class ChecklistEntry
{
    public string Text { get; set; } = string.Empty;
    public bool Checked { get; set; }
}

internal sealed class NotesSnapshot
{
    public string LastSyncedUtc { get; set; } = string.Empty;
    public List<NoteItem> Notes { get; set; } = new();
}

internal static class NoteCryptoStorage
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("KeepOffline.DPAPI.v1");
    private static readonly JavaScriptSerializer Serializer = new() { MaxJsonLength = int.MaxValue };

    public static void SaveEncrypted(NotesSnapshot snapshot, string path)
    {
        AppPaths.EnsureDirectories();
        try { Directory.CreateDirectory(Path.GetDirectoryName(path) ?? AppPaths.BaseDir); } catch { }
        ArchiveIfChanged(path, snapshot);
        string json = Serializer.Serialize(snapshot);
        byte[] plainBytes = Encoding.UTF8.GetBytes(json);
        byte[] cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);

        string tempPath = path + ".tmp";
        File.WriteAllBytes(tempPath, cipherBytes);
        File.Copy(tempPath, path, overwrite: true);
        File.Delete(tempPath);
    }

    private const int MaxHistory = 30;

    public static string HistoryDir(string notesPath) => Path.Combine(Path.GetDirectoryName(notesPath) ?? string.Empty, "history");

    /// <summary>Trước khi ghi đè, lưu bản cũ vào thư mục history nếu nội dung ghi chú thật sự thay đổi (giữ 30 bản mới nhất).</summary>
    private static void ArchiveIfChanged(string path, NotesSnapshot next)
    {
        try
        {
            if (!File.Exists(path)) return;
            var old = LoadDecrypted(path);
            if (old.Notes.Count == 0) return;
            if (Serializer.Serialize(old.Notes) == Serializer.Serialize(next.Notes)) return;

            string dir = HistoryDir(path);
            Directory.CreateDirectory(dir);
            // Giãn tần suất: bản mới nhất cách chưa tới 5 phút thì bỏ qua, trừ khi lần lưu này làm giảm số ghi chú (cần giữ bản cũ)
            if (next.Notes.Count >= old.Notes.Count)
            {
                var latest = new DirectoryInfo(dir).GetFiles("*.enc.json").OrderByDescending(x => x.Name).FirstOrDefault();
                if (latest != null && DateTime.Now - latest.CreationTime < TimeSpan.FromMinutes(5)) return;
            }
            string target = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".enc.json");
            int seq = 1;
            while (File.Exists(target)) target = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss") + $"-{seq++:00}.enc.json");
            File.Copy(path, target);

            foreach (var f in new DirectoryInfo(dir).GetFiles("*.enc.json").OrderByDescending(x => x.Name).Skip(MaxHistory))
            {
                try { f.Delete(); } catch { }
            }
        }
        catch
        {
            // Lỗi lưu lịch sử không được chặn việc lưu chính
        }
    }

    public static NotesSnapshot LoadDecrypted(string path)
    {
        if (!File.Exists(path))
        {
            return new NotesSnapshot();
        }

        try
        {
            byte[] cipherBytes = File.ReadAllBytes(path);
            byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
            string json = Encoding.UTF8.GetString(plainBytes);
            return Serializer.Deserialize<NotesSnapshot>(json) ?? new NotesSnapshot();
        }
        catch
        {
            return new NotesSnapshot();
        }
    }
}
