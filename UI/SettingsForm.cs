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
    private readonly CheckBox _startOffline = new() { Text = "Mở ở chế độ Offline khi khởi động", AutoSize = true };

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        DialogKit.Setup(this, "Cài đặt", 468, 600);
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
        body.Controls.Add(offline);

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
