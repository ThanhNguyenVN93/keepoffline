using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using KeepOffline.Services;
using KeepOffline.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace KeepOffline;

/// <summary>Một tài khoản Google Keep: WebView2 + hồ sơ trình duyệt riêng + file sao lưu mã hóa riêng.</summary>
internal sealed class AccountSession : IDisposable
{
    private const string KeepUrl = "https://keep.google.com/";

    private readonly AppSettings _settings;
    private readonly JavaScriptSerializer _serializer = new() { MaxJsonLength = int.MaxValue };
    private bool _started;
    private bool _snapshotRunning;

    public Account Account { get; }
    public WebView2 View { get; } = new() { Dock = DockStyle.Fill, Visible = false };
    public bool IsOffline { get; private set; }
    public StatusKind Kind { get; private set; } = StatusKind.Info;
    public string StatusText { get; private set; } = "Chưa mở";
    public string SubText { get; private set; } = "Chưa mở";
    public bool IsReady => View.CoreWebView2 != null;

    public event Action<AccountSession>? Changed;

    public AccountSession(Account account, AppSettings settings)
    {
        Account = account;
        _settings = settings;
        Theme.Changed += OnThemeChanged;
    }

    private void OnThemeChanged()
    {
        ApplyColorScheme();
        if (IsOffline && IsReady) ShowOffline();   // dựng lại trang Offline theo giao diện mới
    }

    /// <summary>Cho trang Keep (và mọi trang web) theo chế độ sáng/tối của app.</summary>
    private void ApplyColorScheme()
    {
        if (!IsReady) return;
        try
        {
            View.CoreWebView2.Profile.PreferredColorScheme = Theme.Mode == "light"
                ? CoreWebView2PreferredColorScheme.Light
                : Theme.Mode == "dark" ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Auto;
        }
        catch
        {
            // Runtime cũ không hỗ trợ Profile: bỏ qua
        }
    }

    private void SetStatus(string text, StatusKind kind, string? sub = null)
    {
        StatusText = text;
        Kind = kind;
        SubText = sub ?? text;
        Changed?.Invoke(this);
    }

    /// <summary>Khởi tạo WebView2 lần đầu (View phải đã nằm trong form và hiển thị).</summary>
    public async Task StartAsync()
    {
        if (_started) return;
        _started = true;

        SetStatus("Đang khởi tạo...", StatusKind.Info, "Đang khởi tạo...");
        try
        {
            AppPaths.EnsureDirectories();
            string profile = AppPaths.ProfileDir(Account.Id);
            AppPaths.EnsureHiddenDirectory(profile);

            var env = await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: profile);
            await View.EnsureCoreWebView2Async(env);
            View.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
            View.CoreWebView2.WebMessageReceived += OnWebMessage;
            ApplyColorScheme();
        }
        catch (Exception ex)
        {
            _started = false;
            Log.Error($"[{Account.Name}] Khởi tạo WebView2", ex);
            SetStatus("Lỗi khởi tạo WebView2", StatusKind.Info, "Lỗi: " + ex.Message);
            return;
        }

