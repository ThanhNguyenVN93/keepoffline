using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeepOffline.Services;
using KeepOffline.UI;

namespace KeepOffline;

public sealed class MainForm : Form
{
    private static readonly Color SidebarBg = Color.FromArgb(32, 33, 36);
    private static readonly Color Ink = Color.FromArgb(32, 33, 36);
    private static readonly Color Accent = Color.FromArgb(251, 188, 4);

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly List<AccountSession> _sessions = new();
    private readonly Dictionary<string, SidebarItem> _items = new();
    private AccountSession? _current;

    private readonly Panel _sidebar = new() { Dock = DockStyle.Left, Width = 264, BackColor = SidebarBg };
    private readonly Panel _list = new() { Dock = DockStyle.Fill, BackColor = SidebarBg, AutoScroll = true };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(250, 250, 250) };
    private readonly Panel _viewHost = new() { Dock = DockStyle.Fill };
    private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 56, BackColor = Color.White };
    private readonly Label _title = new() { AutoSize = true, Left = 20, Top = 14, Font = new Font("Segoe UI Semibold", 12.5f), ForeColor = Ink };
    private readonly StatusPill _status = new() { Top = 15 };
    private readonly FlatButton _btnSnapshot = new("Lưu snapshot", primary: true);
    private readonly FlatButton _btnToggle = new("Bản Offline");
    private readonly FlatButton _btnReload = new("Tải lại Keep");
    private readonly ContextMenuStrip _itemMenu = new();
    private readonly Timer _syncTimer = new();
    private string _menuAccountId = string.Empty;

    public MainForm()
    {
        Text = "Keep Offline";
        Width = 1240;
        Height = 780;
        MinimumSize = new Size(860, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        Dwm.StyleTitleBar(this, SidebarBg, Color.FromArgb(232, 234, 237), dark: true);

        BuildSidebar();
        BuildHeader();
        BuildContextMenu();

        _content.Controls.Add(_viewHost);
        _content.Controls.Add(_header);
        Controls.Add(_content);
        Controls.Add(_sidebar);

        _btnSnapshot.Click += async (_, _) => { if (_current != null) await _current.SnapshotAsync(); };
        _btnToggle.Click += (_, _) => _current?.Toggle();
        _btnReload.Click += (_, _) => _current?.LoadOnline();
        _list.Resize += (_, _) => LayoutItems();

        _syncTimer.Tick += async (_, _) =>
        {
            foreach (var s in _sessions.Where(x => x.IsReady && !x.IsOffline).ToList())
            {
                await s.SnapshotAsync();
            }
        };

        foreach (var acc in _settings.Accounts)
        {
            AddSession(acc);
        }
        LayoutItems();
        ApplySyncTimer();

        Load += async (_, _) =>
        {
            var start = _sessions.FirstOrDefault(s => s.Account.Id == _settings.LastAccountId) ?? _sessions[0];
            await SelectAsync(start);
        };
    }

    // ───────────── UI dựng sẵn ─────────────

    private void BuildSidebar()
    {
        var top = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = SidebarBg };
        var logo = new Panel { Left = 18, Top = 18, Width = 28, Height = 28, BackColor = Color.Transparent };
        logo.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var br = new SolidBrush(Accent);
            using var path = Gfx.RoundedRect(new Rectangle(0, 0, 27, 27), 8);
            e.Graphics.FillPath(br, path);
            using var f = new Font("Segoe UI Semibold", 12f);
            using var ink = new SolidBrush(Ink);
            e.Graphics.DrawString("K", f, ink, new RectangleF(0, 0, 28, 28), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
        };
        top.Controls.Add(logo);
        top.Controls.Add(new Label { Text = "Keep Offline", Left = 54, Top = 19, AutoSize = true, Font = new Font("Segoe UI Semibold", 12.5f), ForeColor = Color.FromArgb(232, 234, 237) });

        var caption = new Label
        {
            Text = "TÀI KHOẢN",
            Dock = DockStyle.Top,
            Height = 26,
            Padding = new Padding(20, 6, 0, 0),
            Font = new Font("Segoe UI Semibold", 8f),
            ForeColor = Color.FromArgb(154, 160, 166),
            BackColor = SidebarBg
        };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 104, BackColor = SidebarBg, Padding = new Padding(12, 8, 12, 12) };
        var btnAdd = new FlatButton("＋  Thêm tài khoản", dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        var btnSettings = new FlatButton("⚙  Cài đặt", dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        btnAdd.Click += async (_, _) => await AddAccountAsync();
        btnSettings.Click += (_, _) => OpenSettings();
        bottom.Controls.Add(btnSettings);
        bottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8, BackColor = SidebarBg });
        bottom.Controls.Add(btnAdd);

        _sidebar.Controls.Add(_list);
        _sidebar.Controls.Add(bottom);
        _sidebar.Controls.Add(caption);
        _sidebar.Controls.Add(top);
    }

    private void BuildHeader()
    {
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 10, 12, 0),
            BackColor = Color.Transparent
        };
        buttons.Controls.Add(_btnToggle);
        buttons.Controls.Add(_btnReload);
        buttons.Controls.Add(_btnSnapshot);

        var divider = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(224, 224, 224) };
        _header.Controls.Add(buttons);
        _header.Controls.Add(divider);
        _header.Controls.Add(_title);
        _header.Controls.Add(_status);
        _status.Set("Chưa chọn tài khoản", StatusKind.Info);
    }

    private void BuildContextMenu()
    {
        var rename = new ToolStripMenuItem("Đổi tên...");
        var remove = new ToolStripMenuItem("Xóa tài khoản...");
        rename.Click += (_, _) => RenameAccount(_menuAccountId);
        remove.Click += (_, _) => RemoveAccount(_menuAccountId);
        _itemMenu.Items.Add(rename);
        _itemMenu.Items.Add(remove);
    }

    // ───────────── Quản lý tài khoản ─────────────

    private AccountSession AddSession(Account acc)
    {
        var session = new AccountSession(acc, _settings);
        session.Changed += OnSessionChanged;
        _sessions.Add(session);
        _viewHost.Controls.Add(session.View);

        var item = new SidebarItem(acc.Id);
        item.SetInfo(acc.Name, session.SubText, session.Kind);
        item.Click += async (_, _) => await SelectAsync(session);
        item.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                _menuAccountId = acc.Id;
                _itemMenu.Show(item, e.Location);
            }
        };
        _items[acc.Id] = item;
        _list.Controls.Add(item);
        LayoutItems();
        return session;
    }

    private void LayoutItems()
    {
        int y = 4;
        int w = Math.Max(120, _list.ClientSize.Width - 16);
        foreach (var s in _sessions)
        {
            var item = _items[s.Account.Id];
            item.SetBounds(8, y, w, 56);
            y += 60;
        }
    }

    private async Task SelectAsync(AccountSession session)
    {
        _current = session;
        _settings.LastAccountId = session.Account.Id;
        _settings.Save();

        foreach (var s in _sessions)
        {
            s.View.Visible = s == session;
            _items[s.Account.Id].Selected = s == session;
        }
        session.View.BringToFront();
        RefreshHeader();
        await session.StartAsync();
    }

    private async Task AddAccountAsync()
    {
        string? name = PromptForm.Ask(this, "Thêm tài khoản", "Tên gợi nhớ cho tài khoản (ví dụ: Cá nhân, Công việc):", $"Tài khoản {_sessions.Count + 1}");
        if (name == null) return;

        var acc = new Account { Id = AppSettings.NewAccountId(), Name = name };
        _settings.Accounts.Add(acc);
        _settings.Save();
        var session = AddSession(acc);
        await SelectAsync(session);
    }

    private void RenameAccount(string id)
    {
        var s = _sessions.FirstOrDefault(x => x.Account.Id == id);
        if (s == null) return;
        string? name = PromptForm.Ask(this, "Đổi tên tài khoản", "Tên mới:", s.Account.Name);
        if (name == null) return;
        s.Account.Name = name;
        _settings.Save();
        OnSessionChanged(s);
    }

    private async void RemoveAccount(string id)
    {
        var s = _sessions.FirstOrDefault(x => x.Account.Id == id);
        if (s == null) return;
        if (_sessions.Count == 1)
        {
            MessageBox.Show(this, "Cần giữ lại ít nhất một tài khoản.", "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this,
            $"Xóa tài khoản \"{s.Account.Name}\"?\n\nPhiên đăng nhập và bản sao lưu ghi chú của tài khoản này sẽ bị xóa khỏi máy. Không thể hoàn tác (ghi chú trên Google Keep vẫn còn nguyên).",
            "Xóa tài khoản", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.Yes) return;

        bool wasCurrent = _current == s;
        _sessions.Remove(s);
        _settings.Accounts.RemoveAll(a => a.Id == id);
        _settings.Save();
        _list.Controls.Remove(_items[id]);
        _items.Remove(id);
        _viewHost.Controls.Remove(s.View);
        s.Dispose();
        LayoutItems();

        if (wasCurrent) await SelectAsync(_sessions[0]);

        // Xóa dữ liệu (tiến trình WebView2 có thể giữ khóa thêm một lúc nên thử lại vài lần)
        bool ok = false;
        for (int i = 0; i < 6 && !ok; i++)
        {
            try
            {
                string notes = AppPaths.NotesPath(id);
                if (File.Exists(notes)) File.Delete(notes);
                string profile = AppPaths.ProfileDir(id);
                if (Directory.Exists(profile)) Directory.Delete(profile, recursive: true);
                ok = true;
            }
            catch
            {
                await Task.Delay(700);
            }
        }
        if (!ok)
        {
            MessageBox.Show(this, "Đã gỡ tài khoản khỏi danh sách nhưng chưa xóa hết được thư mục dữ liệu (đang bị khóa). Bạn có thể xóa thủ công trong thư mục dữ liệu ở phần Cài đặt.", "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void OpenSettings()
    {
        using var dlg = new SettingsForm(_settings);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            ApplySyncTimer();
        }
    }

    private void ApplySyncTimer()
    {
        _syncTimer.Stop();
        if (_settings.SyncIntervalMinutes > 0)
        {
            _syncTimer.Interval = _settings.SyncIntervalMinutes * 60 * 1000;
            _syncTimer.Start();
        }
    }

    // ───────────── Cập nhật giao diện theo trạng thái ─────────────

    private void OnSessionChanged(AccountSession s)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnSessionChanged(s)));
            return;
        }
        if (_items.TryGetValue(s.Account.Id, out var item))
        {
            item.SetInfo(s.Account.Name, s.SubText, s.Kind);
        }
        if (s == _current) RefreshHeader();
    }

    private void RefreshHeader()
    {
        if (_current == null) return;
        _title.Text = _current.Account.Name;
        _status.Left = _title.Right + 14;
        _status.Set(_current.StatusText, _current.Kind);
        _btnToggle.Text = _current.IsOffline ? "Về Online" : "Bản Offline";
        _title.PerformLayout();
        _status.Left = _title.Left + TextRenderer.MeasureText(_title.Text, _title.Font).Width + 24;
    }
}
