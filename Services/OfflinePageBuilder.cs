using System.Net;
using System.Text;

namespace KeepOffline.Services;

internal static class OfflinePageBuilder
{
    public static string BuildHtml(NotesSnapshot snapshot)
    {
        var cards = new StringBuilder();
        foreach (var note in snapshot.Notes)
        {
            string bg = string.IsNullOrWhiteSpace(note.Color) ? "#ffffff" : note.Color;
            string title = WebUtility.HtmlEncode(note.Title);
            string body = WebUtility.HtmlEncode(note.Content).Replace("\n", "<br>");

            var checklistHtml = new StringBuilder();
            if (note.Checklist.Count > 0)
            {
                checklistHtml.Append("<ul class=\"checklist\">");
                foreach (var item in note.Checklist)
                {
                    string mark = item.Checked ? "☑" : "☐";
                    string cls = item.Checked ? "checked" : "";
                    checklistHtml.Append($"<li class=\"{cls}\">{mark} {WebUtility.HtmlEncode(item.Text)}</li>");
                }
                checklistHtml.Append("</ul>");
            }

            var labelsHtml = new StringBuilder();
            foreach (var label in note.Labels)
            {
                labelsHtml.Append($"<span class=\"label\">{WebUtility.HtmlEncode(label)}</span>");
            }

            string pinBadge = note.IsPinned ? "<span class=\"pin\">📌</span>" : "";

            cards.Append($"""
                <article class="card" style="background:{WebUtility.HtmlEncode(bg)}" data-search="{WebUtility.HtmlEncode((note.Title + " " + note.Content).ToLowerInvariant())}">
                  <div class="card-head">
                    <h3>{title}</h3>
                    {pinBadge}
                  </div>
                  <div class="card-body">{body}{checklistHtml}</div>
                  <div class="card-foot">
                    <div class="labels">{labelsHtml}</div>
                    <button class="copy-btn" onclick="copyNote(this)">Copy</button>
                  </div>
                </article>
                """);
        }

        string emptyState = snapshot.Notes.Count == 0
            ? "<p class=\"empty\">Chưa có bản sao lưu cục bộ. Hãy kết nối mạng để đồng bộ Google Keep lần đầu.</p>"
            : string.Empty;

        string syncedAt = string.IsNullOrWhiteSpace(snapshot.LastSyncedUtc)
            ? "Chưa đồng bộ"
            : WebUtility.HtmlEncode(snapshot.LastSyncedUtc);

        return $$"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>Keep Offline (Chỉ đọc)</title>
              <style>
                * { box-sizing: border-box; }
                body { margin: 0; font-family: 'Segoe UI', sans-serif; background: #f1f3f4; color: #202124; }
                header { position: sticky; top: 0; z-index: 10; display: flex; gap: 12px; align-items: center; padding: 12px 20px; background: #fff; border-bottom: 1px solid #e0e0e0; }
                .badge { background: #fef7e0; color: #b06000; border: 1px solid #fbbc04; padding: 4px 10px; border-radius: 16px; font-size: 12px; font-weight: 600; white-space: nowrap; }
                input[type="search"] { flex: 1; padding: 8px 14px; border-radius: 8px; border: 1px solid #dadce0; background: #f1f3f4; font-size: 14px; outline: none; }
                input[type="search"]:focus { background: #fff; border-color: #1a73e8; }
                .meta { font-size: 12px; color: #5f6368; white-space: nowrap; }
                main { padding: 20px; column-count: 4; column-gap: 16px; }
                @media (max-width: 1100px) { main { column-count: 3; } }
                @media (max-width: 780px) { main { column-count: 2; } }
                @media (max-width: 500px) { main { column-count: 1; } }
                .card { break-inside: avoid; margin-bottom: 16px; padding: 14px; border-radius: 8px; border: 1px solid #e0e0e0; background: #fff; box-shadow: 0 1px 2px rgba(0,0,0,.05); }
                .card-head { display: flex; justify-content: space-between; align-items: flex-start; gap: 8px; }
                .card-head h3 { margin: 0 0 8px; font-size: 15px; font-weight: 600; }
                .card-body { font-size: 13.5px; line-height: 1.5; white-space: normal; word-break: break-word; }
                .checklist { list-style: none; padding: 0; margin: 6px 0 0; }
                .checklist li.checked { text-decoration: line-through; color: #5f6368; }
                .card-foot { display: flex; justify-content: space-between; align-items: center; margin-top: 10px; gap: 8px; }
                .label { display: inline-block; font-size: 11px; background: rgba(0,0,0,.07); padding: 2px 8px; border-radius: 12px; margin-right: 4px; }
                .copy-btn { border: none; background: rgba(0,0,0,.06); border-radius: 6px; padding: 4px 8px; cursor: pointer; font-size: 12px; }
                .copy-btn:hover { background: rgba(0,0,0,.12); }
                .empty { text-align: center; color: #5f6368; margin-top: 60px; font-size: 15px; }
              </style>
            </head>
            <body>
              <header>
                <span class="badge">Offline • Chỉ đọc</span>
                <input type="search" id="q" placeholder="Tìm ghi chú đã lưu..." oninput="filterNotes(this.value)" />
                <span class="meta">Sync gần nhất: {{syncedAt}}</span>
              </header>
              {{emptyState}}
              <main id="grid">{{cards}}</main>
              <script>
                function filterNotes(q) {
                  const term = (q || '').trim().toLowerCase();
                  document.querySelectorAll('.card').forEach(el => {
                    const hay = el.getAttribute('data-search') || '';
                    el.style.display = hay.includes(term) ? '' : 'none';
                  });
                }
                function copyNote(btn) {
                  const card = btn.closest('.card');
                  const title = card.querySelector('h3')?.innerText || '';
                  const body = card.querySelector('.card-body')?.innerText || '';
                  const text = [title, body].filter(Boolean).join('\n\n');
                  navigator.clipboard?.writeText(text);
                  btn.innerText = 'Đã copy';
                  setTimeout(() => btn.innerText = 'Copy', 1200);
                }
              </script>
            </body>
            </html>
            """;
    }
}
