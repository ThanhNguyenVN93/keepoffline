using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

internal sealed class SettingsForm : Form
{
    private const int CardWidth = 400;

    private readonly AppSettings _settings;
    private readonly CheckBox _autoSync = new() { Text = Loc.T("Tự lưu snapshot sau khi Google Keep tải xong"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    private readonly NumericUpDown _interval = new() { Width = 72, Minimum = 0, Maximum = 1440, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 8, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };
    private readonly SegmentedControl _lang = new("Auto", "Tiếng Việt", "English") { Margin = new Padding(0, 0, 0, 10) };
    private readonly SegmentedControl _theme = new(Loc.T("Tự động"), Loc.T("Sáng"), Loc.T("Tối")) { Margin = new Padding(0, 0, 0, 10) };
    private readonly NumericUpDown _lockMinutes = new() { Width = 72, Minimum = 0, Maximum = 1440, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 8, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };
    private readonly Label _lockState = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
    private readonly CheckBox _toTray = new() { Text = Loc.T("Đóng cửa sổ thì thu xuống khay hệ thống (vẫn đồng bộ nền)"), AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
    private readonly CheckBox _keepDeleted = new() { Text = Loc.T("Giữ ghi chú đã xóa/sửa trên Keep ở bản Offline"), AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0) };
    private readonly CheckBox _saveImages = new() { Text = Loc.T("Lưu cả ảnh đính kèm (thu nhỏ) vào bản Offline"), AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 0, 0, 4) };
    private readonly CheckBox _warnSecrets = new() { Text = Loc.T("Cảnh báo ghi chú có vẻ chứa mật khẩu/khóa/số thẻ"), AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 0, 0, 4) };
    private readonly CheckBox _checkUpdates = new() { Text = Loc.T("Tự kiểm tra bản mới trên GitHub (mỗi ngày một lần)"), AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 0, 0, 4) };
    private readonly Label _updateState = new() { AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 8, 0, 0) };
    private readonly CheckBox _notify = new() { Text = Loc.T("Hiện thông báo khi có cảnh báo quan trọng"), AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 0, 0, 4) };
    private readonly CheckBox _hotkey = new() { Text = Loc.T("Phím tắt toàn cục Ctrl+Alt+K mở/ẩn app"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    private readonly CheckBox _lockOnWin = new() { Text = Loc.T("Tự khóa app khi Windows khóa màn hình hoặc ngủ"), AutoSize = true };
    private readonly CheckBox _startWithWin = new() { Text = Loc.T("Khởi động cùng Windows (ẩn dưới khay hệ thống)"), AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
    private readonly TextBox _backupDir = new() { Width = 250, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 8, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };
    private readonly NumericUpDown _backupHours = new() { Width = 72, Minimum = 0, Maximum = 720, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 8, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };
    private readonly FlatButton _setPw = new FlatButton(Loc.T("Đặt mật khẩu…"));
    private readonly FlatButton _offPw = new FlatButton(Loc.T("Tắt khóa"));
    private readonly Label _lockHintMin = new Label { Text = Loc.T("phút không thao tác (0 = tắt)"), AutoSize = true, Margin = new Padding(0, 5, 0, 0) };
    private readonly FlatButton _bkClear = new FlatButton(Loc.T("Bỏ mật khẩu"));
    private readonly FlatButton _bkPw = new FlatButton(Loc.T("Đặt mật khẩu sao lưu…"));
    private readonly Label _backupState = new() { AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 6, 0, 0) };
    private readonly CheckBox _startOffline = new() { Text = Loc.T("Mở ở chế độ Offline khi khởi động"), AutoSize = true };

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        DialogKit.Setup(this, Loc.T("Cài đặt"), 468, 860);
        var (ok, _) = DialogKit.AddFooter(this);
        ok.Click += (_, _) => Apply();
        DialogKit.AddHeader(this, Loc.T("Cài đặt"));

        var body = DialogKit.Body();

        var sync = DialogKit.Card(Loc.T("Đồng bộ"), CardWidth);
        sync.Controls.Add(_autoSync);
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent };
        row.Controls.Add(new Label { Text = Loc.T("Tự đồng bộ định kỳ mỗi"), AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        row.Controls.Add(_interval);
        row.Controls.Add(new Label { Text = Loc.T("phút (0 = tắt)"), AutoSize = true, Margin = new Padding(0, 5, 0, 0) });
        sync.Controls.Add(row);
        sync.Controls.Add(DialogKit.Hint(Loc.T("Chỉ áp dụng cho các tài khoản đã mở và đang Online."), CardWidth - 32));
        body.Controls.Add(sync);

        var look = DialogKit.Card(Loc.T("Giao diện"), CardWidth);
        look.Controls.Add(new Label { Text = Loc.T("Áp dụng cho toàn bộ ứng dụng, trang Keep và bản Offline."), AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 0, 0, 8) });
        look.Controls.Add(_theme);
        look.Controls.Add(DialogKit.Hint(Loc.T("Tự động = theo chế độ sáng/tối của Windows."), CardWidth - 32));
        look.Controls.Add(new Label { Text = Loc.T("Ngôn ngữ (cần mở lại app)"), AutoSize = true, Margin = new Padding(0, 6, 0, 6) });
        look.Controls.Add(_lang);
        body.Controls.Add(look);

        var offline = DialogKit.Card(Loc.T("Khởi động"), CardWidth);
        offline.Controls.Add(_startOffline);
        offline.Controls.Add(_toTray);
        offline.Controls.Add(_startWithWin);
        body.Controls.Add(offline);

        var keep = DialogKit.Card(Loc.T("Ghi chú đã xóa trên Keep"), CardWidth);
        keep.Controls.Add(_keepDeleted);
        keep.Controls.Add(_saveImages);
        keep.Controls.Add(DialogKit.Hint(Loc.T("Bật: ghi chú biến mất khỏi Keep vẫn nằm ở bản Offline (mục \"Đã xóa\", có nút Khôi phục) tối đa 200 ghi chú. Sửa nội dung một ghi chú cũng để lại bản cũ ở đó. Tắt: bản Offline luôn y hệt Keep."), CardWidth - 32));
        body.Controls.Add(keep);

        var noti = DialogKit.Card(Loc.T("Thông báo & phím tắt"), CardWidth);
        noti.Controls.Add(_notify);
        noti.Controls.Add(_warnSecrets);
        noti.Controls.Add(_hotkey);
        noti.Controls.Add(_lockOnWin);
        noti.Controls.Add(DialogKit.Hint(Loc.T("Cảnh báo gồm: snapshot bị chặn do sụt giảm, sao lưu/đẩy lên Keep lỗi. Nếu Ctrl+Alt+K đã bị app khác dùng thì app tự chuyển sang Ctrl+Alt+Shift+K."), CardWidth - 32));
        body.Controls.Add(noti);

        var bk = DialogKit.Card(Loc.T("Sao lưu tự động"), CardWidth);
        var bkRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0), BackColor = Color.Transparent };
        var pick = new FlatButton(Loc.T("Chọn…")) { Margin = new Padding(0) };
        pick.Click += (_, _) =>
        {
            using var fb = new FolderBrowserDialog { Description = Loc.T("Chọn thư mục lưu bản sao lưu (OneDrive, USB...)"), SelectedPath = _backupDir.Text };
            if (fb.ShowDialog(this) == DialogResult.OK) _backupDir.Text = fb.SelectedPath;
        };
        bkRow.Controls.Add(_backupDir);
        bkRow.Controls.Add(pick);
        bk.Controls.Add(new Label { Text = Loc.T("Thư mục (để trống = thư mục mặc định trong dữ liệu app):"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
        bk.Controls.Add(bkRow);
        var bkRow2 = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 8, 0, 0), BackColor = Color.Transparent };
        bkRow2.Controls.Add(new Label { Text = Loc.T("Sao lưu mỗi"), AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        bkRow2.Controls.Add(_backupHours);
        bkRow2.Controls.Add(new Label { Text = Loc.T("giờ (0 = tắt)"), AutoSize = true, Margin = new Padding(0, 5, 12, 0) });
        var bkPw = _bkPw; bkPw.Margin = new Padding(0);
        bkPw.Click += (_, _) => SetBackupPassword();
        bk.Controls.Add(bkRow2);
        var bkBtns = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 8, 0, 0), BackColor = Color.Transparent };
        bkPw.Margin = new Padding(0, 0, 8, 0);
        bkBtns.Controls.Add(bkPw);
        _bkClear.Margin = new Padding(0);
        _bkClear.Click += (_, _) => ClearBackupPassword();
        bkBtns.Controls.Add(_bkClear);
        bk.Controls.Add(bkBtns);
        bk.Controls.Add(_backupState);
        bk.Controls.Add(DialogKit.Hint(Loc.T("Mỗi tài khoản một gói .keepoffline (mã hóa bằng mật khẩu này, mở được ở máy khác), giữ 10 bản gần nhất. Thư mục chọn bị lỗi thì tự dùng thư mục mặc định; chưa đặt mật khẩu thì lưu bản DPAPI (chỉ mở được ở Windows này)."), CardWidth - 32));
        body.Controls.Add(bk);

        var sec = DialogKit.Card(Loc.T("Bảo mật"), CardWidth);
        sec.Controls.Add(_lockState);
        var secBtns = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        var setPw = _setPw; setPw.Margin = new Padding(0, 0, 8, 0);
        var offPw = _offPw; offPw.Margin = new Padding(0);
        setPw.Click += (_, _) => SetPassword();
        offPw.Click += (_, _) => DisableLock();
        secBtns.Controls.Add(setPw);
        secBtns.Controls.Add(offPw);
        sec.Controls.Add(secBtns);
        var secRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 10, 0, 0), BackColor = Color.Transparent };
        secRow.Controls.Add(new Label { Text = Loc.T("Tự khóa sau"), AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        secRow.Controls.Add(_lockMinutes);
        secRow.Controls.Add(_lockHintMin);
        sec.Controls.Add(secRow);
        sec.Controls.Add(DialogKit.Hint(Loc.T("Nút Khóa ngay ở thanh bên khóa app tức thì. Quên mật khẩu thì không mở lại được app; khi đó xóa file settings.json trong thư mục dữ liệu (ghi chú vẫn còn)."), CardWidth - 32));
        body.Controls.Add(sec);

        var upd = DialogKit.Card(Loc.T("Cập nhật"), CardWidth);
        upd.Controls.Add(_checkUpdates);
        var updBtn = new FlatButton(Loc.T("Kiểm tra bản mới ngay")) { Margin = new Padding(0, 6, 0, 0) };
        updBtn.Click += async (_, _) => await CheckUpdateNowAsync(updBtn);
        upd.Controls.Add(updBtn);
        upd.Controls.Add(_updateState);
        var aboutRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 6, 0, 0) };
        var aboutBtn = new FlatButton(Loc.T("Giới thiệu")) { Margin = new Padding(0, 0, 8, 0) };
        aboutBtn.Click += (_, _) => { using var a = new AboutDialog(); a.ShowDialog(this); };
        var reportBtn = new FlatButton(Loc.T("Báo lỗi / góp ý")) { Margin = new Padding(0) };
        reportBtn.Click += (_, _) => AboutDialog.Open(AboutDialog.ReportUrl());
        aboutRow.Controls.Add(aboutBtn); aboutRow.Controls.Add(reportBtn);
        upd.Controls.Add(aboutRow);
        _updateState.Text = Loc.F("Phiên bản đang dùng: {0}", UpdateChecker.Current.ToString(3));
        body.Controls.Add(upd);

        var data = DialogKit.Card(Loc.T("Dữ liệu"), CardWidth);
        var open = new FlatButton(Loc.T("Mở thư mục dữ liệu")) { Margin = new Padding(0) };
        open.Click += (_, _) =>
        {
            AppPaths.EnsureDirectories();
            Process.Start("explorer.exe", AppPaths.BaseDir);
        };
        data.Controls.Add(open);
        data.Controls.Add(DialogKit.Hint(Loc.T("Ghi chú được mã hóa bằng Windows DPAPI, chỉ tài khoản Windows này giải mã được."), CardWidth - 32));
        body.Controls.Add(data);

        Controls.Add(body);
        body.BringToFront();

        _autoSync.Checked = settings.AutoSyncOnLoad;
        _interval.Value = Math.Max(0, Math.Min(1440, settings.SyncIntervalMinutes));
        _lang.SelectedIndex = settings.Language == "vi" ? 1 : settings.Language == "en" ? 2 : 0;
        _theme.SelectedIndex = settings.OfflineTheme == "light" ? 1 : settings.OfflineTheme == "dark" ? 2 : 0;
        _startOffline.Checked = settings.StartOffline;
        _toTray.Checked = settings.MinimizeToTray;
        _keepDeleted.Checked = settings.KeepDeleted;
        _notify.Checked = settings.Notify;
        _warnSecrets.Checked = settings.WarnSecrets;
        _saveImages.Checked = settings.SaveImages;
        _checkUpdates.Checked = settings.CheckUpdates;
        _hotkey.Checked = settings.HotkeyEnabled;
        _lockOnWin.Checked = settings.LockOnWindowsLock;
        _startWithWin.Checked = StartupManager.IsEnabled();
        _backupDir.Text = settings.BackupDir;
        _backupHours.Value = Math.Max(0, Math.Min(720, settings.BackupHours));
        RefreshBackupState();
        _lockMinutes.Value = Math.Max(0, Math.Min(1440, settings.LockMinutes));
        RefreshLockState();
    }

    private void RefreshBackupState()
    {
        bool has = AutoBackup.GetPassword(_settings) != null;
        _bkClear.Visible = has;
        _bkPw.Text = has ? Loc.T("Đổi mật khẩu sao lưu…") : Loc.T("Đặt mật khẩu sao lưu…");
        _backupState.Text = (has ? Loc.T("🔑 Đã đặt mật khẩu sao lưu") : Loc.T("⚠ Chưa đặt mật khẩu sao lưu"))
            + (string.IsNullOrEmpty(_settings.LastBackup) ? "" : Loc.T(" · Lần gần nhất: ") + _settings.LastBackup);
    }

    /// <summary>Đã có mật khẩu sao lưu thì phải nhập đúng mật khẩu hiện tại mới được đổi/bỏ (tránh người ngồi trước máy đang mở app gỡ mất).</summary>
    private bool ConfirmCurrentBackupPassword()
    {
        string? current = AutoBackup.GetPassword(_settings);
        if (current == null) return true;
        string? typed = PromptForm.Ask(this, Loc.T("Mật khẩu sao lưu hiện tại"), Loc.T("Nhập mật khẩu sao lưu hiện tại để tiếp tục:"), "", password: true);
        if (typed == null) return false;
        if (typed != current) { MessageBox.Show(this, Loc.T("Sai mật khẩu sao lưu hiện tại."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
        return true;
    }

    /// <summary>Bản mới người dùng chọn cập nhật từ Cài đặt; MainForm xử lý sau khi hộp thoại đóng.</summary>
    public UpdateResult? PendingUpdate { get; private set; }

    private async System.Threading.Tasks.Task CheckUpdateNowAsync(FlatButton btn)
    {
        btn.Enabled = false;
        _updateState.Text = Loc.T("Đang kiểm tra...");
        var r = await UpdateChecker.CheckAsync();
        btn.Enabled = true;
        switch (r.State)
        {
            case UpdateState.Newer:
                _updateState.Text = Loc.F("Có bản mới {0} (đang dùng {1}).", r.Latest, UpdateChecker.Current.ToString(3));
                if (MessageBox.Show(this, Loc.F("Có bản mới {0} (đang dùng {1}). Xem có gì mới và cập nhật?", r.Latest, UpdateChecker.Current.ToString(3)), "Keep Offline", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    PendingUpdate = r;
                    DialogResult = DialogResult.OK;   // lưu cài đặt rồi đóng; MainForm mở hộp thoại cập nhật
                    Close();
                }
                break;
            case UpdateState.UpToDate:
                _updateState.Text = Loc.F("Bạn đang dùng bản mới nhất ({0}).", UpdateChecker.Current.ToString(3));
                break;
            default:
                _updateState.Text = Loc.T("Không kiểm tra được (chưa có bản phát hành công khai, repo riêng tư hoặc mất mạng).");
                break;
        }
    }

    private void ClearBackupPassword()
    {
        if (!ConfirmCurrentBackupPassword()) return;
        var ok = MessageBox.Show(this, Loc.T("Bỏ mật khẩu sao lưu?\n\nTừ giờ sao lưu tự động chỉ lưu bản DPAPI (chỉ mở được trên Windows và tài khoản này). Các gói .keepoffline đã tạo vẫn mở bằng mật khẩu cũ."),
            "Keep Offline", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ok != DialogResult.Yes) return;
        _settings.BackupPasswordProtected = "";
        _settings.Save();
        RefreshBackupState();
    }

    private void SetBackupPassword()
    {
        if (!ConfirmCurrentBackupPassword()) return;
        string? pw = PromptForm.Ask(this, Loc.T("Mật khẩu sao lưu"), (AutoBackup.GetPassword(_settings) != null ? Loc.T("Nhập mật khẩu sao lưu MỚI (các gói cũ vẫn mở bằng mật khẩu cũ):") : Loc.T("Đặt mật khẩu cho các gói sao lưu (nhớ kỹ, không khôi phục được):")), "", password: true);
        if (string.IsNullOrEmpty(pw)) return;
        string? pw2 = PromptForm.Ask(this, Loc.T("Nhập lại mật khẩu"), Loc.T("Nhập lại mật khẩu để xác nhận:"), "", password: true);
        if (pw2 == null) return;
        if (pw != pw2) { MessageBox.Show(this, Loc.T("Hai lần nhập không khớp."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        AutoBackup.SetPassword(_settings, pw);
        _settings.Save();
        RefreshBackupState();
    }

    private void RefreshLockState()
    {
        bool on = AppLock.IsEnabled(_settings);
        _lockState.Text = on ? Loc.T("🔒 Khóa app: ĐANG BẬT") : Loc.T("🔓 Khóa app: đang tắt (chưa có mật khẩu)");
        _setPw.Text = on ? Loc.T("Đổi mật khẩu…") : Loc.T("Đặt mật khẩu…");
        _offPw.Visible = on;                 // chưa có mật khẩu thì không có gì để tắt
        _lockMinutes.Enabled = on;           // tự khóa chỉ có nghĩa khi đã có mật khẩu
        _lockHintMin.Text = on ? Loc.T("phút không thao tác (0 = tắt)") : Loc.T("phút (cần đặt mật khẩu trước)");
    }

    private void SetPassword()
    {
        if (AppLock.IsEnabled(_settings))
        {
            string? cur = PromptForm.Ask(this, Loc.T("Mật khẩu hiện tại"), Loc.T("Nhập mật khẩu khóa hiện tại:"), "", password: true);
            if (cur == null) return;
            if (!AppLock.Verify(_settings, cur)) { MessageBox.Show(this, Loc.T("Sai mật khẩu hiện tại."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        }
        string? pw = PromptForm.Ask(this, Loc.T("Mật khẩu khóa mới"), Loc.T("Đặt mật khẩu mới để khóa app:"), "", password: true);
        if (pw == null) return;
        string? pw2 = PromptForm.Ask(this, Loc.T("Nhập lại mật khẩu"), Loc.T("Nhập lại mật khẩu để xác nhận:"), "", password: true);
        if (pw2 == null) return;
        if (pw != pw2) { MessageBox.Show(this, Loc.T("Hai lần nhập không khớp."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        AppLock.SetPassword(_settings, pw);
        _settings.Save();
        Log.Info("Đặt/đổi mật khẩu khóa app");
        RefreshLockState();
    }

    private void DisableLock()
    {
        if (!AppLock.IsEnabled(_settings)) return;
        string? cur = PromptForm.Ask(this, Loc.T("Tắt khóa"), Loc.T("Nhập mật khẩu hiện tại để tắt khóa:"), "", password: true);
        if (cur == null) return;
        if (!AppLock.Verify(_settings, cur)) { MessageBox.Show(this, Loc.T("Sai mật khẩu."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        AppLock.Clear(_settings);
        _settings.Save();
        Log.Info("Tắt khóa app");
        RefreshLockState();
    }

    private void Apply()
    {
        _settings.AutoSyncOnLoad = _autoSync.Checked;
        _settings.SyncIntervalMinutes = (int)_interval.Value;
        _settings.Language = _lang.SelectedIndex == 1 ? "vi" : _lang.SelectedIndex == 2 ? "en" : "auto";
        _settings.OfflineTheme = _theme.SelectedIndex == 1 ? "light" : _theme.SelectedIndex == 2 ? "dark" : "auto";
        _settings.StartOffline = _startOffline.Checked;
        _settings.MinimizeToTray = _toTray.Checked;
        _settings.LockMinutes = (int)_lockMinutes.Value;
        _settings.KeepDeleted = _keepDeleted.Checked;
        _settings.Notify = _notify.Checked;
        _settings.WarnSecrets = _warnSecrets.Checked;
        _settings.SaveImages = _saveImages.Checked;
        _settings.CheckUpdates = _checkUpdates.Checked;
        _settings.HotkeyEnabled = _hotkey.Checked;
        _settings.LockOnWindowsLock = _lockOnWin.Checked;
        _settings.BackupDir = _backupDir.Text.Trim();
        _settings.BackupHours = (int)_backupHours.Value;

        if (_startWithWin.Checked != StartupManager.IsEnabled())
        {
            try
            {
                string how = StartupManager.Set(_startWithWin.Checked);
                Log.Info("Khởi động cùng Windows: " + (_startWithWin.Checked ? "bật qua " : "") + how);
            }
            catch (Exception ex)
            {
                Log.Error("Khởi động cùng Windows lỗi", ex);
                MessageBox.Show(this, Loc.T("Không bật được khởi động cùng Windows: ") + ex.Message, "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _startWithWin.Checked = false;
            }
        }
        _settings.StartWithWindows = StartupManager.IsEnabled();
        _settings.Save();
    }
}
