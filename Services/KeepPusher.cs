using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

namespace KeepOffline.Services;

/// <summary>
/// Tạo ghi chú trên Google Keep bằng cách điều khiển giao diện web (gõ phím, bấm nút) qua DevTools Protocol.
/// Đẩy được: tiêu đề, nội dung, checklist thật (kèm trạng thái tick), ghim, màu nền, nhãn.
/// </summary>
internal sealed class KeepPusher
{
    /// <summary>Nút (theo aria-label) nằm cao nhất trên trang = nút của trình soạn đang mở (các thẻ ghi chú nằm bên dưới).</summary>
    private static string TopButton(string label) =>
        $"[...document.querySelectorAll('[role=button][aria-label=\"{label}\"]')].filter(e=>e.getBoundingClientRect().width>0).sort((a,b)=>a.getBoundingClientRect().y-b.getBoundingClientRect().y)[0]";

    /// <summary>Ô tiêu đề của trình soạn đang mở: ô textbox nằm cao nhất (khi có chữ, Keep bỏ aria-label="Title").</summary>
    private const string TopTextbox = "[...document.querySelectorAll('[role=textbox]')].filter(e=>e.getBoundingClientRect().width>0).sort((a,b)=>a.getBoundingClientRect().y-b.getBoundingClientRect().y)[0]";

    private const string Placeholder = ".IZ65Hb-vIzZGf-L9AdLc-haAclf";
    private readonly CoreWebView2 _web;
    private readonly JavaScriptSerializer _json = new() { MaxJsonLength = int.MaxValue };
    private List<string>? _swatchColors; // rgb của 12 ô màu theo thứ tự (dò 1 lần mỗi lần đẩy)

    public KeepPusher(CoreWebView2 web) => _web = web;

    public async Task<int> PushAsync(IReadOnlyList<NoteItem> notes, Action<int, int>? progress)
    {
        await WaitReadyAsync();
        int done = 0;
        foreach (var note in notes)
        {
            progress?.Invoke(done, notes.Count);
            try
            {
                await PushOneAsync(note);
            }
            catch
            {
                await CloseEditorAsync();
                throw;
            }
            await CloseEditorAsync();
            await Task.Delay(1200);
            done++;
        }
        progress?.Invoke(done, notes.Count);
        return done;
    }

    /// <summary>
    /// Kiểm tra giao diện Keep còn khớp với các selector mà việc đẩy đang dùng, KHÔNG tạo ghi chú nào:
    /// mở trình soạn trống, dò các nút rồi đóng lại. Trả về danh sách (tên, đạt?).
    /// </summary>
    public async Task<List<(string name, bool ok)>> SelfCheckAsync()
    {
        var result = new List<(string, bool)>();
        async Task<bool> Has(string expr) => await EvalAsync($"!!({expr})") == "true";

        try { await WaitReadyAsync(); result.Add((Loc.T("Trang Keep + ô \"Take a note\""), true)); }
        catch { result.Add((Loc.T("Trang Keep + ô \"Take a note\""), false)); return result; }

        try
        {
            await EvalAsync($"document.querySelector('{Placeholder}').click()");
            await Task.Delay(800);
            result.Add((Loc.T("Ô tiêu đề"), await Has("[...document.querySelectorAll('[role=textbox][aria-label=Title]')].find(e=>e.getBoundingClientRect().width>0)")));
            result.Add((Loc.T("Nút Pin (ghim)"), await Has(TopButton("Pin"))));
            result.Add((Loc.T("Nút Background options (màu)"), await Has(TopButton("Background options"))));
            bool more = await Has(TopButton("More"));
            result.Add((Loc.T("Nút More (menu)"), more));
            if (more)
            {
                await ClickAsync(TopButton("More"));
                await Task.Delay(500);
                result.Add((Loc.T("Mục \"Add label\""), await Has("[...document.querySelectorAll('[role=menuitem]')].find(e=>e.innerText.trim()==='Add label')")));
                result.Add((Loc.T("Mục \"Show checkboxes\""), await Has("[...document.querySelectorAll('[role=menuitem]')].find(e=>e.innerText.trim()==='Show checkboxes')")));
                await PressKeyAsync("Escape", "Escape", 27);
                await Task.Delay(300);
            }
            result.Add((Loc.T("Nút Close"), await Has("[...document.querySelectorAll('[role=button]')].find(e=>e.innerText&&e.innerText.trim()==='Close'&&e.getBoundingClientRect().width>0)")));
        }
        finally
        {
            await CloseEditorAsync();
        }
        return result;
    }

    private async Task WaitReadyAsync()
    {
        for (int i = 0; i < 80; i++)
        {
            string src = _web.Source ?? string.Empty;
            if (src.StartsWith("https://keep.google.com", StringComparison.OrdinalIgnoreCase)
                && await EvalAsync($"!!document.querySelector('{Placeholder}')") == "true")
            {
                return;
            }
            await Task.Delay(500);
        }
        throw new InvalidOperationException(Loc.T("Chưa mở được trang Google Keep (kiểm tra đăng nhập/mạng)."));
    }

