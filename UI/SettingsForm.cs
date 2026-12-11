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
    private readonly CheckBox _autoSync = new() { Text = "Tự lưu snapshot sau khi Google Keep tải xong", AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    private readonly NumericUpDown _interval = new() { Width = 72, Minimum = 0, Maximum = 1440, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 8, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };
    private readonly SegmentedControl _theme = new("Tự động", "Sáng", "Tối") { Margin = new Padding(0, 0, 0, 10) };
    private readonly NumericUpDown _lockMinutes = new() { Width = 72, Minimum = 0, Maximum = 1440, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 8, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };
    private readonly Label _lockState = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
    private readonly CheckBox _toTray = new() { Text = "Đóng cửa sổ thì thu xuống khay hệ thống (vẫn đồng bộ nền)", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
    private readonly CheckBox _startOffline = new() { Text = "Mở ở chế độ Offline khi khởi động", AutoSize = true };

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        DialogKit.Setup(this, "Cài đặt", 468, 740);
        var (ok, _) = DialogKit.AddFooter(this);
        ok.Click += (_, _) => Apply();
        DialogKit.AddHeader(this, "Cài đặt");

        var body = DialogKit.Body();

        var sync = DialogKit.Card("Đồng bộ", CardWidth);
        sync.Controls.Add(_autoSync);
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent };
        row.Controls.Add(new Label { Text = "Tự đồng bộ định kỳ mỗi", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        row.Controls.Add(_interval);
        row.Controls.Add(new Label { Text = "phút (0 = tắt)", AutoSize = true, Margin = new Padding(0, 5, 0, 0) });
        sync.Controls.Add(row);
        sync.Controls.Add(DialogKit.Hint("Chỉ áp dụng cho các tài khoản đã mở và đang Online.", CardWidth - 32));
        body.Controls.Add(sync);

        var look = DialogKit.Card("Giao diện", CardWidth);
        look.Controls.Add(new Label { Text = "Áp dụng cho toàn bộ ứng dụng, trang Keep và bản Offline.", AutoSize = true, MaximumSize = new Size(CardWidth - 32, 0), Margin = new Padding(0, 0, 0, 8) });
        look.Controls.Add(_theme);
        look.Controls.Add(DialogKit.Hint("Tự động = theo chế độ sáng/tối của Windows.", CardWidth - 32));
        body.Controls.Add(look);

        var offline = DialogKit.Card("Khởi động", CardWidth);
        offline.Controls.Add(_startOffline);
        offline.Controls.Add(_toTray);
        body.Controls.Add(offline);

        var sec = DialogKit.Card("Bảo mật", CardWidth);
        sec.Controls.Add(_lockState);
        var secBtns = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        var setPw = new FlatButton("Đặt / đổi mật khẩu…") { Margin = new Padding(0, 0, 8, 0) };
        var offPw = new FlatButton("Tắt khóa") { Margin = new Padding(0) };
        setPw.Click += (_, _) => SetPassword();
        offPw.Click += (_, _) => DisableLock();
        secBtns.Controls.Add(setPw);
        secBtns.Controls.Add(offPw);
        sec.Controls.Add(secBtns);
        var secRow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 10, 0, 0), BackColor = Color.Transparent };
        secRow.Controls.Add(new Label { Text = "Tự khóa sau", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        secRow.Controls.Add(_lockMinutes);
        secRow.Controls.Add(new Label { Text = "phút không thao tác (0 = tắt)", AutoSize = true, Margin = new Padding(0, 5, 0, 0) });
        sec.Controls.Add(secRow);
        sec.Controls.Add(DialogKit.Hint("Nút Khóa ngay ở thanh bên khóa app tức thì. Quên mật khẩu thì không mở lại được app; khi đó xóa file settings.json trong thư mục dữ liệu (ghi chú vẫn còn).", CardWidth - 32));
        body.Controls.Add(sec);

        var data = DialogKit.Card("Dữ liệu", CardWidth);
        var open = new FlatButton("Mở thư mục dữ liệu") { Margin = new Padding(0) };
        open.Click += (_, _) =>
        {
            AppPaths.EnsureDirectories();
            Process.Start("explorer.exe", AppPaths.BaseDir);
        };
        data.Controls.Add(open);
        data.Controls.Add(DialogKit.Hint("Ghi chú được mã hóa bằng Windows DPAPI, chỉ tài khoản Windows này giải mã được.", CardWidth - 32));
        body.Controls.Add(data);

        Controls.Add(body);
        body.BringToFront();

        _autoSync.Checked = settings.AutoSyncOnLoad;
        _interval.Value = Math.Max(0, Math.Min(1440, settings.SyncIntervalMinutes));
        _theme.SelectedIndex = settings.OfflineTheme == "light" ? 1 : settings.OfflineTheme == "dark" ? 2 : 0;
        _startOffline.Checked = settings.StartOffline;
        _toTray.Checked = settings.MinimizeToTray;
        _lockMinutes.Value = Math.Max(0, Math.Min(1440, settings.LockMinutes));
        RefreshLockState();
    }

    private void RefreshLockState() =>
        _lockState.Text = AppLock.IsEnabled(_settings) ? "🔒 Khóa app: ĐANG BẬT" : "🔓 Khóa app: đang tắt";

    private void SetPassword()
    {
        if (AppLock.IsEnabled(_settings))
        {
            string? cur = PromptForm.Ask(this, "Mật khẩu hiện tại", "Nhập mật khẩu khóa hiện tại:", "", password: true);
            if (cur == null) return;
            if (!AppLock.Verify(_settings, cur)) { MessageBox.Show(this, "Sai mật khẩu hiện tại.", "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        }
        string? pw = PromptForm.Ask(this, "Mật khẩu khóa mới", "Đặt mật khẩu mới để khóa app:", "", password: true);
        if (pw == null) return;
        string? pw2 = PromptForm.Ask(this, "Nhập lại mật khẩu", "Nhập lại mật khẩu để xác nhận:", "", password: true);
        if (pw2 == null) return;
        if (pw != pw2) { MessageBox.Show(this, "Hai lần nhập không khớp.", "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        AppLock.SetPassword(_settings, pw);
        _settings.Save();
        Log.Info("Đặt/đổi mật khẩu khóa app");
        RefreshLockState();
    }

    private void DisableLock()
    {
        if (!AppLock.IsEnabled(_settings)) return;
        string? cur = PromptForm.Ask(this, "Tắt khóa", "Nhập mật khẩu hiện tại để tắt khóa:", "", password: true);
        if (cur == null) return;
        if (!AppLock.Verify(_settings, cur)) { MessageBox.Show(this, "Sai mật khẩu.", "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        AppLock.Clear(_settings);
        _settings.Save();
        Log.Info("Tắt khóa app");
        RefreshLockState();
    }

    private void Apply()
    {
        _settings.AutoSyncOnLoad = _autoSync.Checked;
        _settings.SyncIntervalMinutes = (int)_interval.Value;
        _settings.OfflineTheme = _theme.SelectedIndex == 1 ? "light" : _theme.SelectedIndex == 2 ? "dark" : "auto";
        _settings.StartOffline = _startOffline.Checked;
        _settings.MinimizeToTray = _toTray.Checked;
        _settings.LockMinutes = (int)_lockMinutes.Value;
        _settings.Save();
    }
}
