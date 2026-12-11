using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

internal sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly CheckBox _autoSync = new() { Text = "Tự lưu snapshot sau khi Google Keep tải xong", AutoSize = true, Left = 20, Top = 54 };
    private readonly NumericUpDown _interval = new() { Left = 20, Top = 116, Width = 70, Minimum = 0, Maximum = 1440 };
    private readonly ComboBox _theme = new() { Left = 20, Top = 188, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly CheckBox _startOffline = new() { Text = "Mở ở chế độ Offline khi khởi động", AutoSize = true, Left = 20, Top = 238 };

    public SettingsForm(AppSettings settings)
    {
        _settings = settings;
        Text = "Cài đặt";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(440, 372);
        Font = new Font("Segoe UI", 9.5f);

        Controls.Add(Header("Đồng bộ", 16));
        Controls.Add(_autoSync);
        Controls.Add(new Label { Text = "Tự đồng bộ định kỳ (phút, 0 = tắt):", AutoSize = true, Left = 20, Top = 90 });
        Controls.Add(_interval);
        Controls.Add(new Label { Text = "Chỉ áp dụng cho các tài khoản đang mở và đang Online.", AutoSize = true, Left = 100, Top = 120, ForeColor = Color.Gray });

        Controls.Add(Header("Giao diện bản Offline", 150));
        _theme.Items.AddRange(new object[] { "Tự động theo hệ thống", "Sáng", "Tối" });
        Controls.Add(_theme);
        Controls.Add(_startOffline);

        Controls.Add(Header("Dữ liệu", 274));
        var open = new Button { Text = "Mở thư mục dữ liệu", Left = 20, Top = 300, Width = 160 };
        open.Click += (_, _) =>
        {
            AppPaths.EnsureDirectories();
            Process.Start("explorer.exe", AppPaths.BaseDir);
        };
        Controls.Add(open);
        Controls.Add(new Label { Text = "Ghi chú được mã hóa bằng Windows DPAPI (chỉ tài khoản Windows này giải mã được).", AutoSize = false, Left = 190, Top = 296, Width = 240, Height = 40, ForeColor = Color.Gray });

        var ok = new Button { Text = "Lưu", Left = 264, Top = 332, Width = 80, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Hủy", Left = 350, Top = 332, Width = 80, DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => Apply();
        Controls.Add(ok);
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;

        _autoSync.Checked = settings.AutoSyncOnLoad;
        _interval.Value = Math.Max(0, Math.Min(1440, settings.SyncIntervalMinutes));
        _theme.SelectedIndex = settings.OfflineTheme == "light" ? 1 : settings.OfflineTheme == "dark" ? 2 : 0;
        _startOffline.Checked = settings.StartOffline;
    }

    private static Label Header(string text, int top) => new()
    {
        Text = text,
        Left = 18,
        Top = top,
        AutoSize = true,
        Font = new Font("Segoe UI Semibold", 10.5f)
    };

    private void Apply()
    {
        _settings.AutoSyncOnLoad = _autoSync.Checked;
        _settings.SyncIntervalMinutes = (int)_interval.Value;
        _settings.OfflineTheme = _theme.SelectedIndex == 1 ? "light" : _theme.SelectedIndex == 2 ? "dark" : "auto";
        _settings.StartOffline = _startOffline.Checked;
        _settings.Save();
    }
}
