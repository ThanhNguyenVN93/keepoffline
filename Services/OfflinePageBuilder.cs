using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace KeepOffline.Services;

internal static class OfflinePageBuilder
{
    // Trả về false cho màu mặc định (trong suốt / trắng / nền tối mặc định của Keep) để thẻ theo giao diện sáng-tối của trang.
    private static bool TryParseCustomColor(string css, out int r, out int g, out int b)
    {
        r = g = b = 0;
        var m = Regex.Match(css, @"rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)(?:\s*,\s*([\d.]+))?");
        if (!m.Success) return false;
        r = int.Parse(m.Groups[1].Value); g = int.Parse(m.Groups[2].Value); b = int.Parse(m.Groups[3].Value);
        if (m.Groups[4].Success && double.Parse(m.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture) == 0) return false;
        if (r == 255 && g == 255 && b == 255) return false;
        if (r == 32 && g == 33 && b == 36) return false;
        return true;
    }

    private static string RenderCard(NoteItem note)
    {
        string color = (note.Color ?? string.Empty).Trim();
        string style = string.Empty;
        string cls = "card";
        if (TryParseCustomColor(color, out int r, out int g, out int b))
        {
            double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
            string fg = lum > 0.55 ? "#202124" : "#e8eaed";
            style = $" style=\"background:rgb({r},{g},{b});color:{fg}\"";
            cls = "card colored";
        }

        string title = WebUtility.HtmlEncode(note.Title);
        string imagesHtml = note.Images.Count == 0 ? string.Empty
            : "<div class=\"imgs\">" + string.Concat(note.Images.Select(a => $"<img loading=\"lazy\" alt=\"\" src=\"data:{WebUtility.HtmlEncode(a.Mime)};base64,{a.Data}\">")) + "</div>";
        string titleHtml = string.IsNullOrWhiteSpace(note.Title) ? string.Empty : $"<h3>{title}</h3>";
        string body = string.IsNullOrWhiteSpace(note.Content)
            ? string.Empty
            : $"<div class=\"text\">{WebUtility.HtmlEncode(note.Content)}</div>";

        var checklistHtml = new StringBuilder();
        if (note.Checklist.Count > 0)
        {
            checklistHtml.Append("<ul class=\"checklist\">");
            foreach (var item in note.Checklist)
            {
                string c = item.Checked ? "done" : "";
                checklistHtml.Append($"<li class=\"{c}\"><span class=\"box\"></span><span>{WebUtility.HtmlEncode(item.Text)}</span></li>");
            }
            checklistHtml.Append("</ul>");
        }

        string importedHtml = string.IsNullOrEmpty(note.ImportedFrom) ? string.Empty : Loc.F("<span class=\"label imported\" title=\"Chép từ tài khoản khác\">↘ {0}</span>", WebUtility.HtmlEncode(note.ImportedFrom));
        bool secret = SecretScanner.IsSensitive(note);
        string secretHtml = secret ? "<span class=\"label secret\" title=\"" + Loc.T("Ghi chú này có vẻ chứa mật khẩu/khóa/số thẻ") + "\">🔑</span>" : string.Empty;
        string labelsHtml = secretHtml + importedHtml + string.Concat(note.Labels.Select(l => $"<span class=\"label\">{WebUtility.HtmlEncode(l)}</span>"));
        string search = WebUtility.HtmlEncode((note.Title + " " + note.Content + " " + string.Join(" ", note.Labels) + " " + string.Join(" ", note.Checklist.Select(i => i.Text))).ToLowerInvariant());

        string colorKey = cls.Contains("colored") ? $"{r},{g},{b}" : string.Empty;
        string labelKey = WebUtility.HtmlEncode(string.Join("|", note.Labels));
        if (note.DeletedOnKeep) cls += " deleted";
        string deletedBadge = note.DeletedOnKeep
            ? "<div class=\"gone\">" + Loc.T("Đã xóa hoặc đã sửa trên Keep") + (string.IsNullOrEmpty(note.DeletedAt) ? "" : " · " + WebUtility.HtmlEncode(note.DeletedAt)) + "</div>"
            : string.Empty;
        string restoreBtn = note.DeletedOnKeep
            ? Loc.T("<button class=\"copy-btn\" type=\"button\" onclick=\"restoreNote(this)\" title=\"Giữ lại như ghi chú thường ở bản Offline\">Khôi phục</button><button class=\"copy-btn\" type=\"button\" onclick=\"pushBack(this)\" title=\"Tạo lại ghi chú này trên Google Keep\">Lên Keep</button>")
            : string.Empty;

        string moreLbl = Loc.T("Xem thêm"), lessLbl = Loc.T("Thu gọn"), copyTitle = Loc.T("Copy nội dung"), delTitle = Loc.T("Xóa khỏi bản offline"), delLbl = Loc.T("Xóa");
        return $"""
            <article class="{cls}"{style} data-search="{search}" data-id="{WebUtility.HtmlEncode(note.Id)}" data-labels="{labelKey}" data-pinned="{(note.IsPinned ? 1 : 0)}" data-color="{colorKey}" data-deleted="{(note.DeletedOnKeep ? 1 : 0)}" data-first="{WebUtility.HtmlEncode(note.FirstSeen)}" data-secret="{(secret ? 1 : 0)}">
              {deletedBadge}{imagesHtml}{titleHtml}{body}{checklistHtml}
              <button class="more" type="button" onclick="this.closest('.card').classList.toggle('open'); this.innerText = this.closest('.card').classList.contains('open') ? '{lessLbl}' : '{moreLbl}'">{moreLbl}</button>
              <footer>
                <div class="labels">{labelsHtml}</div>
                {restoreBtn}<button class="copy-btn" type="button" onclick="copyNote(this)" title="{copyTitle}">Copy</button>
                <button class="copy-btn del-btn" type="button" onclick="delNote(this)" title="{delTitle}">{delLbl}</button>
              </footer>
            </article>
            """;
    }

