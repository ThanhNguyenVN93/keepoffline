using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace KeepOffline.Services;

/// <summary>Xuất ghi chú ra file đọc được (Markdown / JSON). Lưu ý: file xuất KHÔNG được mã hóa.</summary>
internal static class NoteExport
{
    public static string ToMarkdown(string accountName, IEnumerable<NoteItem> notes)
    {
        var list = notes.ToList();
        var sb = new StringBuilder();
        sb.AppendLine(Loc.F("# Ghi chú Keep - {0}", accountName));
        sb.AppendLine();
        sb.AppendLine(Loc.F("_Xuất lúc {0:yyyy-MM-dd HH:mm:ss}, {1} ghi chú_", DateTime.Now, list.Count(n => !n.DeletedOnKeep)));
        AppendGroup(sb, list.Where(n => !n.DeletedOnKeep).ToList());
        var deleted = list.Where(n => n.DeletedOnKeep).ToList();
        if (deleted.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine(Loc.T("## Đã xóa / bản cũ trên Keep"));
            AppendGroup(sb, deleted);
        }
        return sb.ToString();
    }

    private static void AppendGroup(StringBuilder sb, List<NoteItem> notes)
    {
        foreach (var n in notes.OrderByDescending(x => x.IsPinned))
        {
            sb.AppendLine();
            string title = string.IsNullOrWhiteSpace(n.Title) ? Loc.T("(không tiêu đề)") : n.Title.Trim();
            sb.AppendLine("## " + (n.IsPinned ? "📌 " : "") + title.Replace("\r", " ").Replace("\n", " "));
            if (n.Labels.Count > 0) sb.AppendLine(Loc.T("Nhãn: ") + string.Join(", ", n.Labels.Select(l => "`" + l + "`")));
            if (!string.IsNullOrEmpty(n.ImportedFrom)) sb.AppendLine(Loc.T("Nguồn: ") + n.ImportedFrom);
            if (n.DeletedOnKeep && !string.IsNullOrEmpty(n.DeletedAt)) sb.AppendLine(Loc.T("Đã xóa/đổi lúc: ") + n.DeletedAt);
            if (!string.IsNullOrWhiteSpace(n.Content)) { sb.AppendLine(); sb.AppendLine(n.Content.TrimEnd()); }
            if (n.Checklist.Count > 0)
            {
                sb.AppendLine();
                foreach (var c in n.Checklist) sb.AppendLine((c.Checked ? "- [x] " : "- [ ] ") + c.Text);
            }
        }
    }

    public static string ToJson(IEnumerable<NoteItem> notes) =>
        new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new { ExportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Notes = notes.ToList() });

    /// <summary>Ghi file; nếu đường dẫn đã chọn lỗi (ổ rút ra, không đủ quyền) thì dự phòng sang Documents. Trả về đường dẫn thực tế.</summary>
    public static string WriteWithFallback(string path, string content)
    {
        try
        {
            File.WriteAllText(path, content, new UTF8Encoding(true));
            return path;
        }
        catch (Exception ex)
        {
            Log.Warn("Xuất file lỗi (" + ex.Message + "), thử thư mục Documents");
            string alt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.GetFileName(path));
            File.WriteAllText(alt, content, new UTF8Encoding(true));
            return alt;
        }
    }
}
