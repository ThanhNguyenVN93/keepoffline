using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

/// <summary>Khung hộp thoại thống nhất: nền trắng, chân trang xám nhạt, nút Lưu (vàng) / Hủy căn phải.</summary>
internal static class DialogKit
{
    public static readonly Color Ink = Color.FromArgb(32, 33, 36);
    public static readonly Color Muted = Color.FromArgb(95, 99, 104);

    public static void Setup(Form f, string title, int width, int height)
    {
        f.Text = title;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.MaximizeBox = false;
        f.MinimizeBox = false;
        f.ShowInTaskbar = false;
        f.ClientSize = new Size(width, height);
        f.Font = new Font("Segoe UI", 9.5f);
        f.BackColor = Color.White;
        f.ForeColor = Ink;
        Dwm.StyleTitleBar(f, Color.White, Ink, dark: false);
    }

    /// <summary>Thêm chân trang với 2 nút; trả về (Lưu, Hủy).</summary>
    public static (FlatButton ok, FlatButton cancel) AddFooter(Form f, string okText = "Lưu")
    {
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = Color.FromArgb(246, 247, 249) };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(224, 224, 224) });

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(14, 13, 14, 0),
            BackColor = Color.Transparent
        };
        var ok = new FlatButton(okText, primary: true) { DialogResult = DialogResult.OK, MinimumSize = new Size(88, 34) };
        var cancel = new FlatButton("Hủy") { DialogResult = DialogResult.Cancel, MinimumSize = new Size(88, 34) };
        flow.Controls.Add(ok);      // RightToLeft: nút đầu tiên nằm ngoài cùng bên phải
        flow.Controls.Add(cancel);
        footer.Controls.Add(flow);
        f.Controls.Add(footer);
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return (ok, cancel);
    }

    public static Label Section(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = new Font("Segoe UI Semibold", 10.5f),
        ForeColor = Ink,
        Margin = new Padding(0, 14, 0, 6)
    };

    public static Label Hint(string text, int maxWidth) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(maxWidth, 0),
        ForeColor = Muted,
        Margin = new Padding(0, 2, 0, 0)
    };
}
