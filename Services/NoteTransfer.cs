using System.Collections.Generic;
using System.Linq;

namespace KeepOffline.Services;

internal sealed class MirrorPlan
{
    public List<NoteItem> ToB { get; } = new();
    public List<NoteItem> ToA { get; } = new();
    /// <summary>Số cặp "cùng tiêu đề nhưng nội dung khác" (có thể là bản sửa ở một bên): cả hai phiên bản đều được giữ, không ghi đè bên nào.</summary>
    public int Conflicts { get; set; }
}

internal static class NoteTransfer
{
    /// <summary>Chữ ký nội dung (bỏ khác biệt khoảng trắng/hoa thường) để nhận ra cùng một ghi chú dù Id băm khác nhau.</summary>
    public static string Signature(NoteItem n)
    {
        static string Norm(string? s) => System.Text.RegularExpressions.Regex.Replace((s ?? "").ToLowerInvariant(), @"\s+", " ").Trim();
        return Norm(n.Title) + "\u0001" + Norm(n.Content) + "\u0001" + string.Join("\u0002", n.Checklist.Select(c => Norm(c.Text)));
    }

    /// <summary>
    /// Đồng bộ hai chiều dạng hợp nhất (union): ghi chú nào bên này có mà bên kia chưa có (theo Id hoặc chữ ký nội dung) thì chép sang.
    /// Không xóa gì, không ghi đè; ghi chú đã xóa trên Keep không được hồi sinh.
    /// </summary>
    public static MirrorPlan PlanMirror(IEnumerable<NoteItem> a, IEnumerable<NoteItem> b)
    {
        var listA = a.ToList(); var listB = b.ToList();
        var plan = new MirrorPlan();
        var idsA = new HashSet<string>(listA.Select(n => n.Id)); var idsB = new HashSet<string>(listB.Select(n => n.Id));
        var sigA = new HashSet<string>(listA.Select(Signature)); var sigB = new HashSet<string>(listB.Select(Signature));
        foreach (var n in listA.Where(n => !n.DeletedOnKeep && !idsB.Contains(n.Id) && !sigB.Contains(Signature(n)))) plan.ToB.Add(n);
        foreach (var n in listB.Where(n => !n.DeletedOnKeep && !idsA.Contains(n.Id) && !sigA.Contains(Signature(n)))) plan.ToA.Add(n);
        var titlesB = new HashSet<string>(plan.ToA.Select(n => n.Title.Trim().ToLowerInvariant()).Where(t => t.Length > 0));
        plan.Conflicts = plan.ToB.Select(n => n.Title.Trim().ToLowerInvariant()).Where(t => t.Length > 0).Distinct().Count(titlesB.Contains);
        return plan;
    }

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
                ImageUrls = n.ImageUrls.ToList(),
                Images = n.Images.Select(a => new Attachment { Url = a.Url, Mime = a.Mime, Data = a.Data }).ToList(),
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
