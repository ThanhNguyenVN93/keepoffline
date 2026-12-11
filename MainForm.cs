using System;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using KeepOffline.Services;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace KeepOffline;

public sealed class MainForm : Form
{
    private const string KeepUrl = "https://keep.google.com/";

    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private readonly ToolStrip _toolbar = new() { GripStyle = ToolStripGripStyle.Hidden, RenderMode = ToolStripRenderMode.System };
    private readonly ToolStripLabel _statusLabel = new("Đang khởi tạo...");
    private readonly ToolStripButton _btnSnapshot = new("Lưu Snapshot");
    private readonly ToolStripButton _btnOffline = new("Xem bản Offline");
    private readonly ToolStripButton _btnReconnect = new("Tải lại Keep");
    private readonly JavaScriptSerializer _serializer = new() { MaxJsonLength = int.MaxValue };

    private bool _isOfflineView;

    public MainForm()
    {
        Text = "Keep Offline";
        Width = 1180;
        Height = 760;
        StartPosition = FormStartPosition.CenterScreen;

        _btnSnapshot.Click += async (_, _) => await SnapshotNotesAsync();
        _btnOffline.Click += (_, _) => ShowOfflineView();
        _btnReconnect.Click += (_, _) => LoadKeepOnline();

        _toolbar.Items.Add(_statusLabel);
        _toolbar.Items.Add(new ToolStripSeparator());
        _toolbar.Items.Add(_btnSnapshot);
        _toolbar.Items.Add(_btnOffline);
        _toolbar.Items.Add(_btnReconnect);

        Controls.Add(_webView);
        Controls.Add(_toolbar);

        Load += async (_, _) => await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        AppPaths.EnsureDirectories();

        var env = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: AppPaths.WebViewProfileDir);

        await _webView.EnsureCoreWebView2Async(env);
        _webView.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;

        if (NetworkInterface.GetIsNetworkAvailable())
        {
            LoadKeepOnline();
        }
        else
        {
            ShowOfflineView();
        }
    }

    private void LoadKeepOnline()
    {
        if (_webView.CoreWebView2 == null)
        {
            return;
        }

        _isOfflineView = false;
        _statusLabel.Text = "Đang tải Google Keep...";
        _webView.CoreWebView2.Navigate(KeepUrl);
    }

    private void ShowOfflineView()
    {
        if (_webView.CoreWebView2 == null)
        {
            return;
        }

        _isOfflineView = true;
        var snapshot = NoteCryptoStorage.LoadDecrypted();
        string html = OfflinePageBuilder.BuildHtml(snapshot);
        _webView.CoreWebView2.NavigateToString(html);
        _statusLabel.Text = $"Chế độ Offline ({snapshot.Notes.Count} ghi chú)";
        _statusLabel.ForeColor = Color.DarkGoldenrod;
    }

    private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_isOfflineView)
        {
            return;
        }

        if (!e.IsSuccess)
        {
            ShowOfflineView();
            return;
        }

        string currentUrl = _webView.CoreWebView2.Source ?? string.Empty;
        if (currentUrl.StartsWith(KeepUrl, StringComparison.OrdinalIgnoreCase))
        {
            _statusLabel.Text = "Online • Google Keep";
            _statusLabel.ForeColor = Color.ForestGreen;
            await Task.Delay(1500);
            await SnapshotNotesAsync();
        }
        else
        {
            _statusLabel.Text = "Vui lòng đăng nhập tài khoản Google";
            _statusLabel.ForeColor = Color.SteelBlue;
        }
    }

    private async Task SnapshotNotesAsync()
    {
        if (_webView.CoreWebView2 == null || _isOfflineView)
        {
            return;
        }

        string currentUrl = _webView.CoreWebView2.Source ?? string.Empty;
        if (!currentUrl.StartsWith(KeepUrl, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Khung trích xuất DOM cơ bản từ keep.google.com — có thể tinh chỉnh selector khi kiểm thử thực tế
        const string script = """
            (() => {
              const cards = Array.from(document.querySelectorAll('[role="listitem"]'));
              const notes = [];
              for (const card of cards) {
                const text = (card.innerText || '').trim();
                if (!text) continue;
                const lines = text.split('\n').map(s => s.trim()).filter(Boolean);
                notes.push({
                  Id: String(notes.length + 1),
                  Title: lines[0] || '',
                  Content: lines.slice(1).join('\n'),
                  Checklist: [],
                  Color: getComputedStyle(card).backgroundColor || '#ffffff',
                  Labels: [],
                  IsPinned: false
                });
              }
              return JSON.stringify(notes);
            })();
            """;

        try
        {
            string rawResult = await _webView.CoreWebView2.ExecuteScriptAsync(script);
            string? unescapedJson = _serializer.Deserialize<string>(rawResult);
            if (string.IsNullOrWhiteSpace(unescapedJson))
            {
                return;
            }

            var notes = _serializer.Deserialize<System.Collections.Generic.List<NoteItem>>(unescapedJson);
            if (notes is { Count: > 0 })
            {
                var snapshot = new NotesSnapshot
                {
                    LastSyncedUtc = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Notes = notes
                };
                NoteCryptoStorage.SaveEncrypted(snapshot);
                _statusLabel.Text = $"Online • Đã lưu {notes.Count} ghi chú";
            }
        }
        catch
        {
            // Giữ nguyên trạng thái UI nếu trang chưa render xong
        }
    }
}
