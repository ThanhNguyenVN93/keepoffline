using System.Collections.Generic;
using System.Linq;

namespace KeepOffline.Services;

internal static class NoteTransfer
{
    /// <summary>Thêm ghi chú vào bản sao lưu cục bộ của tài khoản đích; bỏ qua ghi chú đã có (cùng Id).</summary>
    public static (int added, int skipped) Merge(string targetAccountId, IEnumerable<NoteItem> notes, string fromName)
    {
        string path = AppPaths.NotesPath(targetAccountId);
        var snapshot = NoteCryptoStorage.LoadDecrypted(path);
        var existing = new HashSet<string>(snapshot.Notes.Select(n => n.Id));

        int added = 0, skipped = 0;
        foreach (var n in notes)
        {
            if (!existing.Add(n.Id))
            {
                skipped++;
                continue;
            }
            snapshot.Notes.Add(new NoteItem
            {
                Id = n.Id,
                Title = n.Title,
                Content = n.Content,
                Checklist = n.Checklist.Select(c => new ChecklistEntry { Text = c.Text, Checked = c.Checked }).ToList(),
                Color = n.Color,
                Labels = n.Labels.ToList(),
                IsPinned = n.IsPinned,
                ImportedFrom = string.IsNullOrEmpty(n.ImportedFrom) ? fromName : n.ImportedFrom
            });
            added++;
        }

        if (added > 0)
        {
            if (string.IsNullOrWhiteSpace(snapshot.LastSyncedUtc))
            {
                snapshot.LastSyncedUtc = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            }
            NoteCryptoStorage.SaveEncrypted(snapshot, path);
        }
        return (added, skipped);
    }

    /// <summary>Gỡ dấu "đã xóa trên Keep" để ghi chú ở lại bản Offline như ghi chú thường (đánh dấu nguồn "khôi phục" để không bị dọn ở lần snapshot sau).</summary>
    public static int Restore(string accountId, string id)
    {
        string path = AppPaths.NotesPath(accountId);
        var snapshot = NoteCryptoStorage.LoadDecrypted(path);
        int n = 0;
        foreach (var note in snapshot.Notes.Where(x => x.Id == id && x.DeletedOnKeep))
        {
            note.DeletedOnKeep = false;
            note.DeletedAt = string.Empty;
            note.ImportedFrom = Loc.T("khôi phục");
            n++;
        }
        if (n > 0) NoteCryptoStorage.SaveEncrypted(snapshot, path);
        return n;
    }

    /// <summary>Xóa ghi chú khỏi bản sao lưu cục bộ (không đụng tới Google Keep online).</summary>
    public static int Remove(string accountId, IEnumerable<string> ids)
    {
        string path = AppPaths.NotesPath(accountId);
        var snapshot = NoteCryptoStorage.LoadDecrypted(path);
        var set = new HashSet<string>(ids);
        int n = snapshot.Notes.RemoveAll(x => set.Contains(x.Id));
        if (n > 0) NoteCryptoStorage.SaveEncrypted(snapshot, path);
        return n;
    }
}
