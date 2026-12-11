using System;
using System.Collections.Generic;
using System.IO;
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
        string json = Serializer.Serialize(snapshot);
        byte[] plainBytes = Encoding.UTF8.GetBytes(json);
        byte[] cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);

        string tempPath = path + ".tmp";
        File.WriteAllBytes(tempPath, cipherBytes);
        File.Copy(tempPath, path, overwrite: true);
        File.Delete(tempPath);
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
