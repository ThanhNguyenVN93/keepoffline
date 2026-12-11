using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

internal sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly CheckBox _autoSync = new() { Text = "Tự lưu snapshot sau khi Google Keep tải xong", AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
    private readonly NumericUpDown _interval = new() { Width = 72, Minimum = 0, Maximum = 1440, Margin = new Padding(0, 2, 8, 0) };
    private readonly ComboBox _theme = new() { Width = 240, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
    private readonly CheckBox _startOffline = new() { Text = "Mở ở chế độ Offline khi khởi động", AutoSize = true, Margin = new Padding(0, 10, 0, 0) };

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        DialogKit.Setup(this, "Cài đặt", 460, 420);
        var (ok, _) = DialogKit.AddFooter(this);
        ok.Click += (_, _) => Apply();

        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(24, 6, 24, 0),
            BackColor = Color.White
        };

        body.Controls.Add(DialogKit.Section("Đồng bộ"));
        body.Controls.Add(_autoSync);
        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
        row.Controls.Add(new Label { Text = "Tự đồng bộ định kỳ mỗi", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        row.Controls.Add(_interval);
        row.Controls.Add(new Label { Text = "phút (0 = tắt)", AutoSize = true, Margin = new Padding(0, 5, 0, 0) });
        body.Controls.Add(row);
        body.Controls.Add(DialogKit.Hint("Chỉ áp dụng cho các tài khoản đã mở và đang Online.", 400));

        body.Controls.Add(DialogKit.Section("Bản Offline"));
        _theme.Items.AddRange(new object[] { "Tự động theo hệ thống", "Sáng", "Tối" });
        body.Controls.Add(_theme);
        body.Controls.Add(_startOffline);

        body.Controls.Add(DialogKit.Section("Dữ liệu"));
        var open = new FlatButton("Mở thư mục dữ liệu") { Margin = new Padding(0) };
        open.Click += (_, _) =>
        {
            AppPaths.EnsureDirectories();
            Process.Start("explorer.exe", AppPaths.BaseDir);
        };
        body.Controls.Add(open);
        body.Controls.Add(DialogKit.Hint("Ghi chú được mã hóa bằng Windows DPAPI, chỉ tài khoản Windows này giải mã được.", 400));

        Controls.Add(body);
        body.BringToFront();

        _autoSync.Checked = settings.AutoSyncOnLoad;
        _interval.Value = Math.Max(0, Math.Min(1440, settings.SyncIntervalMinutes));
        _theme.SelectedIndex = settings.OfflineTheme == "light" ? 1 : settings.OfflineTheme == "dark" ? 2 : 0;
        _startOffline.Checked = settings.StartOffline;
    }

    private void Apply()
    {
        _settings.AutoSyncOnLoad = _autoSync.Checked;
        _settings.SyncIntervalMinutes = (int)_interval.Value;
        _settings.OfflineTheme = _theme.SelectedIndex == 1 ? "light" : _theme.SelectedIndex == 2 ? "dark" : "auto";
        _settings.StartOffline = _startOffline.Checked;
        _settings.Save();
    }
}