    private static string? _favicon;
    private static string FaviconB64
    {
        get
        {
            if (_favicon != null) return _favicon;
            try
            {
                using var st = typeof(OfflinePageBuilder).Assembly.GetManifestResourceStream("KeepOffline.favicon.png");
                using var ms = new System.IO.MemoryStream();
                st?.CopyTo(ms);
                _favicon = System.Convert.ToBase64String(ms.ToArray());
            }
            catch { _favicon = string.Empty; }   // dự phòng: không favicon cũng không sao
            return _favicon;
        }
    }

    public static string BuildHtml(NotesSnapshot snapshot, string theme = "auto")
    {
        var active = snapshot.Notes.Where(n => !n.DeletedOnKeep).ToList();
        var deleted = snapshot.Notes.Where(n => n.DeletedOnKeep).ToList();
        var pinned = active.Where(n => n.IsPinned).ToList();
        var others = active.Where(n => !n.IsPinned).ToList();

        var sections = new StringBuilder();
        if (pinned.Count > 0)
        {
            sections.Append(Loc.T("<h2 class=\"section\">Đã ghim</h2><div class=\"grid\">"));
            pinned.ForEach(n => sections.Append(RenderCard(n)));
            sections.Append("</div>");
        }
        if (others.Count > 0)
        {
            if (pinned.Count > 0) sections.Append(Loc.T("<h2 class=\"section\">Khác</h2>"));
            sections.Append("<div class=\"grid\">");
            others.ForEach(n => sections.Append(RenderCard(n)));
            sections.Append("</div>");
        }

        if (deleted.Count > 0)
        {
            sections.Append(Loc.T("<h2 class=\"section\">Đã xóa / bản cũ trên Keep</h2><div class=\"grid\">"));
            deleted.ForEach(n => sections.Append(RenderCard(n)));
            sections.Append("</div>");
        }

        // Thanh lọc: ghim, nhãn, màu, đã xóa
        var chips = new StringBuilder();
        chips.Append(Loc.T("<button class=\"chip on\" data-t=\"all\" onclick=\"setChip(this)\">Tất cả</button>"));
        if (pinned.Count > 0) chips.Append("<button class=\"chip\" data-t=\"pinned\" onclick=\"setChip(this)\">📌 Ghim</button>");
        foreach (string l in active.SelectMany(n => n.Labels).Distinct().OrderBy(x => x))
            chips.Append($"<button class=\"chip\" data-t=\"label\" data-v=\"{WebUtility.HtmlEncode(l)}\" onclick=\"setChip(this)\">🏷 {WebUtility.HtmlEncode(l)}</button>");
        foreach (var grp in active.Select(n => TryParseCustomColor((n.Color ?? "").Trim(), out int cr, out int cg, out int cb) ? $"{cr},{cg},{cb}" : "").Where(x => x != "").GroupBy(x => x))
            chips.Append(Loc.F("<button class=\"chip swatch\" data-t=\"color\" data-v=\"{0}\" title=\"{1} ghi chú\" style=\"--c:rgb({2})\" onclick=\"setChip(this)\"></button>", grp.Key, grp.Count(), grp.Key));
        if (active.Any(n => !string.IsNullOrEmpty(n.FirstSeen)))
        {
            chips.Append(Loc.F("<button class=\"chip\" data-t=\"new\" data-v=\"7\" onclick=\"setChip(this)\">🆕 {0} ngày</button>", 7));
            chips.Append(Loc.F("<button class=\"chip\" data-t=\"new\" data-v=\"30\" onclick=\"setChip(this)\">🆕 {0} ngày</button>", 30));
        }
        int secretCount = active.Count(SecretScanner.IsSensitive);
        if (secretCount > 0) chips.Append(Loc.F("<button class=\"chip\" data-t=\"secret\" onclick=\"setChip(this)\">🔑 Nhạy cảm ({0})</button>", secretCount));
        if (deleted.Count > 0) chips.Append(Loc.F("<button class=\"chip\" data-t=\"deleted\" onclick=\"setChip(this)\">🗑 Đã xóa ({0})</button>", deleted.Count));
        string chipBar = chips.ToString();

        string emptyState = snapshot.Notes.Count == 0
            ? Loc.T("<div class=\"empty\"><div class=\"empty-icon\">&#128221;</div><h2>Chưa có bản sao lưu</h2><p>Hãy kết nối mạng và mở Google Keep để đồng bộ lần đầu.</p></div>")
            : Loc.T("<div class=\"empty\" id=\"noresult\" hidden><div class=\"empty-icon\">&#128269;</div><h2>Không tìm thấy ghi chú</h2><p>Thử từ khóa khác.</p></div>");

        string syncedAt = string.IsNullOrWhiteSpace(snapshot.LastSyncedUtc)
            ? Loc.T("Chưa đồng bộ")
            : WebUtility.HtmlEncode(snapshot.LastSyncedUtc);
        string cards = sections.ToString();
        int total = active.Count;
        theme = theme == "light" || theme == "dark" ? theme : "auto";

        return $$"""
            <!DOCTYPE html>
            <html lang="{{Loc.Lang}}" data-theme="{{theme}}">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>Keep Offline ({{Loc.T("Chỉ đọc")}})</title>
              <link rel="icon" href="data:image/png;base64,{{FaviconB64}}">
              <style>
                :root { --bg:#f6f7f9; --surface:#fff; --ink:#202124; --muted:#5f6368; --line:#e3e5e8; --accent:#fbbc04; --accent-ink:#b06000; --accent-soft:#fef7e0; --shadow:0 1px 2px rgba(60,64,67,.12), 0 1px 3px 1px rgba(60,64,67,.08); }
                @media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) { --bg:#17181b; --surface:#232529; --ink:#e8eaed; --muted:#9aa0a6; --line:#34373c; --accent-soft:#3a2f10; --accent-ink:#fdd663; --shadow:0 1px 2px rgba(0,0,0,.5); } }
                :root[data-theme="dark"] { --bg:#17181b; --surface:#232529; --ink:#e8eaed; --muted:#9aa0a6; --line:#34373c; --accent-soft:#3a2f10; --accent-ink:#fdd663; --shadow:0 1px 2px rgba(0,0,0,.5); }
                * { box-sizing: border-box; }
                html { scroll-behavior: smooth; }
                body { margin:0; font-family:'Segoe UI',system-ui,sans-serif; background:var(--bg); color:var(--ink); }
                header { position:sticky; top:0; z-index:10; display:flex; align-items:center; justify-content:space-between; gap:14px; padding:12px 24px; background:var(--surface); border-bottom:1px solid var(--line); }
                .search { position:relative; flex:1; max-width:640px; }
                .search svg { position:absolute; left:14px; top:50%; transform:translateY(-50%); width:18px; height:18px; fill:var(--muted); }
                input[type="search"] { width:100%; padding:10px 16px 10px 42px; border-radius:24px; border:1px solid transparent; background:var(--bg); color:var(--ink); font:inherit; font-size:14px; outline:none; transition:box-shadow .15s, background .15s; }
                input[type="search"]:focus { background:var(--surface); box-shadow:var(--shadow); border-color:var(--line); }
                .badge { display:none;; align-items:center; gap:6px; background:var(--accent-soft); color:var(--accent-ink); padding:5px 12px; border-radius:16px; font-size:12px; font-weight:600; white-space:nowrap; }
                .badge::before { content:''; width:7px; height:7px; border-radius:50%; background:var(--accent); }
                .meta { font-size:12px; color:var(--muted); white-space:nowrap; text-align:right; line-height:1.35; }
                main { max-width:1500px; margin:0 auto; padding:8px 24px 48px; }
                .section { margin:24px 4px 12px; font-size:11px; letter-spacing:.09em; text-transform:uppercase; color:var(--muted); font-weight:600; }
                .grid { display:grid; grid-template-columns:repeat(auto-fill,minmax(250px,1fr)); gap:16px; align-items:start; }
                .card { position:relative; margin:0; padding:14px 16px 8px; border-radius:12px; border:1px solid var(--line); background:var(--surface); box-shadow:none; transition:box-shadow .15s, transform .15s; }
                .card.colored { border-color:rgba(128,128,128,.25); }
                .card:hover { box-shadow:var(--shadow); transform:translateY(-1px); }
                .card h3 { margin:0 0 8px; font-size:15px; font-weight:600; line-height:1.35; word-break:break-word; }
                .text { font-size:13.5px; line-height:1.5; word-break:break-word; white-space:pre-wrap; max-height:260px; overflow:hidden; }
                .card.clamp:not(.open) .text { -webkit-mask-image:linear-gradient(#000 70%,transparent); mask-image:linear-gradient(#000 70%,transparent); }
                .card.open .text { max-height:none; }
                .more { display:none; border:none; background:none; color:inherit; font:inherit; font-size:12px; font-weight:600; opacity:.7; cursor:pointer; padding:2px 0; }
                .card.clamp .more { display:inline-block; }
                .checklist { list-style:none; padding:0; margin:6px 0 0; }
                .checklist li { display:flex; gap:8px; align-items:flex-start; padding:3px 0; font-size:13.5px; line-height:1.45; }
                .checklist .box { flex:none; width:14px; height:14px; margin-top:3px; border:1.5px solid currentColor; border-radius:3px; opacity:.55; }
                .checklist li.done { text-decoration:line-through; opacity:.55; }
                .checklist li.done .box { background:currentColor; }
                footer { display:flex; justify-content:space-between; align-items:center; gap:8px; margin-top:10px; min-height:26px; }
                .labels { display:flex; flex-wrap:wrap; gap:4px; }
                .label.imported { background:rgba(251,188,4,.28); }
                .label { font-size:11px; background:rgba(128,128,128,.18); padding:2px 9px; border-radius:10px; }
                .copy-btn { border:none; background:transparent; color:inherit; border-radius:6px; padding:4px 10px; cursor:pointer; font:inherit; font-size:12px; opacity:0; transition:opacity .15s, background .15s; }
                .card:hover .copy-btn, .copy-btn:focus { opacity:.8; }
                .del-btn:hover { color:#e5484d; }
                .copy-btn:hover { background:rgba(128,128,128,.2); }
                .chips { display:flex; flex-wrap:wrap; gap:8px; align-items:center; padding:10px 24px 0; max-width:1500px; margin:0 auto; }
                .chip { border:1px solid var(--line); background:var(--surface); color:var(--ink); border-radius:16px; padding:4px 12px; font:inherit; font-size:12.5px; cursor:pointer; }
                .chip:hover { border-color:var(--accent); }
                .chip.on { background:var(--accent-soft); color:var(--accent-ink); border-color:var(--accent); font-weight:600; }
                mark { background:var(--accent-soft); color:inherit; border-radius:3px; padding:0 1px; }
                .label.secret { background:#fde7e9; color:#b3261e; }
                .imgs { display:flex; flex-direction:column; gap:6px; margin:-2px -2px 8px; }
                .imgs img { width:100%; max-height:260px; object-fit:cover; border-radius:8px; }
                .chip.swatch { width:24px; height:24px; padding:0; border-radius:50%; background:var(--c); }
                .chip.swatch.on { outline:2px solid var(--accent); outline-offset:2px; }
                .card.deleted { opacity:.78; border-style:dashed; }
                .gone { font-size:11px; color:#e5484d; margin:0 0 6px; font-weight:600; }
                .empty { text-align:center; color:var(--muted); margin:90px auto; }
                .empty[hidden] { display:none; }
                .empty-icon { font-size:48px; margin-bottom:8px; }
                .empty h2 { margin:0 0 6px; color:var(--ink); font-size:18px; }
                .empty p { margin:0; font-size:14px; }
                @media (max-width:700px) { .meta { display:none; } header { padding:10px 14px; } main { padding:4px 14px 40px; } }
              </style>
            </head>
            <body>
              <header>
                <div class="search">
                  <svg viewBox="0 0 24 24"><path d="M15.5 14h-.79l-.28-.27A6.47 6.47 0 0 0 16 9.5 6.5 6.5 0 1 0 9.5 16c1.61 0 3.09-.59 4.23-1.57l.27.28v.79l5 4.99L20.49 19l-4.99-5zm-6 0C7.01 14 5 11.99 5 9.5S7.01 5 9.5 5 14 7.01 14 9.5 11.99 14 9.5 14z"/></svg>
                  <input type="search" id="q" placeholder="{{Loc.F("Tìm trong {0} ghi chú...", total)}}" autocomplete="off" oninput="filterNotes(this.value)" />
                </div>
                <div class="meta">{{Loc.T("Đồng bộ gần nhất")}}<br><b>{{syncedAt}}</b></div>
              </header>
              <div class="chips">{{chipBar}}</div>
              <main>
                {{emptyState}}
                {{cards}}
              </main>
              <script>
                let chipT = 'all', chipV = '';
                function setChip(btn) {
                  document.querySelectorAll('.chip').forEach(c => c.classList.remove('on'));
                  btn.classList.add('on');
                  chipT = btn.dataset.t; chipV = btn.dataset.v || '';
                  filterNotes(document.getElementById('q').value);
                }
                let curTerm = '';
                const fold = s => Array.from(s || '').map(c => {
                  const n = c.normalize('NFD');
                  let d = (n.length > 1 && /[\u0300-\u036f]/.test(n[1])) ? n[0] : c;
                  if (d === 'đ' || d === 'Đ') d = 'd';
                  const l = d.toLowerCase();
                  return l.length === d.length ? l : d;
                }).join('');
                function chipOk(el) {
                  const isDel = el.dataset.deleted === '1';
                  if (chipT === 'deleted') return isDel;
                  if (isDel) return chipT === 'all' && curTerm.length > 0;   // đang tìm kiếm thì kết quả gồm cả ghi chú đã xóa
                  if (chipT === 'new') {
                    const f = el.dataset.first || '';
                    if (!f) return false;
                    return (Date.now() - Date.parse(f.replace(' ', 'T'))) <= Number(chipV) * 86400000;
                  }
                  if (chipT === 'secret') return el.dataset.secret === '1';
                  if (chipT === 'pinned') return el.dataset.pinned === '1';
                  if (chipT === 'label') return (el.dataset.labels || '').split('|').includes(chipV);
                  if (chipT === 'color') return el.dataset.color === chipV;
                  return true;
                }
                function restoreNote(btn) {
                  const id = btn.closest('.card').getAttribute('data-id');
                  if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage('restore:' + id);
                }
                function pushBack(btn) {
                  const id = btn.closest('.card').getAttribute('data-id');
                  if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage('pushback:' + id);
                }
                function clearMarks() {
                  document.querySelectorAll('mark').forEach(m => { const p = m.parentNode; p.replaceChild(document.createTextNode(m.textContent), m); p.normalize(); });
                }
                function markNode(root, ft) {
                  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
                  const nodes = [];
                  while (walker.nextNode()) nodes.push(walker.currentNode);
                  for (const node of nodes) {
                    const text = node.nodeValue, f = fold(text);
                    if (f.length !== text.length) continue;
                    let from = 0, idx;
                    const frag = document.createDocumentFragment();
                    let any = false;
                    while ((idx = f.indexOf(ft, from)) >= 0) {
                      any = true;
                      frag.appendChild(document.createTextNode(text.slice(from, idx)));
                      const m = document.createElement('mark');
                      m.textContent = text.slice(idx, idx + ft.length);
                      frag.appendChild(m);
                      from = idx + ft.length;
                    }
                    if (any) { frag.appendChild(document.createTextNode(text.slice(from))); node.parentNode.replaceChild(frag, node); }
                  }
                }
                function filterNotes(q) {
                  const term = (q || '').trim().toLowerCase();
                  curTerm = term;
                  const ft = fold(term);
                  clearMarks();
                  let shown = 0;
                  document.querySelectorAll('.card').forEach(el => {
                    if (el._f === undefined) el._f = fold(el.getAttribute('data-search') || '');
                    const ok = chipOk(el) && el._f.includes(ft);
                    if (ok && ft) el.querySelectorAll('h3, .text, .checklist li span:last-child').forEach(n => markNode(n, ft));
                    el.style.display = ok ? '' : 'none';
                    if (ok) shown++;
                  });
                  document.querySelectorAll('.grid').forEach(g => {
                    const any = Array.from(g.children).some(c => c.style.display !== 'none');
                    g.style.display = any ? '' : 'none';
                    if (g.previousElementSibling && g.previousElementSibling.classList.contains('section'))
                      g.previousElementSibling.style.display = any ? '' : 'none';
                  });
                  const nr = document.getElementById('noresult');
                  if (nr) nr.hidden = shown !== 0;
                }
                function delNote(btn) {
                  const id = btn.closest('.card').getAttribute('data-id');
                  if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage('del:' + id);
                }
                function copyNote(btn) {
                  const card = btn.closest('.card');
                  const title = card.querySelector('h3')?.innerText || '';
                  const body = card.querySelector('.text')?.innerText || '';
                  const list = Array.from(card.querySelectorAll('.checklist li')).map(li => (li.classList.contains('done') ? '[x] ' : '[ ] ') + li.innerText.trim()).join('\n');
                  const text = [title, body, list].filter(Boolean).join('\n\n');
                  navigator.clipboard?.writeText(text);
                  btn.innerText = '{{Loc.T("Đã copy")}} ✓';
                  setTimeout(() => btn.innerText = 'Copy', 1200);
                }
                filterNotes('');
                document.querySelectorAll('.card .text').forEach(t => { if (t.scrollHeight > t.clientHeight + 4) t.closest('.card').classList.add('clamp'); });
                document.addEventListener('keydown', e => { if (e.key === '/' && document.activeElement.id !== 'q') { e.preventDefault(); document.getElementById('q').focus(); } });
              </script>
            </body>
            </html>
            """;
    }
}
