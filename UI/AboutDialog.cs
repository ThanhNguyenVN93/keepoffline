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
        DialogKit.Setup(this, Loc.T("Giới thiệu"), 480, 360);
        DialogKit.AddHeader(this, "Keep Offline");
        var (ok, cancel) = DialogKit.AddFooter(this, Loc.T("Đóng"));
        cancel.Visible = false;

        var body = DialogKit.Body();
        body.Padding = new Padding(20, 10, 20, 10);
        body.Controls.Add(new Label { AutoSize = true, ForeColor = p.Text, Font = new Font("Segoe UI Semibold", 10f), Text = Loc.F("Phiên bản {0}", UpdateChecker.Current.ToString(3)) });
        body.Controls.Add(DialogKit.Hint(Loc.T("Chạy Google Keep online và sao lưu ghi chú offline, mã hóa DPAPI, chỉ xem. Mã nguồn mở."), 420));

        var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 10, 0, 0) };
        var repo = new FlatButton(Loc.T("Trang dự án (GitHub)")) { Margin = new Padding(0, 0, 8, 0) };
        repo.Click += (_, _) => Open(RepoUrl);
        var report = new FlatButton(Loc.T("Báo lỗi / góp ý")) { Margin = new Padding(0, 0, 8, 0) };
        report.Click += (_, _) => Open(ReportUrl());
        var logs = new FlatButton(Loc.T("Mở thư mục log")) { Margin = new Padding(0) };
        logs.Click += (_, _) => { try { Process.Start("explorer.exe", Log.Dir); } catch { } };
        row.Controls.AddRange(new Control[] { repo, report, logs });
        body.Controls.Add(row);
        body.Controls.Add(DialogKit.Hint(Loc.T("Báo lỗi mở trang Issues trên GitHub, đã điền sẵn phiên bản và Windows. Không có ghi chú hay log nào được gửi đi; nếu cần, đính kèm file log thủ công (và che thông tin riêng tư)."), 420));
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
