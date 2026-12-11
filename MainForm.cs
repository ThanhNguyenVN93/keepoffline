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

public sealed partial class MainForm : Form
{
    private readonly AppSettings _settings = LoadSettingsAndMigrate();
    private readonly List<AccountSession> _sessions = new();
    private readonly Dictionary<string, SidebarItem> _items = new();
    private AccountSession? _current;

    private readonly Panel _sidebar = new() { Dock = DockStyle.Left, Width = 264 };
    private readonly Panel _list = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Panel _sideTop = new() { Dock = DockStyle.Top, Height = 64 };
    private readonly Label _sideBrand = new() { Text = "Keep Offline", Left = 54, Top = 14, AutoSize = true, Font = new Font("Segoe UI Semibold", 12.5f) };
    private readonly Label _sideVersion = new() { Text = "v" + Services.UpdateChecker.Current.ToString(3), Left = 56, Top = 39, AutoSize = true, Font = new Font("Segoe UI", 8f) };
    private readonly Label _caption = new() { Text = Loc.T("TÀI KHOẢN"), Dock = DockStyle.Top, Height = 26, Padding = new Padding(20, 6, 0, 0), Font = new Font("Segoe UI Semibold", 8f) };
    private readonly Panel _sideBottom = new() { Dock = DockStyle.Bottom, Height = 196, Padding = new Padding(12, 8, 12, 12) };
    private readonly Panel _sideSpacer = new() { Dock = DockStyle.Top, Height = 8 };
    private readonly Panel _headerDivider = new() { Dock = DockStyle.Bottom, Height = 1 };
    private readonly Panel _content = new() { Dock = DockStyle.Fill };
    private readonly Panel _viewHost = new() { Dock = DockStyle.Fill };
    private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 56 };
    private readonly Label _title = new() { AutoSize = true, Left = 20, Top = 14, Font = new Font("Segoe UI Semibold", 12.5f) };
    private readonly StatusPill _status = new() { Top = 15 };
    private readonly FlatButton _btnSnapshot = new(Loc.T("Lưu snapshot"), primary: true);
    private readonly FlatButton _btnToggle = new(Loc.T("Bản Offline"));
    private readonly FlatButton _btnReload = new(Loc.T("Tải lại Keep"));
    private readonly ContextMenuStrip _itemMenu = new();
    private readonly Timer _syncTimer = new();
    private string _menuAccountId = string.Empty;
    private readonly LockScreen _lockScreen;
    private readonly Timer _idleTimer = new() { Interval = 15000 };
    private DateTime _lastActivity = DateTime.Now;
    private FlatButton _btnLock = null!;
    private IdleFilter? _idleFilter;
    private NotifyIcon? _tray;
    private bool _reallyExit;
    private bool _trayHintShown;

    private sealed class IdleFilter : IMessageFilter
    {
        private readonly Action _touch;
        public IdleFilter(Action touch) => _touch = touch;
        public bool PreFilterMessage(ref Message m)
        {
            // WM_KEYDOWN, WM_MOUSEMOVE, WM_LBUTTONDOWN, WM_RBUTTONDOWN, WM_MOUSEWHEEL
            if (m.Msg == 0x100 || m.Msg == 0x200 || m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x20A) _touch();
            return false;
        }
    }

    private static AppSettings LoadSettingsAndMigrate()
    {
        var s = AppSettings.Load();
        AppPaths.MigrateLegacy(s.Accounts.Select(a => a.Id));
        return s;
    }

    public MainForm()
    {
        Text = "Keep Offline";
        Width = 1240;
        Height = 780;
        MinimumSize = new Size(860, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        Theme.Apply(_settings.OfflineTheme);

        BuildSidebar();
        _lockScreen = new LockScreen(_settings);
        BuildHeader();
        BuildContextMenu();

        _content.Controls.Add(_viewHost);
        _content.Controls.Add(_header);
        Controls.Add(_content);
        Controls.Add(_sidebar);
        Controls.Add(_lockScreen);
        _lockScreen.Unlocked += () => { _sidebar.Visible = true; _content.Visible = true; _lastActivity = DateTime.Now; };
        _idleFilter = new IdleFilter(() => _lastActivity = DateTime.Now);
        Application.AddMessageFilter(_idleFilter);
        FormClosed += (_, _) => { if (_idleFilter != null) Application.RemoveMessageFilter(_idleFilter); };
        _idleTimer.Tick += (_, _) =>
        {
            if (AppLock.IsEnabled(_settings) && _settings.LockMinutes > 0 && !_lockScreen.Visible
                && (DateTime.Now - _lastActivity).TotalMinutes >= _settings.LockMinutes)
            {
                LockNow();
            }
        };
        _idleTimer.Start();
        BuildTray();
        UI.AppIcon.Apply(this);
        InitExtras();
        KeyPreview = true;
        KeyDown += async (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.L) { e.SuppressKeyPress = true; LockNow(); }
            else if (e.Control && e.KeyCode == Keys.F && !_lockScreen.Visible) { e.SuppressKeyPress = true; await OpenSearchAsync(); }
        };
        Theme.Changed += ApplyTheme;
        FormClosed += (_, _) => Theme.Changed -= ApplyTheme;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
        FormClosed += (_, _) => Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
        ApplyTheme();

        _btnSnapshot.Click += async (_, _) => { if (_current != null) await _current.SnapshotAsync(manual: true); };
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
            RefreshLockButton();
            if (AppLock.IsEnabled(_settings)) LockNow();
            var start = _sessions.FirstOrDefault(s => s.Account.Id == _settings.LastAccountId) ?? _sessions[0];
            await SelectAsync(start);
        };
    }

    // ───────────── UI dựng sẵn ─────────────

    private void BuildSidebar()
    {
        _sideTop.Controls.Add(new LogoBadge { Left = 18, Top = 18 });
        _sideTop.Controls.Add(_sideBrand);
        _sideTop.Controls.Add(_sideVersion);

        var btnAdd = new FlatButton(Loc.T("＋  Thêm tài khoản"), dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        var btnSettings = new FlatButton(Loc.T("⚙  Cài đặt"), dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        var btnSearch = new FlatButton(Loc.T("🔍  Tìm trong mọi tài khoản"), dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        var btnTransfer = new FlatButton(Loc.T("⇄  Xuất / Nhập ghi chú"), dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        btnAdd.Click += async (_, _) => await AddAccountAsync();
        btnTransfer.Click += async (_, _) => await OpenTransferAsync();
        btnSearch.Click += async (_, _) => await OpenSearchAsync();
        btnSettings.Click += (_, _) => OpenSettings();
        _btnLock = new FlatButton(Loc.T("🔒  Khóa ngay"), dark: true) { Dock = DockStyle.Top, AutoSize = false, Height = 38, Margin = Padding.Empty };
        _btnLock.Click += (_, _) => LockNow();
        _sideBottom.Controls.Add(_btnLock);
        _sideBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        _sideBottom.Controls.Add(btnSettings);
        _sideBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        _sideBottom.Controls.Add(btnTransfer);
        _sideBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        _sideBottom.Controls.Add(btnSearch);
        _sideBottom.Controls.Add(_sideSpacer);
        _sideBottom.Controls.Add(btnAdd);

        _sidebar.Controls.Add(_list);
        _sidebar.Controls.Add(_sideBottom);
        _sidebar.Controls.Add(_caption);
        _sidebar.Controls.Add(_sideTop);
    }

    private void ApplyTheme()
    {
        var p = Theme.Current;
        BackColor = p.Page;
        _sidebar.BackColor = p.Sidebar;
        _list.BackColor = p.Sidebar;
        _sideTop.BackColor = p.Sidebar;
        _sideBrand.ForeColor = p.SidebarText;
        _sideVersion.ForeColor = p.SidebarMuted;
        _caption.BackColor = p.Sidebar;
        _caption.ForeColor = p.SidebarMuted;
        _sideBottom.BackColor = p.Sidebar;
        _sideSpacer.BackColor = p.Sidebar;
        _content.BackColor = p.Page;
        _viewHost.BackColor = p.Page;
        _header.BackColor = p.Header;
        _headerDivider.BackColor = p.Line;
        _title.ForeColor = p.Text;
        Dwm.StyleTitleBar(this, p.Sidebar, p.SidebarText, p.Dark);
        foreach (var item in _items.Values) item.Invalidate();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private void BuildTray()
    {
        var menu = new ContextMenuStrip();
        // Dựng lại mỗi lần mở để phản ánh tài khoản hiện có, trạng thái khóa và tài khoản đang chọn
        Action rebuild = () =>
        {
            menu.Items.Clear();
            foreach (var sess in _sessions.ToList())
            {
                var item = new ToolStripMenuItem(sess.Account.Name) { Checked = sess == _current };
                item.Click += async (_, _) => { ShowFromTray(); await SelectAsync(sess); };   // bấm thẳng tên tài khoản = mở tài khoản đó
                item.DropDownItems.Add(Loc.T("Mở (Online)"), null, async (_, _) => { ShowFromTray(); await SelectAsync(sess); if (sess.IsOffline) sess.Toggle(); });
                item.DropDownItems.Add(Loc.T("Mở bản Offline"), null, async (_, _) => { ShowFromTray(); await SelectAsync(sess); if (!sess.IsOffline) sess.ShowOffline(); });
                var snap = item.DropDownItems.Add(Loc.T("Lưu snapshot ngay"), null, async (_, _) => await sess.SnapshotAsync(manual: true));
                snap.Enabled = sess.IsReady && !sess.IsOffline;
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.T("Sao lưu ngay"), null, async (_, _) => { ShowFromTray(); await RunBackupAsync(manual: true); });
            menu.Items.Add(Loc.T("Tìm trong mọi tài khoản"), null, async (_, _) => { ShowFromTray(); if (!_lockScreen.Visible) await OpenSearchAsync(); });
            if (AppLock.IsEnabled(_settings)) menu.Items.Add(Loc.T("Khóa ngay"), null, (_, _) => { ShowFromTray(); LockNow(); });
            menu.Items.Add(new ToolStripSeparator());
            if (_pendingUpdate != null)
            {
                var up = _pendingUpdate;
                var upItem = menu.Items.Add(Loc.F("⬆ Cập nhật lên {0}", up.Latest), null, async (_, _) => { ShowFromTray(); await RunUpdateFlowAsync(up); });
                upItem.Font = new Font(upItem.Font, FontStyle.Bold);
            }
            else menu.Items.Add(Loc.T("Kiểm tra bản mới"), null, async (_, _) => { ShowFromTray(); await CheckUpdateManualAsync(); });
            menu.Items.Add(Loc.T("Báo lỗi / góp ý"), null, (_, _) => UI.AboutDialog.Open(UI.AboutDialog.ReportUrl()));
            menu.Items.Add(Loc.T("Giới thiệu"), null, (_, _) => { ShowFromTray(); using var about = new UI.AboutDialog(); about.ShowDialog(this); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.T("Thoát hẳn"), null, (_, _) => { _reallyExit = true; Close(); });
        };
        rebuild();
        _tray = new NotifyIcon
        {
            Icon = UI.AppIcon.Icon,
            Text = "Keep Offline",
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ShowFromTray();
        // Tự hiện menu khi chuột phải để dựng lại danh sách theo trạng thái hiện tại (ContextMenuStrip gán sẵn không tự cập nhật kích thước)
        _tray.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            rebuild();
            // Không đưa cửa sổ của app lên foreground thì ContextMenuStrip hiện từ khay sẽ không tự đóng khi bấm ra ngoài
            try { SetForegroundWindow(Handle); } catch { }
            menu.Show(Cursor.Position);
        };
        FormClosed += (_, _) => { _tray.Visible = false; _tray.Dispose(); };
    }

    private void ShowFromTray()
    {
        if (_needCenter) { _needCenter = false; CenterToScreen(); }   // lần đầu sau khi khởi động ẩn (đang đặt ngoài màn hình)
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Log.Info($"Đóng cửa sổ: lý do={e.CloseReason}, thoátHẳn={_reallyExit}, khay={_settings.MinimizeToTray}");
        if (!_reallyExit && _settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            LockNow();
            Hide();
            Log.Info("Thu xuống khay hệ thống");
            if (!_trayHintShown && _tray != null)
            {
                _trayHintShown = true;
                _tray.ShowBalloonTip(3000, "Keep Offline", Loc.T("Vẫn chạy nền để đồng bộ. Chuột phải biểu tượng ở khay để thoát hẳn."), ToolTipIcon.Info);
            }
            return;
        }
        base.OnFormClosing(e);
    }

    private void LockNow()
    {
        if (!AppLock.IsEnabled(_settings)) return;
        Log.Info("Khóa app");
        _sidebar.Visible = false;
        _content.Visible = false;
        _lockScreen.ShowLock();
    }

    private void RefreshLockButton()
    {
        bool on = AppLock.IsEnabled(_settings);
        _btnLock.Visible = on;
        _sideBottom.Height = on ? 242 : 196;
    }

    private void OnSystemPreferenceChanged(object? sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category != Microsoft.Win32.UserPreferenceCategory.General || IsDisposed) return;
        BeginInvoke(new Action(() =>
        {
            if (_settings.OfflineTheme == "auto") Theme.Apply("auto");
        }));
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

        _header.Controls.Add(buttons);
        _header.Controls.Add(_headerDivider);
        _header.Controls.Add(_title);
        _header.Controls.Add(_status);
        _status.Set(Loc.T("Chưa chọn tài khoản"), StatusKind.Info);
    }

    private void BuildContextMenu()
    {
        var rename = new ToolStripMenuItem(Loc.T("Đổi tên..."));
        var folder = new ToolStripMenuItem(Loc.T("Mở thư mục dữ liệu tài khoản"));
        var history = new ToolStripMenuItem(Loc.T("Lịch sử bản sao lưu..."));
        var export = new ToolStripMenuItem(Loc.T("Xuất ra file đọc được (Markdown/JSON)..."));
        var compat = new ToolStripMenuItem(Loc.T("Kiểm tra tương thích đẩy Keep"));
        var remove = new ToolStripMenuItem(Loc.T("Xóa tài khoản..."));
        export.Click += (_, _) => ExportReadable(_menuAccountId);
        compat.Click += async (_, _) => await CheckPushCompatAsync(_menuAccountId);
        folder.Click += (_, _) =>
        {
            string dir = AppPaths.AccountDir(_menuAccountId);
            Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start("explorer.exe", dir);
        };
        history.Click += (_, _) =>
        {
            var acc = _settings.Accounts.FirstOrDefault(a => a.Id == _menuAccountId);
            if (acc == null) return;
            using var dlg = new HistoryForm(acc);
            dlg.ShowDialog(this);
            foreach (var s in _sessions) s.RefreshOfflineIfShown();
        };
        rename.Click += (_, _) => RenameAccount(_menuAccountId);
        remove.Click += (_, _) => RemoveAccount(_menuAccountId);
        _itemMenu.Items.Add(rename);
        _itemMenu.Items.Add(history);
        _itemMenu.Items.Add(export);
        _itemMenu.Items.Add(compat);
        _itemMenu.Items.Add(folder);
        _itemMenu.Items.Add(new ToolStripSeparator());
        _itemMenu.Items.Add(remove);
    }

    // ───────────── Quản lý tài khoản ─────────────

    private AccountSession AddSession(Account acc)
    {
        var session = new AccountSession(acc, _settings);
        session.Changed += OnSessionChanged;
        session.Notice += ShowNotice;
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
        string? name = PromptForm.Ask(this, Loc.T("Thêm tài khoản"), Loc.T("Tên gợi nhớ cho tài khoản (ví dụ: Cá nhân, Công việc):"), Loc.F("Tài khoản {0}", _sessions.Count + 1));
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
        string? name = PromptForm.Ask(this, Loc.T("Đổi tên tài khoản"), Loc.T("Tên mới:"), s.Account.Name);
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
            MessageBox.Show(this, Loc.T("Cần giữ lại ít nhất một tài khoản."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this,
            Loc.F("Xóa tài khoản \"{0}\"?\n\nPhiên đăng nhập và bản sao lưu ghi chú của tài khoản này sẽ bị xóa khỏi máy. Không thể hoàn tác (ghi chú trên Google Keep vẫn còn nguyên).", s.Account.Name),
            Loc.T("Xóa tài khoản"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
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
                foreach (string path in AppPaths.AllPathsOf(id))
                {
                    if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
                    else if (File.Exists(path)) File.Delete(path);
                }
                ok = true;
                Log.Info($"Đã xóa dữ liệu tài khoản {id}");
            }
            catch (Exception ex)
            {
                Log.Warn($"Xóa dữ liệu tài khoản {id} lần {i + 1} lỗi: {ex.Message}");
                await Task.Delay(700);
            }
        }
        if (!ok)
        {
            MessageBox.Show(this, Loc.T("Đã gỡ tài khoản khỏi danh sách nhưng chưa xóa hết được thư mục dữ liệu (đang bị khóa). Bạn có thể xóa thủ công trong thư mục dữ liệu ở phần Cài đặt."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async Task<int> PushToKeepAsync(string accountId, List<NoteItem> notes, Action<int, int> progress)
    {
        Log.Info($"Yêu cầu đẩy {notes.Count} ghi chú lên tài khoản {accountId}");
        var target = _sessions.FirstOrDefault(x => x.Account.Id == accountId)
            ?? throw new InvalidOperationException(Loc.T("Không tìm thấy tài khoản."));
        await SelectAsync(target);
        if (target.IsOffline) target.LoadOnline();
        int n = await target.PushNotesAsync(notes, progress);
        await target.SnapshotAsync();
        return n;
    }

    private async Task OpenSearchAsync()
    {
        using var dlg = new SearchForm(_settings.Accounts);
        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.OpenAccountId))
        {
            var target = _sessions.FirstOrDefault(x => x.Account.Id == dlg.OpenAccountId);
            if (target != null)
            {
                await SelectAsync(target);
                if (!target.IsOffline) target.ShowOffline();
            }
        }
    }

    private async Task OpenTransferAsync()
    {
        using var dlg = new TransferForm(_settings.Accounts, PushToKeepAsync);
        dlg.ShowDialog(this);
        foreach (var s in _sessions) s.RefreshOfflineIfShown();

        if (!string.IsNullOrEmpty(dlg.OpenAccountId))
        {
            var target = _sessions.FirstOrDefault(x => x.Account.Id == dlg.OpenAccountId);
            if (target != null)
            {
                await SelectAsync(target);
                if (target.IsOffline) target.LoadOnline();
            }
        }
    }

    private void OpenSettings()
    {
        string oldLang = _settings.Language;
        using var dlg = new SettingsForm(_settings);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            if (!string.Equals(oldLang, _settings.Language, StringComparison.OrdinalIgnoreCase)
                && MessageBox.Show(this, Loc.T("Mở lại app để đổi ngôn ngữ?"), "Keep Offline", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try
                {
                    // chờ bản này thoát hẳn (mutex một bản chạy) rồi mới mở bản mới
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + Application.ExecutablePath + "\"") { CreateNoWindow = true, UseShellExecute = false });
                    _reallyExit = true; Close();
                    return;
                }
                catch (Exception ex) { Log.Warn("Không tự mở lại được app: " + ex.Message); }
            }
            ApplySyncTimer();
            RefreshLockButton();
            RegisterGlobalHotkey();
            Theme.Apply(_settings.OfflineTheme);
        }
        RefreshLockButton();
        if (dlg.PendingUpdate != null) _ = RunUpdateFlowAsync(dlg.PendingUpdate);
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
        _btnToggle.Text = _current.IsOffline ? Loc.T("Về Online") : Loc.T("Bản Offline");
        _title.PerformLayout();
        _status.Left = _title.Left + TextRenderer.MeasureText(_title.Text, _title.Font).Width + 24;
    }
}
