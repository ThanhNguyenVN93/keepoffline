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
    public string StatusText { get; private set; } = Loc.T("Chưa mở");
    public string SubText { get; private set; } = Loc.T("Chưa mở");
    public bool IsReady => View.CoreWebView2 != null;

    public event Action<AccountSession>? Changed;

    /// <summary>Cảnh báo quan trọng (tiêu đề, nội dung) để MainForm hiện thông báo khay.</summary>
    public event Action<string, string>? Notice;
    private bool _failNotified;
    private bool _pushing;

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

        SetStatus(Loc.T("Đang khởi tạo..."), StatusKind.Info, Loc.T("Đang khởi tạo..."));
        try
        {
            AppPaths.EnsureDirectories();
            string profile = AppPaths.ProfileDir(Account.Id);
            AppPaths.EnsureHiddenDirectory(profile);

            // Dự phòng: khởi tạo bị hủy giữa chừng (handle cửa sổ bị tạo lại...) thì thử lại vài lần
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    var env = await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: profile);
                    await View.EnsureCoreWebView2Async(env);
                    break;
                }
                catch (Exception ex) when (attempt < 3 && View.CoreWebView2 == null)
                {
                    Log.Warn($"[{Account.Name}] Khởi tạo WebView2 lần {attempt} lỗi ({ex.Message}), thử lại");
                    await Task.Delay(1500);
                }
            }
            View.CoreWebView2.NavigationCompleted += OnNavigationCompleted;
            View.CoreWebView2.WebMessageReceived += OnWebMessage;
            ApplyColorScheme();
        }
        catch (Exception ex)
        {
            _started = false;
            Log.Error($"[{Account.Name}] Khởi tạo WebView2", ex);
            SetStatus(Loc.T("Lỗi khởi tạo WebView2"), StatusKind.Info, Loc.T("Lỗi: ") + ex.Message);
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
        if (msg.StartsWith("pushback:", StringComparison.Ordinal))
        {
            _ = RestoreToKeepAsync(msg.Substring(9));
            return;
        }
        if (msg.StartsWith("restore:", StringComparison.Ordinal))
        {
            int n = NoteTransfer.Restore(Account.Id, msg.Substring(8));
            Log.Info($"[{Account.Name}] Khôi phục {n} ghi chú đã xóa trên Keep (giữ lại ở bản Offline)");
            ShowOffline();
            return;
        }
        if (!msg.StartsWith("del:", StringComparison.Ordinal)) return;
        string id = msg.Substring(4);

        var ask = MessageBox.Show(View.FindForm(),
            Loc.T("Xóa ghi chú này khỏi bản sao lưu offline?\n\nChỉ xóa bản lưu trên máy; nếu ghi chú còn trên Google Keep, lần đồng bộ sau sẽ lưu lại."),
            Loc.T("Xóa ghi chú offline"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (ask != DialogResult.Yes) return;
        int removed = NoteTransfer.Remove(Account.Id, new[] { id });
        Log.Info($"[{Account.Name}] Xóa {removed} ghi chú offline (từ thẻ)");
        ShowOffline();
    }

    /// <summary>Tạo lại một ghi chú "đã xóa trên Keep" lên Google Keep rồi gỡ nó khỏi mục đã xóa (snapshot sau sẽ lấy bản mới từ Keep). Lỗi thì giữ nguyên ghi chú và quay về bản Offline.</summary>
    private async Task RestoreToKeepAsync(string id)
    {
        if (_pushing) return;
        var note = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(Account.Id)).Notes.FirstOrDefault(n => n.Id == id && n.DeletedOnKeep);
        if (note == null) return;

        var ask = MessageBox.Show(View.FindForm(),
            Loc.T("Tạo lại ghi chú này trên Google Keep?\n\nApp sẽ chuyển sang Online và tự thao tác (đừng bấm chuột/bàn phím trong lúc chạy, khoảng vài chục giây)."),
            Loc.T("Khôi phục lên Keep"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ask != DialogResult.Yes) return;

        _pushing = true;
        bool ok = false;
        try
        {
            LoadOnline();
            int n = await PushNotesAsync(new[] { note });
            if (n == 1)
            {
                _pushing = false;
                // Keep lưu ghi chú chậm sau khi đóng editor: chụp snapshot lặp lại tới khi thấy ghi chú xuất hiện.
                // Không gỡ bản "đã xóa" thủ công: khi Keep đã có ghi chú, snapshot tự chuyển nó thành ghi chú thường.
                for (int i = 0; i < 6 && !ok; i++)
                {
                    await Task.Delay(i == 0 ? 3000 : 4000);
                    await SnapshotAsync();
                    ok = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(Account.Id)).Notes
                        .Any(x => !x.DeletedOnKeep && (x.Id == id || (x.Title == note.Title && x.Content == note.Content)));
                }
                if (ok) Log.Info($"[{Account.Name}] Khôi phục lên Keep thành công, ghi chú đã có lại trên Keep");
                else Log.Warn($"[{Account.Name}] Đã đẩy nhưng chưa thấy ghi chú trên Keep, vẫn giữ trong mục đã xóa");
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[{Account.Name}] Khôi phục lên Keep lỗi: {ex.Message}");
            MessageBox.Show(View.FindForm(), Loc.T("Không tạo lại được trên Keep: ") + ex.Message + Loc.T("\n\nGhi chú vẫn còn trong mục \"Đã xóa\" của bản Offline, bạn có thể thử lại hoặc bấm \"Khôi phục\" để giữ nó ở bản Offline."),
                Loc.T("Khôi phục lên Keep"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _pushing = false;
        }

        if (!ok) ShowOffline();   // dự phòng: về lại bản Offline để không kẹt ở trang Keep đang dở
    }

    public void LoadOnline()
    {
        if (!IsReady) return;
        IsOffline = false;
        Log.Info($"[{Account.Name}] Tải Google Keep online");
        SetStatus(Loc.T("Đang tải Google Keep..."), StatusKind.Info, Loc.T("Đang tải..."));
        View.CoreWebView2.Navigate(KeepUrl);
    }

    public void ShowOffline()
    {
        if (!IsReady) return;
        IsOffline = true;
        var snapshot = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(Account.Id));
        View.CoreWebView2.NavigateToString(OfflinePageBuilder.BuildHtml(snapshot, Theme.Mode));
        Log.Info($"[{Account.Name}] Hiển thị bản Offline ({snapshot.Notes.Count} ghi chú)");
        SetStatus(Loc.F("Offline · {0} ghi chú", snapshot.Notes.Count), StatusKind.Offline, Loc.F("Offline · {0} ghi chú", snapshot.Notes.Count));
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
        // NavigateToString thực tế báo Source = about:blank
        if (IsOffline && src.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return;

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
            SetStatus(Loc.T("Vui lòng đăng nhập Google"), StatusKind.Info, Loc.T("Chưa đăng nhập"));
        }
    }

    /// <param name="manual">true khi người dùng tự bấm: nếu số ghi chú sụt mạnh sẽ hỏi lại thay vì bỏ qua.</param>
    public async Task SnapshotAsync(bool manual = false)
    {
        if (!IsReady || IsOffline || _snapshotRunning || _pushing) return;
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
                var oldNotes = NoteCryptoStorage.LoadDecrypted(notesPath).Notes;
                if (_settings.SaveImages && notes.Any(n => n.ImageUrls.Count > 0))
                    await ImageFetcher.AttachAsync(View.CoreWebView2, notes, oldNotes);
                int oldCount = SnapshotMerge.ActiveCount(oldNotes);
                if (SnapshotMerge.IsSuspiciousDrop(oldCount, notes.Count))
                {
                    string msg = Loc.F("Keep online chỉ đọc được {0} ghi chú, trong khi bản Offline đang có {1}.", notes.Count, oldCount);
                    Log.Warn($"[{Account.Name}] Snapshot sụt bất thường: {notes.Count}/{oldCount}");
                    bool accept = manual && MessageBox.Show(msg + Loc.T("\n\nCó thể trang chưa tải hết, hoặc bạn đã xóa nhiều ghi chú.\nVẫn ghi đè bản Offline? (bản cũ vẫn được lưu trong Lịch sử)"),
                        "Keep Offline", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
                    if (!accept)
                    {
                        if (!manual) Notice?.Invoke(Loc.T("Keep Offline - đã giữ bản cũ"), Loc.F("{0}: Keep chỉ đọc được {1}/{2} ghi chú nên không ghi đè. Mở app và bấm Lưu snapshot nếu bạn thật sự đã xóa.", Account.Name, notes.Count, oldCount));
                        SetStatus(Loc.T("Online · Bỏ qua lưu (số ghi chú sụt bất thường)"), StatusKind.Online, Loc.T("Online · giữ bản cũ"));
                        return;
                    }
                }
                string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                var merged = SnapshotMerge.Apply(notes, oldNotes, _settings.KeepDeleted, now);

                NoteCryptoStorage.SaveEncrypted(new NotesSnapshot { LastSyncedUtc = now, Notes = merged }, notesPath);
                int active = merged.Count(n => !n.DeletedOnKeep);
                int kept = merged.Count - active;
                Log.Info($"[{Account.Name}] Snapshot: lưu {active} ghi chú" + (kept > 0 ? $" (+{kept} đã xóa trên Keep)" : ""));
                SetStatus(Loc.F("Online · Đã lưu {0} ghi chú", active), StatusKind.Online, Loc.F("Online · {0} ghi chú", active));
                _failNotified = false;

                if (_settings.WarnSecrets && oldNotes.Count > 0)
                {
                    var known = new HashSet<string>(oldNotes.Select(o => o.Id));
                    int fresh = merged.Count(n => !known.Contains(n.Id) && SecretScanner.IsSensitive(n));
                    if (fresh > 0)
                    {
                        Log.Info($"[{Account.Name}] Phát hiện {fresh} ghi chú mới có vẻ chứa mật khẩu/khóa/số thẻ");
                        Notice?.Invoke(Loc.T("Keep Offline - ghi chú nhạy cảm"), Loc.F("{0}: có {1} ghi chú mới trông như chứa mật khẩu/khóa/số thẻ. Cân nhắc chuyển sang trình quản lý mật khẩu (lọc 🔑 ở bản Offline).", Account.Name, fresh));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[{Account.Name}] Snapshot lỗi: {ex.Message}");
            if (manual && !_failNotified) { _failNotified = true; Notice?.Invoke(Loc.T("Keep Offline - lưu snapshot lỗi"), $"{Account.Name}: {ex.Message}"); }
            // Giữ nguyên trạng thái nếu trang chưa render xong
        }
        finally
        {
            _snapshotRunning = false;
        }
    }

    /// <summary>Đẩy ghi chú lên Google Keep của tài khoản này (điều khiển giao diện web). Trả về số ghi chú đã tạo.</summary>
    public async Task<int> PushNotesAsync(IReadOnlyList<NoteItem> notes, Action<int, int>? progress = null)
    {
        if (!IsReady) return 0;
        Log.Info($"[{Account.Name}] Bắt đầu đẩy {notes.Count} ghi chú lên Keep");
        try
        {
            int n = await new KeepPusher(View.CoreWebView2).PushAsync(notes, progress);
            Log.Info($"[{Account.Name}] Đẩy xong {n}/{notes.Count} ghi chú");
            return n;
        }
        catch (Exception ex)
        {
            Log.Error($"[{Account.Name}] Đẩy Keep lỗi", ex);
            Notice?.Invoke(Loc.T("Keep Offline - đẩy lên Keep lỗi"), Loc.F("{0}: {1}. Giao diện Keep có thể đã đổi; dùng \"Kiểm tra tương thích đẩy Keep\" trong menu tài khoản.", Account.Name, ex.Message));
            throw;
        }
    }

    public void Dispose()
    {
        Theme.Changed -= OnThemeChanged;
        try { View.Dispose(); } catch { }
    }
}
