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

    private static readonly Color Accent = Color.FromArgb(251, 188, 4);
    private static readonly Color Ink = Color.FromArgb(32, 33, 36);
    private static readonly Color Muted = Color.FromArgb(95, 99, 104);
    private static readonly Color Surface = Color.FromArgb(250, 250, 250);

    private readonly WebView2 _webView = new() { Dock = DockStyle.Fill };
    private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 56, BackColor = Color.White };
    private readonly StatusPill _status = new();
    private readonly FlatButton _btnSnapshot = new("Lưu snapshot", primary: true);
    private readonly FlatButton _btnOffline = new("Bản Offline");
    private readonly FlatButton _btnReconnect = new("Tải lại Keep");
    private readonly JavaScriptSerializer _serializer = new() { MaxJsonLength = int.MaxValue };

    private bool _isOfflineView;

    public MainForm()
    {
        Text = "Keep Offline";
        Width = 1180;
        Height = 760;
        MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Surface;

        _btnSnapshot.Click += async (_, _) => await SnapshotNotesAsync();
        _btnOffline.Click += (_, _) => ShowOfflineView();
        _btnReconnect.Click += (_, _) => LoadKeepOnline();

        BuildHeader();

        Controls.Add(_webView);
        Controls.Add(_header);

        SetStatus("Đang khởi tạo...", StatusKind.Info);
        Load += async (_, _) => await InitializeAsync();
    }

    private void BuildHeader()
    {
        var logo = new Panel { Left = 18, Top = 14, Width = 28, Height = 28, BackColor = Color.Transparent };
        logo.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var br = new SolidBrush(Accent);
            using var path = RoundedRect(new Rectangle(0, 0, 27, 27), 8);
            e.Graphics.FillPath(br, path);
            using var f = new Font("Segoe UI Semibold", 12f);
            using var ink = new SolidBrush(Ink);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            e.Graphics.DrawString("K", f, ink, new RectangleF(0, 0, 28, 28), sf);
        };

        var title = new Label
        {
            Text = "Keep Offline",
            Left = 54,
            Top = 15,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 12.5f),
            ForeColor = Ink
        };

        _status.Left = 180;
        _status.Top = 15;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 10, 12, 0),
            BackColor = Color.Transparent
        };
        buttons.Controls.Add(_btnOffline);
        buttons.Controls.Add(_btnReconnect);
        buttons.Controls.Add(_btnSnapshot);

        var divider = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(224, 224, 224) };

        _header.Controls.Add(buttons);
        _header.Controls.Add(divider);
        _header.Controls.Add(logo);
        _header.Controls.Add(title);
        _header.Controls.Add(_status);
    }

    private void SetStatus(string text, StatusKind kind) => _status.Set(text, kind);

    internal static System.Drawing.Drawing2D.GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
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
        SetStatus("Đang tải Google Keep...", StatusKind.Info);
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
        SetStatus($"Offline · {snapshot.Notes.Count} ghi chú", StatusKind.Offline);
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
            SetStatus("Online · Google Keep", StatusKind.Online);
            await Task.Delay(1500);
            await SnapshotNotesAsync();
        }
        else
        {
            SetStatus("Vui lòng đăng nhập Google", StatusKind.Info);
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
                SetStatus($"Online · Đã lưu {notes.Count} ghi chú", StatusKind.Online);
            }
        }
        catch
        {
            // Giữ nguyên trạng thái UI nếu trang chưa render xong
        }
    }
}

internal enum StatusKind { Info, Online, Offline }

internal sealed class StatusPill : Control
{
    private string _text = string.Empty;
    private Color _fg = Color.FromArgb(26, 115, 232);
    private Color _bg = Color.FromArgb(232, 240, 254);

    public StatusPill()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI Semibold", 9f);
        Height = 26;
    }

    public void Set(string text, StatusKind kind)
    {
        _text = text;
        (_fg, _bg) = kind switch
        {
            StatusKind.Online => (Color.FromArgb(19, 115, 51), Color.FromArgb(230, 244, 234)),
            StatusKind.Offline => (Color.FromArgb(176, 96, 0), Color.FromArgb(254, 247, 224)),
            _ => (Color.FromArgb(26, 115, 232), Color.FromArgb(232, 240, 254))
        };
        Width = TextRenderer.MeasureText(text, Font).Width + 34;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = MainForm.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2);
        using var bg = new SolidBrush(_bg);
        e.Graphics.FillPath(bg, path);
        using var dot = new SolidBrush(_fg);
        e.Graphics.FillEllipse(dot, 11, Height / 2 - 3, 7, 7);
        TextRenderer.DrawText(e.Graphics, _text, Font, new Rectangle(22, 0, Width - 22, Height), _fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

internal sealed class FlatButton : Button
{
    public FlatButton(string text, bool primary = false)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.5f);
        Height = 34;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(10, 0, 10, 0);
        Margin = new Padding(6, 0, 0, 0);
        UseVisualStyleBackColor = false;
        FlatAppearance.BorderSize = primary ? 0 : 1;
        FlatAppearance.BorderColor = Color.FromArgb(218, 220, 224);
        BackColor = primary ? Color.FromArgb(251, 188, 4) : Color.White;
        ForeColor = Color.FromArgb(32, 33, 36);
        FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(249, 171, 0) : Color.FromArgb(241, 243, 244);
        FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(234, 160, 0) : Color.FromArgb(232, 234, 237);
    }
}
