using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

/// <summary>Khung hộp thoại dùng chung bảng màu với cửa sổ chính (Theme.Current).</summary>
internal static class DialogKit
{
    public static void Setup(Form f, string title, int width, int height)
    {
        var p = Theme.Current;
        f.Text = title;
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent;
        f.MaximizeBox = false;
        f.MinimizeBox = false;
        f.ShowInTaskbar = false;
        AppIcon.Apply(f);
        f.ClientSize = new Size(width, height);
        f.Font = new Font("Segoe UI", 9.5f);
        f.BackColor = p.Page;
        f.ForeColor = p.Text;
        Dwm.StyleTitleBar(f, p.Sidebar, p.SidebarText, p.Dark);
    }

    /// <summary>Header giống header cửa sổ chính (logo + tiêu đề).</summary>
    public static void AddHeader(Form f, string title)
    {
        var p = Theme.Current;
        var header = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = p.Header };
        header.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = p.Line });
        header.Controls.Add(new LogoBadge { Left = 20, Top = 14 });
        header.Controls.Add(new Label
        {
            Text = title,
            Left = 58,
            Top = 15,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 12.5f),
            ForeColor = p.Text
        });
        f.Controls.Add(header);
    }

    /// <summary>Chân trang với 2 nút; trả về (Lưu, Hủy).</summary>
    public static (FlatButton ok, FlatButton cancel) AddFooter(Form f, string? okText = null)
    {
        var p = Theme.Current;
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 60, BackColor = p.Header };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = p.Line });

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(14, 13, 14, 0),
            BackColor = Color.Transparent
        };
        var ok = new FlatButton(okText ?? Loc.T("Lưu"), primary: true) { DialogResult = DialogResult.OK, MinimumSize = new Size(88, 34) };
        var cancel = new FlatButton(Loc.T("Hủy")) { DialogResult = DialogResult.Cancel, MinimumSize = new Size(88, 34) };
        flow.Controls.Add(ok);      // RightToLeft: nút đầu tiên nằm ngoài cùng bên phải
        flow.Controls.Add(cancel);
        footer.Controls.Add(flow);
        f.Controls.Add(footer);
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return (ok, cancel);
    }

    public static FlowLayoutPanel Body() => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        AutoScroll = true,
        Padding = new Padding(20, 16, 20, 0),
        BackColor = Theme.Current.Page
    };

    /// <summary>Thẻ bo viền cho một nhóm cài đặt.</summary>
    public static FlowLayoutPanel Card(string title, int width)
    {
        var p = Theme.Current;
        var card = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(width, 0),
            Padding = new Padding(16, 12, 16, 14),
            Margin = new Padding(0, 0, 0, 14),
            BackColor = p.Card,
            ForeColor = p.Text
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Line);
            e.Graphics.DrawRectangle(pen, new Rectangle(0, 0, card.Width - 1, card.Height - 1));
        };
        card.Controls.Add(new Label
        {
            Text = title.ToUpperInvariant(),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 8.5f),
            ForeColor = p.Muted,
            Margin = new Padding(0, 0, 0, 8)
        });
        return card;
    }

    public static Label Hint(string text, int maxWidth) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(maxWidth, 0),
        ForeColor = Theme.Current.Muted,
        Margin = new Padding(0, 4, 0, 0)
    };
}
