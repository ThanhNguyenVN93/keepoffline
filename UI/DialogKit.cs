using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

/// <summary>Khung hộp thoại đồng bộ với cửa sổ chính: tiêu đề tối, header trắng có logo, thân xám nhạt với thẻ trắng, chân trang với nút vàng.</summary>
internal static class DialogKit
{
    public static readonly Color Ink = Color.FromArgb(32, 33, 36);
    public static readonly Color Muted = Color.FromArgb(95, 99, 104);
    public static readonly Color Line = Color.FromArgb(224, 224, 224);
    public static readonly Color PageBg = Color.FromArgb(250, 250, 250);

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
        f.BackColor = PageBg;
        f.ForeColor = Ink;
        Dwm.StyleTitleBar(f, Color.FromArgb(32, 33, 36), Color.FromArgb(232, 234, 237), dark: true);
    }

    /// <summary>Header trắng giống header cửa sổ chính (logo + tiêu đề).</summary>
    public static void AddHeader(Form f, string title)
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Color.White };
        header.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Line });
        header.Controls.Add(new LogoBadge { Left = 20, Top = 14 });
        header.Controls.Add(new Label
        {
            Text = title,
            Left = 58,
            Top = 15,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 12.5f),
            ForeColor = Ink
        });
        f.Controls.Add(header);
    }

    /// <summary>Chân trang với 2 nút; trả về (Lưu, Hủy).</summary>
    public static (FlatButton ok, FlatButton cancel) AddFooter(Form f, string okText = "Lưu")
    {
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = Color.White };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Line });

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

    /// <summary>Vùng thân: nền xám nhạt, các thẻ xếp dọc.</summary>
    public static FlowLayoutPanel Body() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        AutoScroll = true,
        Padding = new Padding(20, 16, 20, 0),
        BackColor = PageBg
    };

    /// <summary>Thẻ trắng bo viền cho một nhóm cài đặt.</summary>
    public static FlowLayoutPanel Card(string title, int width)
    {
        var card = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(width, 0),
            Padding = new Padding(16, 12, 16, 14),
            Margin = new Padding(0, 0, 0, 14),
            BackColor = Color.White
        };
        card.Paint += (_, e) =>
        {
            var r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
            using var pen = new Pen(Line);
            e.Graphics.DrawRectangle(pen, r);
        };
        card.Controls.Add(new Label
        {
            Text = title.ToUpperInvariant(),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 8.5f),
            ForeColor = Muted,
            Margin = new Padding(0, 0, 0, 8)
        });
        return card;
    }

    public static Label Hint(string text, int maxWidth) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(maxWidth, 0),
        ForeColor = Muted,
        Margin = new Padding(0, 4, 0, 0)
    };
}