    private async Task PushOneAsync(NoteItem note)
    {
        await EvalAsync($"document.querySelector('{Placeholder}').click()");
        await Task.Delay(700);

        if (!string.IsNullOrEmpty(note.Title))
        {
            await RequireClickAsync("[...document.querySelectorAll('[role=textbox][aria-label=Title]')].find(e=>e.getBoundingClientRect().width>0)", Loc.T("ô tiêu đề"));
            await InsertTextAsync(note.Title);
        }

        // Dòng nội dung: nội dung thường + (nếu là checklist) các mục
        var lines = new List<string>(((note.Content ?? string.Empty).Replace("\r", string.Empty)).Split('\n'));
        while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
        int contentLines = lines.Count;
        bool isList = note.Checklist.Count > 0;
        foreach (var c in note.Checklist) lines.Add(c.Text);

        if (lines.Count > 0)
        {
            await RequireClickAsync($"[...document.querySelectorAll('{Placeholder}')].find(e=>e.getBoundingClientRect().width>0)", Loc.T("ô nội dung"));
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) await PressEnterAsync();
                if (lines[i].Length > 0) await InsertTextAsync(lines[i]);
            }
        }

        if (isList)
        {
            await MenuItemAsync("Show checkboxes");
            await Task.Delay(600);
            // Tick từ dưới lên để vị trí các mục phía trên không bị đổi khi mục đã tick chuyển xuống nhóm "đã xong"
            for (int i = note.Checklist.Count - 1; i >= 0; i--)
            {
                if (!note.Checklist[i].Checked) continue;
                int idx = contentLines + i;
                await ClickAsync($"[...document.querySelectorAll('[role=checkbox]')].filter(e=>e.getBoundingClientRect().width>0&&e.getAttribute('aria-checked')==='false')[{idx}]");
                await Task.Delay(300);
            }
        }

        if (note.IsPinned)
        {
            await ClickAsync(TopButton("Pin"));
            await Task.Delay(300);
        }

        await ApplyColorAsync(note.Color);

        foreach (string label in note.Labels.Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            await AddLabelAsync(label);
        }
        await Task.Delay(300);
    }

    // ───────────── Màu ─────────────

    private static bool TryParseRgb(string css, out int r, out int g, out int b)
    {
        r = g = b = 0;
        var m = System.Text.RegularExpressions.Regex.Match(css ?? string.Empty, @"rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)");
        if (!m.Success) return false;
        r = int.Parse(m.Groups[1].Value); g = int.Parse(m.Groups[2].Value); b = int.Parse(m.Groups[3].Value);
        return true;
    }

    private static bool IsDefaultColor(string css)
    {
        if (string.IsNullOrWhiteSpace(css) || css.Contains("rgba(0, 0, 0, 0)") || css == "transparent") return true;
        if (!TryParseRgb(css, out int r, out int g, out int b)) return true;
        return (r == 255 && g == 255 && b == 255) || (r == 32 && g == 33 && b == 36);
    }

    private const string EditorBg = "(()=>{let e=[...document.querySelectorAll('[role=textbox]')].filter(e=>e.getBoundingClientRect().width>0).sort((a,b)=>a.getBoundingClientRect().y-b.getBoundingClientRect().y)[0]; while(e){const c=getComputedStyle(e).backgroundColor; if(c!=='rgba(0, 0, 0, 0)') return c; e=e.parentElement} return ''})()";

    private async Task ApplyColorAsync(string color)
    {
        if (IsDefaultColor(color) || !TryParseRgb(color, out int tr, out int tg, out int tb)) return;

        if (!await ClickAsync(TopButton("Background options"))) return;
        await Task.Delay(500);

        // 12 ô màu đầu tiên (hàng trên cùng của bảng chọn)
        const string swatches = "[...document.querySelectorAll('[role=option]')].filter(e=>e.getBoundingClientRect().width>0).slice(0,12)";
        if (_swatchColors == null)
        {
            var list = new List<string>();
            for (int i = 0; i < 12; i++)
            {
                if (!await ClickAsync($"{swatches}[{i}]")) break;
                await Task.Delay(350);
                list.Add(Unquote(await EvalAsync(EditorBg)));
            }
            _swatchColors = list;
        }

        int best = -1;
        double bestD = double.MaxValue;
        for (int i = 0; i < _swatchColors.Count; i++)
        {
            if (!TryParseRgb(_swatchColors[i], out int r, out int g, out int b)) continue;
            double d = Math.Pow(r - tr, 2) + Math.Pow(g - tg, 2) + Math.Pow(b - tb, 2);
            if (d < bestD) { bestD = d; best = i; }
        }
        Log.Info("Màu: đích=" + color + ", bảng=" + string.Join("|", _swatchColors) + ", chọn=" + best);
        if (best >= 0) await ClickAsync($"{swatches}[{best}]");
        await Task.Delay(300);
        // Đóng bảng chọn bằng cách bấm vào ô tiêu đề
        await ClickAsync(TopTextbox);
    }

    // ───────────── Nhãn ─────────────

    private async Task AddLabelAsync(string label)
    {
        await MenuItemAsync("Add label");
        await Task.Delay(600);
        await InsertTextAsync(label);
        await Task.Delay(700);

        const string menu = "[...document.querySelectorAll('[role=menu]')].find(m=>m.querySelector('input[aria-label=\"Enter label name\"]'))";
        string esc = _json.Serialize(label);
        bool clicked = await ClickAsync($"(()=>{{const m={menu}; if(!m) return null; return [...m.querySelectorAll('[role=button],[role=menuitemcheckbox],[role=checkbox],[role=option],div')].find(e=>e.getBoundingClientRect().width>0&&e.getAttribute('aria-label')==='Create label '+{esc}) || [...m.querySelectorAll('div,span')].find(e=>e.children.length===0&&e.innerText&&e.innerText.trim()==={esc}&&!e.closest('[role=button]'))}})()");
        if (!clicked) throw new InvalidOperationException(Loc.F("Không tạo/chọn được nhãn \"{0}\".", label));
        await Task.Delay(600);

        // Đóng menu nhãn nếu còn mở (Escape chỉ đóng menu; nếu đóng luôn trình soạn thì ghi chú vẫn được lưu)
        for (int i = 0; i < 2 && await EvalAsync($"!!({menu})") == "true"; i++)
        {
            await PressKeyAsync("Escape", "Escape", 27);
            await Task.Delay(400);
        }
    }

    // ───────────── Tiện ích ─────────────

    private async Task MenuItemAsync(string text)
    {
        await RequireClickAsync(TopButton("More"), Loc.T("nút More"));
        await Task.Delay(400);
        string esc = _json.Serialize(text);
        await RequireClickAsync($"[...document.querySelectorAll('[role=menuitem]')].find(e=>e.innerText&&e.innerText.trim()==={esc})", Loc.F("mục \"{0}\"", text));
    }

    private async Task CloseEditorAsync()
    {
        const string titleVisible = "[...document.querySelectorAll('[role=button]')].some(e=>e.innerText&&e.innerText.trim()==='Close'&&e.getBoundingClientRect().width>0)";
        for (int i = 0; i < 4; i++)
        {
            await Task.Delay(300);
            if (await EvalAsync(titleVisible) != "true") return;
            await EvalAsync("(()=>{const b=[...document.querySelectorAll('[role=button]')].find(e=>e.innerText&&e.innerText.trim()==='Close'&&e.getBoundingClientRect().width>0); if(b) b.click();})()");
            await Task.Delay(500);
        }
    }

    private static string Unquote(string raw)
    {
        raw = raw ?? string.Empty;
        return raw.Length >= 2 && raw[0] == '"' ? raw.Substring(1, raw.Length - 2) : raw;
    }

    private Task<string> EvalAsync(string js) => _web.ExecuteScriptAsync(js);

    private async Task RequireClickAsync(string elementExpr, string what)
    {
        if (!await ClickAsync(elementExpr))
            throw new InvalidOperationException(Loc.F("Không tìm thấy {0} của Keep (giao diện có thể đã đổi).", what));
    }

    private async Task<bool> ClickAsync(string elementExpr)
    {
        string raw = await EvalAsync("(()=>{const e=" + elementExpr + "; if(!e) return null; const r=e.getBoundingClientRect(); return JSON.stringify([r.x+r.width/2, r.y+Math.min(r.height/2,20)]);})()");
        if (raw == "null" || string.IsNullOrEmpty(raw)) return false;
        var xy = _json.Deserialize<double[]>(_json.Deserialize<string>(raw));
        foreach (string type in new[] { "mousePressed", "mouseReleased" })
        {
            await Cdp("Input.dispatchMouseEvent", new Dictionary<string, object> { ["type"] = type, ["x"] = xy[0], ["y"] = xy[1], ["button"] = "left", ["clickCount"] = 1 });
        }
        await Task.Delay(250);
        return true;
    }

    private async Task InsertTextAsync(string text)
    {
        await Cdp("Input.insertText", new Dictionary<string, object> { ["text"] = text });
        await Task.Delay(80);
    }

    private Task PressEnterAsync() => PressKeyAsync("Enter", "Enter", 13);

    private async Task PressKeyAsync(string key, string code, int vk)
    {
        foreach (string type in new[] { "keyDown", "keyUp" })
        {
            await Cdp("Input.dispatchKeyEvent", new Dictionary<string, object> { ["type"] = type, ["key"] = key, ["code"] = code, ["windowsVirtualKeyCode"] = vk });
        }
        await Task.Delay(80);
    }

    private Task Cdp(string method, Dictionary<string, object> args) =>
        _web.CallDevToolsProtocolMethodAsync(method, _json.Serialize(args));
}
