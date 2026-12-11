using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

/// <summary>Giới thiệu app + đường dẫn báo lỗi về trang Issues của repo.</summary>
internal sealed class AboutDialog : Form
{
    public const string RepoUrl = "https://github.com/" + UpdateChecker.Repo;
    public const string IssuesUrl = RepoUrl + "/issues";

    public AboutDialog()
    {
        var p = Theme.Current;
        DialogKit.Setup(this, Loc.T("Giới thiệu"), 520, 340);
        DialogKit.AddHeader(this, "Keep Offline");
        var (ok, cancel) = DialogKit.AddFooter(this, Loc.T("Đóng"));
        cancel.Visible = false;

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 8) };
        var ver = new Label { Dock = DockStyle.Top, Height = 28, ForeColor = p.Text, Font = new Font("Segoe UI Semibold", 11f), Text = Loc.F("Phiên bản {0}", UpdateChecker.Current.ToString(3)) };
        var desc = new Label { Dock = DockStyle.Top, Height = 44, ForeColor = p.Muted, Text = Loc.T("Chạy Google Keep online và sao lưu ghi chú offline, mã hóa DPAPI, chỉ xem. Mã nguồn mở.") };

        // Ba nút đều nhau trên một hàng
        var row = new TableLayoutPanel { Dock = DockStyle.Top, Height = 42, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, 4, 0, 0) };
        for (int c = 0; c < 3; c++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
        FlatButton Btn(string text, Action act, int col)
        {
            var b = new FlatButton(text) { Dock = DockStyle.Fill, AutoSize = false, Margin = new Padding(col == 0 ? 0 : 4, 0, col == 2 ? 0 : 4, 0) };
            b.Click += (_, _) => act();
            row.Controls.Add(b, col, 0);
            return b;
        }
        Btn(Loc.T("Trang GitHub"), () => Open(RepoUrl), 0);
        Btn(Loc.T("Báo lỗi / góp ý"), () => Open(ReportUrl()), 1);
        Btn(Loc.T("Mở thư mục log"), () => { try { Process.Start("explorer.exe", Log.Dir); } catch { } }, 2);

        var note = new Label { Dock = DockStyle.Top, Height = 62, ForeColor = p.Muted, Font = new Font("Segoe UI", 8.5f), Padding = new Padding(0, 12, 0, 0),
            Text = Loc.T("Báo lỗi mở trang Issues trên GitHub, đã điền sẵn phiên bản và Windows. Không có ghi chú hay log nào được gửi đi; nếu cần, đính kèm file log thủ công (và che thông tin riêng tư).") };

        // Dock.Top: control add sau nằm trên → thêm theo thứ tự ngược
        body.Controls.Add(note);
        body.Controls.Add(row);
        body.Controls.Add(desc);
        body.Controls.Add(ver);
        Controls.Add(body);
        body.BringToFront();
    }

    /// <summary>Mẫu issue chỉ chứa phiên bản + hệ điều hành + ngôn ngữ; không gửi log hay nội dung ghi chú.</summary>
    public static string ReportUrl()
    {
        string body = "**Mô tả lỗi / Describe the problem**\n\n\n**Các bước tái hiện / Steps**\n1. \n\n---\nKeep Offline " + UpdateChecker.Current.ToString(3) +
                      "\nWindows " + Environment.OSVersion.Version + (Environment.Is64BitOperatingSystem ? " x64" : " x86") + "\n";
        return IssuesUrl + "/new?title=" + Uri.EscapeDataString("[" + UpdateChecker.Current.ToString(3) + "] ") + "&body=" + Uri.EscapeDataString(body);
    }

    public static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception ex) { Log.Warn("Không mở được " + url + ": " + ex.Message); }
    }
}
