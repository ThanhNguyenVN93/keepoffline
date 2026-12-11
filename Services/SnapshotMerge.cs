using System.Collections.Generic;
using System.Linq;

namespace KeepOffline.Services;

/// <summary>Quy tắc gộp một lần đọc Keep online vào bản Offline đã có (tách riêng để kiểm thử được).</summary>
internal static class SnapshotMerge
{
    private const int MaxDeletedKept = 200;

    private static NoteItem Clone(NoteItem n) => new()
    {
        Id = n.Id, Title = n.Title, Content = n.Content, Color = n.Color, IsPinned = n.IsPinned, ImportedFrom = n.ImportedFrom,
        DeletedOnKeep = n.DeletedOnKeep, DeletedAt = n.DeletedAt, FirstSeen = n.FirstSeen,
        ImageUrls = n.ImageUrls.ToList(), Images = n.Images.Select(a => new Attachment { Url = a.Url, Mime = a.Mime, Data = a.Data }).ToList(), Labels = n.Labels.ToList(),
        Checklist = n.Checklist.Select(c => new ChecklistEntry { Text = c.Text, Checked = c.Checked }).ToList()
    };

    /// <summary>Số ghi chú "gốc" đang còn hiệu lực của bản Offline (không tính ghi chú nhập từ nơi khác và ghi chú đã xóa).</summary>
    public static int ActiveCount(IEnumerable<NoteItem> old) => old.Count(n => string.IsNullOrEmpty(n.ImportedFrom) && !n.DeletedOnKeep);

    /// <summary>Số ghi chú online sụt quá 30% so với bản Offline (chỉ xét khi bản Offline có từ 5 ghi chú trở lên).</summary>
    public static bool IsSuspiciousDrop(int oldActive, int newCount) => oldActive >= 5 && newCount < oldActive * 0.7;

    /// <summary>
    /// Kết quả = ghi chú online + ghi chú nhập từ tài khoản khác (nếu chưa có trên Keep) + (nếu keepDeleted) ghi chú cũ không còn online,
    /// đánh dấu DeletedOnKeep. Ghi chú online xuất hiện lại sẽ thay bản "đã xóa".
    /// </summary>
    public static List<NoteItem> Apply(List<NoteItem> online, IEnumerable<NoteItem> old, bool keepDeleted, string now)
    {
        var oldList = old.ToList();
        var oldById = new Dictionary<string, NoteItem>();
        foreach (var o in oldList) oldById[o.Id] = o;
        var result = new List<NoteItem>(online);
        // Ghi nhớ lần đầu thấy: ghi chú đã có thì giữ mốc cũ; ghi chú mới (khi đã có bản sao lưu trước đó) lấy mốc hiện tại
        bool hadBackup = oldList.Count > 0;
        foreach (var n in online)
        {
            if (oldById.TryGetValue(n.Id, out var prev)) n.FirstSeen = prev.FirstSeen;
            else if (string.IsNullOrEmpty(n.FirstSeen)) n.FirstSeen = hadBackup ? now : string.Empty;
        }
        var onlineIds = new HashSet<string>(online.Select(n => n.Id));

        result.AddRange(oldList.Where(n => !string.IsNullOrEmpty(n.ImportedFrom) && !n.DeletedOnKeep && !onlineIds.Contains(n.Id)));

        if (keepDeleted)
        {
            var gone = oldList
                .Where(n => string.IsNullOrEmpty(n.ImportedFrom) && !onlineIds.Contains(n.Id))
                .Select(n => { var c = Clone(n); if (!c.DeletedOnKeep) { c.DeletedOnKeep = true; c.DeletedAt = now; } return c; })
                .OrderByDescending(n => n.DeletedAt)
                .Take(MaxDeletedKept);
            result.AddRange(gone);
        }
        return result;
    }
}