        if (_settings.StartOffline || !NetworkInterface.GetIsNetworkAvailable())
        {
            ShowOffline();
        }
        else
        {
            LoadOnline();
        }
    }

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        // Chỉ nhận lệnh từ trang Offline (data:), không từ trang Keep
        if (!IsOffline) return;
        string msg = e.TryGetWebMessageAsString() ?? string.Empty;
        if (!msg.StartsWith("del:", StringComparison.Ordinal)) return;
        string id = msg.Substring(4);

        var ask = MessageBox.Show(View.FindForm(),
            "Xóa ghi chú này khỏi bản sao lưu offline?\n\nChỉ xóa bản lưu trên máy; nếu ghi chú còn trên Google Keep, lần đồng bộ sau sẽ lưu lại.",
            "Xóa ghi chú offline", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (ask != DialogResult.Yes) return;
        int removed = NoteTransfer.Remove(Account.Id, new[] { id });
        Log.Info($"[{Account.Name}] Xóa {removed} ghi chú offline (từ thẻ)");
        ShowOffline();
    }

    public void LoadOnline()
    {
        if (!IsReady) return;
        IsOffline = false;
        Log.Info($"[{Account.Name}] Tải Google Keep online");
        SetStatus("Đang tải Google Keep...", StatusKind.Info, "Đang tải...");
        View.CoreWebView2.Navigate(KeepUrl);
    }

    public void ShowOffline()
    {
        if (!IsReady) return;
        IsOffline = true;
        var snapshot = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(Account.Id));
        View.CoreWebView2.NavigateToString(OfflinePageBuilder.BuildHtml(snapshot, Theme.Mode));
        Log.Info($"[{Account.Name}] Hiển thị bản Offline ({snapshot.Notes.Count} ghi chú)");
        SetStatus($"Offline · {snapshot.Notes.Count} ghi chú", StatusKind.Offline, $"Offline · {snapshot.Notes.Count} ghi chú");
    }

    /// <summary>Dựng lại trang Offline nếu đang hiển thị (sau khi dữ liệu thay đổi).</summary>
    public void RefreshOfflineIfShown()
    {
        if (IsOffline && IsReady) ShowOffline();
    }

    public void Toggle()
    {
        if (IsOffline) LoadOnline(); else ShowOffline();
    }

    private async void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        string src = View.CoreWebView2.Source ?? string.Empty;
        // Trang Offline nạp bằng NavigateToString (data:) — bỏ qua sự kiện của nó
        if (src.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;

        if (!e.IsSuccess)
        {
            ShowOffline();
            return;
        }

        if (src.StartsWith(KeepUrl, StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("Online · Google Keep", StatusKind.Online, "Online");
            if (_settings.AutoSyncOnLoad)
            {
                await Task.Delay(1500);
                await SnapshotAsync();
            }
        }
        else
        {
            SetStatus("Vui lòng đăng nhập Google", StatusKind.Info, "Chưa đăng nhập");
        }
    }

    public async Task SnapshotAsync()
    {
        if (!IsReady || IsOffline || _snapshotRunning) return;
        string url = View.CoreWebView2.Source ?? string.Empty;
        if (!url.StartsWith(KeepUrl, StringComparison.OrdinalIgnoreCase)) return;

        _snapshotRunning = true;
        try
        {
            // ExecuteScriptAsync không chờ Promise: chạy script nền rồi thăm dò kết quả
            string script = KeepScript.ExtractNotes.TrimEnd().TrimEnd(';');
            await View.CoreWebView2.ExecuteScriptAsync("window.__keepSnap = null; " + script + ".then(r => { window.__keepSnap = r; }).catch(() => { window.__keepSnap = '[]'; });");

            string? json = null;
            for (int i = 0; i < 60 && !IsOffline; i++)
            {
                await Task.Delay(500);
                string raw = await View.CoreWebView2.ExecuteScriptAsync("window.__keepSnap");
                if (raw != "null")
                {
                    json = _serializer.Deserialize<string>(raw);
                    break;
                }
            }
            if (string.IsNullOrWhiteSpace(json)) return;

            var notes = _serializer.Deserialize<List<NoteItem>>(json);
            if (notes is { Count: > 0 })
            {
                // Giữ lại các ghi chú đã chép/nhập từ tài khoản khác (trừ khi đã có bản trùng trên Keep)
                string notesPath = AppPaths.NotesPath(Account.Id);
                var onlineIds = new HashSet<string>(notes.Select(n => n.Id));
                notes.AddRange(NoteCryptoStorage.LoadDecrypted(notesPath).Notes
                    .Where(n => !string.IsNullOrEmpty(n.ImportedFrom) && !onlineIds.Contains(n.Id)));

                NoteCryptoStorage.SaveEncrypted(new NotesSnapshot
                {
                    LastSyncedUtc = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Notes = notes
                }, notesPath);
                Log.Info($"[{Account.Name}] Snapshot: lưu {notes.Count} ghi chú");
                SetStatus($"Online · Đã lưu {notes.Count} ghi chú", StatusKind.Online, $"Online · {notes.Count} ghi chú");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[{Account.Name}] Snapshot lỗi: {ex.Message}");
            // Giữ nguyên trạng thái nếu trang chưa render xong
        }
        finally
        {
            _snapshotRunning = false;
        }
    }

    /// <summary>
    /// Đẩy ghi chú lên Google Keep của tài khoản này bằng cách mô phỏng thao tác gõ vào ô "Take a note".
    /// Cần đang ở trang Keep online. Trả về số ghi chú đã tạo.
    /// </summary>
    public async Task<int> PushNotesAsync(IReadOnlyList<NoteItem> notes, Action<int, int>? progress = null)
    {
        if (!IsReady) return 0;
        var cdp = View.CoreWebView2;

        // Chờ Keep tải xong ô soạn ghi chú
        bool ready = false;
        for (int i = 0; i < 80 && !ready; i++)
        {
            string src = cdp.Source ?? string.Empty;
            if (src.StartsWith("https://keep.google.com", StringComparison.OrdinalIgnoreCase))
            {
                ready = await EvalBoolAsync("!!document.querySelector('.IZ65Hb-vIzZGf-L9AdLc-haAclf')");
            }
            if (!ready) await Task.Delay(500);
        }
        if (!ready) Log.Error($"[{Account.Name}] Đẩy Keep: trang chưa sẵn sàng");
        if (!ready) throw new InvalidOperationException("Chưa mở được trang Google Keep (kiểm tra đăng nhập/mạng).");

        Log.Info($"[{Account.Name}] Bắt đầu đẩy {notes.Count} ghi chú lên Keep");
        int done = 0;
        foreach (var note in notes)
        {
            progress?.Invoke(done, notes.Count);
            await EvalAsync("document.querySelector('.IZ65Hb-vIzZGf-L9AdLc-haAclf').click()");
            await Task.Delay(700);

            if (!string.IsNullOrEmpty(note.Title))
            {
                if (!await ClickAsync("[...document.querySelectorAll('[role=textbox][aria-label=Title]')].find(e=>e.getBoundingClientRect().width>0)"))
                    throw new InvalidOperationException("Không tìm thấy ô tiêu đề của Keep (giao diện có thể đã đổi).");
                await InsertTextAsync(note.Title);
            }

            var lines = new List<string>();
            lines.AddRange((note.Content ?? string.Empty).Replace("\r", string.Empty).Split('\n'));
            foreach (var c in note.Checklist) lines.Add((c.Checked ? "☑ " : "☐ ") + c.Text);
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);

            if (lines.Count > 0)
            {
                if (!await ClickAsync("[...document.querySelectorAll('.IZ65Hb-vIzZGf-L9AdLc-haAclf')].find(e=>e.getAttribute('contenteditable')==='true'&&e.getBoundingClientRect().width>0)"))
                    throw new InvalidOperationException("Không tìm thấy ô nội dung của Keep (giao diện có thể đã đổi).");
                for (int i = 0; i < lines.Count; i++)
                {
                    if (i > 0) await PressEnterAsync();
                    if (lines[i].Length > 0) await InsertTextAsync(lines[i]);
                }
            }

            await Task.Delay(300);
            await EvalAsync("(()=>{const b=[...document.querySelectorAll('[role=button]')].find(e=>e.innerText&&e.innerText.trim()==='Close'&&e.getBoundingClientRect().width>0); if(b) b.click();})()");
            await Task.Delay(1400);
            done++;
        }
        progress?.Invoke(done, notes.Count);
        Log.Info($"[{Account.Name}] Đẩy xong {done}/{notes.Count} ghi chú");
        return done;
    }

    private async Task<string> EvalAsync(string js) => await View.CoreWebView2.ExecuteScriptAsync(js);

    private async Task<bool> EvalBoolAsync(string js) => await EvalAsync(js) == "true";

    private async Task<bool> ClickAsync(string elementExpr)
    {
        string raw = await EvalAsync("(()=>{const e=" + elementExpr + "; if(!e) return null; const r=e.getBoundingClientRect(); return JSON.stringify([r.x+r.width/2, r.y+Math.min(r.height/2,20)]);})()");
        if (raw == "null" || string.IsNullOrEmpty(raw)) return false;
        string json = _serializer.Deserialize<string>(raw);
        var xy = _serializer.Deserialize<double[]>(json);
        foreach (string type in new[] { "mousePressed", "mouseReleased" })
        {
            string args = _serializer.Serialize(new Dictionary<string, object> { ["type"] = type, ["x"] = xy[0], ["y"] = xy[1], ["button"] = "left", ["clickCount"] = 1 });
            await View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", args);
        }
        await Task.Delay(250);
        return true;
    }

    private async Task InsertTextAsync(string text)
    {
        string args = _serializer.Serialize(new Dictionary<string, object> { ["text"] = text });
        await View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.insertText", args);
        await Task.Delay(80);
    }

    private async Task PressEnterAsync()
    {
        foreach (string type in new[] { "keyDown", "keyUp" })
        {
            string args = _serializer.Serialize(new Dictionary<string, object> { ["type"] = type, ["key"] = "Enter", ["code"] = "Enter", ["windowsVirtualKeyCode"] = 13 });
            await View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", args);
        }
        await Task.Delay(80);
    }

    public void Dispose()
    {
        Theme.Changed -= OnThemeChanged;
        try { View.Dispose(); } catch { }
    }
}
