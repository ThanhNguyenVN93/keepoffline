using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

/// <summary>
/// Hộp thoại "Có gì mới": hiện ghi chú phát hành. Chế độ cập nhật có thêm nút "Cập nhật ngay" (tải + chuẩn bị gói);
/// chế độ thông tin (sau khi vừa cập nhật) chỉ có nút Đóng.
/// </summary>
internal sealed class UpdateDialog : Form
{
    /// <summary>Thư mục chứa bản mới đã giải nén, sẵn sàng thay file (chỉ có khi người dùng chọn cập nhật và tải thành công).</summary>
    public string? StagedDir { get; private set; }

    private readonly UpdateResult? _update;
    private readonly Label _status = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6) };
    private readonly FlatButton _ok;
    private readonly FlatButton _later;

    /// <summary>version/notes: nội dung hiển thị; update != null: cho phép cập nhật ngay.</summary>
    public UpdateDialog(string headline, string notes, UpdateResult? update)
    {
        _update = update;
        var p = Theme.Current;
        DialogKit.Setup(this, "Keep Offline", 560, 460);
        DialogKit.AddHeader(this, headline);
        var (ok, cancel) = DialogKit.AddFooter(this, update != null ? Loc.T("Cập nhật ngay") : Loc.T("Đóng"));
        _ok = ok; _later = cancel;
        if (update != null) { cancel.Text = Loc.T("Để sau"); ok.DialogResult = DialogResult.None; /* tự đóng sau khi tải xong, không đóng ngay khi bấm */ ok.Click += async (_, _) => await InstallAsync(); }
        else cancel.Visible = false;

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 12) };
        var box = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle,
            BackColor = p.Input, ForeColor = p.Text, Font = new Font("Segoe UI", 9.5f),
            Text = Clean(notes)
        };
        _status.ForeColor = p.Muted;
        _status.Text = update != null ? Loc.T("Bản mới sẽ được tải về và thay thế; app tự mở lại. Dữ liệu và cài đặt của bạn được giữ nguyên.") : "";
        _status.MaximumSize = new Size(500, 0);
        body.Controls.Add(box);
        body.Controls.Add(_status);
        Controls.Add(body);
        body.BringToFront();
    }

    /// <summary>Làm gọn Markdown thô của GitHub: bỏ ký hiệu tiêu đề, đổi dấu gạch đầu dòng, xuống dòng kiểu Windows.</summary>
    public static string Clean(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return Loc.T("(Không có ghi chú cho bản này.)");
        var lines = md.Replace("\r\n", "\n").Split('\n');
        var sb = new System.Text.StringBuilder();
        foreach (string raw in lines)
        {
            string l = raw.TrimEnd();
            l = System.Text.RegularExpressions.Regex.Replace(l, @"^#{1,6}\s*", "");
            l = System.Text.RegularExpressions.Regex.Replace(l, @"^\s*[\*\-]\s+", "• ");
            l = l.Replace("**", "");
            sb.Append(l).Append("\r\n");
        }
        return sb.ToString().Trim();
    }

    private async Task InstallAsync()
    {
        if (_update == null) return;
        _ok.Enabled = false; _later.Enabled = false;
        try
        {
            if (string.IsNullOrEmpty(_update.AssetUrl)) throw new InvalidOperationException(Loc.T("Bản phát hành này không có file zip để tự cập nhật."));
            if (!Updater.CanWrite(Updater.AppDir)) throw new UnauthorizedAccessException(Loc.F("Không ghi được vào thư mục cài đặt ({0}). Hãy tải thủ công.", Updater.AppDir));
            _status.Text = Loc.T("Đang tải… 0%");
            var prog = new Progress<int>(pct => _status.Text = Loc.F("Đang tải… {0}%", pct));
            string zip = await Updater.DownloadAsync(_update.AssetUrl, prog);
            _status.Text = Loc.T("Đang kiểm tra gói cập nhật…");
            Log.Info("Đã tải gói cập nhật, đang kiểm tra");
            StagedDir = await Task.Run(() => Updater.Stage(zip, System.IO.Path.Combine(Updater.WorkDir, "staged"), UpdateChecker.Current));
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Log.Warn("Cập nhật thất bại: " + ex.Message);
            _status.Text = Loc.T("Không cập nhật được: ") + ex.Message;
            _ok.Enabled = true; _later.Enabled = true;
            _ok.Text = Loc.T("Thử lại");
        }
    }
}
