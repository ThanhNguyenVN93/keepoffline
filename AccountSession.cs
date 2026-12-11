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
            SetStatus("Vui lòng đăng nhập Google", StatusKind.Info, "Chưa đăng nhập");
        }
    }

    /// <param name="manual">true khi người dùng tự bấm: nếu số ghi chú sụt mạnh sẽ hỏi lại thay vì bỏ qua.</param>
    public async Task SnapshotAsync(bool manual = false)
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
                int oldCount = NoteCryptoStorage.LoadDecrypted(notesPath).Notes.Count(n => string.IsNullOrEmpty(n.ImportedFrom));
                if (oldCount >= 5 && notes.Count < oldCount * 0.7)
                {
                    string msg = $"Keep online chỉ đọc được {notes.Count} ghi chú, trong khi bản Offline đang có {oldCount}.";
                    Log.Warn($"[{Account.Name}] Snapshot sụt bất thường: {notes.Count}/{oldCount}");
                    bool accept = manual && MessageBox.Show(msg + "\n\nCó thể trang chưa tải hết, hoặc bạn đã xóa nhiều ghi chú.\nVẫn ghi đè bản Offline? (bản cũ vẫn được lưu trong Lịch sử)",
                        "Keep Offline", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
                    if (!accept)
                    {
                        SetStatus("Online · Bỏ qua lưu (số ghi chú sụt bất thường)", StatusKind.Online, "Online · giữ bản cũ");
                        return;
                    }
                }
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
            throw;
        }
    }

    public void Dispose()
    {
        Theme.Changed -= OnThemeChanged;
        try { View.Dispose(); } catch { }
    }
}
