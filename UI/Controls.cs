using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace KeepOffline.UI;

internal enum StatusKind { Info, Online, Offline }

internal static class Gfx
{
    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color StatusColor(StatusKind kind) => kind switch
    {
        StatusKind.Online => Color.FromArgb(52, 168, 83),
        StatusKind.Offline => Color.FromArgb(251, 188, 4),
        _ => Color.FromArgb(138, 180, 248)
    };
}

internal sealed class StatusPill : Control
{
    private string _text = string.Empty;
    private Color _fg = Color.FromArgb(26, 115, 232);
    private Color _bg = Color.FromArgb(232, 240, 254);

    public StatusPill()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI Semibold", 9f);
        Height = 26;
    }

    public void Set(string text, StatusKind kind)
    {
        _text = text;
        (_fg, _bg) = kind switch
        {
            StatusKind.Online => (Color.FromArgb(19, 115, 51), Color.FromArgb(230, 244, 234)),
            StatusKind.Offline => (Color.FromArgb(176, 96, 0), Color.FromArgb(254, 247, 224)),
            _ => (Color.FromArgb(26, 115, 232), Color.FromArgb(232, 240, 254))
        };
        Width = TextRenderer.MeasureText(text, Font).Width + 34;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Gfx.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2);
        using var bg = new SolidBrush(_bg);
        e.Graphics.FillPath(bg, path);
        using var dot = new SolidBrush(_fg);
        e.Graphics.FillEllipse(dot, 11, Height / 2 - 3, 7, 7);
        TextRenderer.DrawText(e.Graphics, _text, Font, new Rectangle(22, 0, Width - 22, Height), _fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

internal sealed class FlatButton : Button
{
    protected override bool ShowFocusCues => false;

    public FlatButton(string text, bool primary = false, bool dark = false)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.5f);
        Height = 34;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(10, 0, 10, 0);
        Margin = new Padding(6, 0, 0, 0);
        UseVisualStyleBackColor = false;
        if (dark) TabStop = false;
        FlatAppearance.BorderSize = primary || dark ? 0 : 1;
        FlatAppearance.BorderColor = Color.FromArgb(218, 220, 224);
        if (dark)
        {
            BackColor = Color.FromArgb(45, 47, 51);
            ForeColor = Color.FromArgb(232, 234, 237);
            FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 64, 67);
            FlatAppearance.MouseDownBackColor = Color.FromArgb(75, 79, 84);
            TextAlign = ContentAlignment.MiddleLeft;
            return;
        }
        BackColor = primary ? Color.FromArgb(251, 188, 4) : Color.White;
        ForeColor = Color.FromArgb(32, 33, 36);
        FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(249, 171, 0) : Color.FromArgb(241, 243, 244);
        FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(234, 160, 0) : Color.FromArgb(232, 234, 237);
    }
}

/// <summary>Một dòng tài khoản trong sidebar: avatar chữ cái, tên, trạng thái.</summary>
internal sealed class SidebarItem : Control
{
    private bool _hover;
    private bool _selected;
    private string _name = string.Empty;
    private string _sub = string.Empty;
    private StatusKind _kind = StatusKind.Info;

    public string AccountId { get; }

    public SidebarItem(string accountId)
    {
        AccountId = accountId;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 56;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.5f);
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    public void SetInfo(string name, string sub, StatusKind kind)
    {
        _name = name;
        _sub = sub;
        _kind = kind;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Color.Black);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (_selected || _hover)
        {
            using var path = Gfx.RoundedRect(rect, 10);
            using var br = new SolidBrush(_selected ? Color.FromArgb(60, 64, 67) : Color.FromArgb(45, 47, 51));
            g.FillPath(br, path);
        }
        if (_selected)
        {
            using var bar = new SolidBrush(Color.FromArgb(251, 188, 4));
            g.FillRectangle(bar, 0, 14, 3, Height - 28);
        }

        // Avatar
        var av = new Rectangle(14, 10, 36, 36);
        int hue = Math.Abs(AccountId.GetHashCode()) % 360;
        using (var avBrush = new SolidBrush(FromHsl(hue, 0.45, 0.42)))
        {
            g.FillEllipse(avBrush, av);
        }
        string initial = string.IsNullOrWhiteSpace(_name) ? "?" : _name.Trim().Substring(0, 1).ToUpperInvariant();
        TextRenderer.DrawText(g, initial, new Font("Segoe UI Semibold", 12f), av, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Status dot trên avatar
        using (var ring = new SolidBrush(_selected ? Color.FromArgb(60, 64, 67) : (_hover ? Color.FromArgb(45, 47, 51) : (Parent?.BackColor ?? Color.Black))))
        using (var dot = new SolidBrush(Gfx.StatusColor(_kind)))
        {
            g.FillEllipse(ring, 37, 34, 15, 15);
            g.FillEllipse(dot, 40, 37, 9, 9);
        }

        var nameRect = new Rectangle(60, 9, Width - 70, 20);
        TextRenderer.DrawText(g, _name, new Font("Segoe UI Semibold", 10f), nameRect, Color.FromArgb(232, 234, 237),
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        var subRect = new Rectangle(60, 30, Width - 70, 18);
        TextRenderer.DrawText(g, _sub, new Font("Segoe UI", 8.5f), subRect, Color.FromArgb(154, 160, 166),
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    private static Color FromHsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s;
        double x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        double m = l - c / 2;
        (double r, double g, double b) = h < 60 ? (c, x, 0.0) : h < 120 ? (x, c, 0.0) : h < 180 ? (0.0, c, x) : h < 240 ? (0.0, x, c) : h < 300 ? (x, 0.0, c) : (c, 0.0, x);
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }
}

internal static class Dwm
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Đặt màu thanh tiêu đề (Windows 11) và bật chế độ tối cho tiêu đề nếu nền tối.</summary>
    public static void StyleTitleBar(Form f, Color caption, Color text, bool dark)
    {
        void Apply()
        {
            try
            {
                int d = dark ? 1 : 0;
                DwmSetWindowAttribute(f.Handle, 20, ref d, 4);
                int c = caption.R | (caption.G << 8) | (caption.B << 16);
                DwmSetWindowAttribute(f.Handle, 35, ref c, 4);
                int t = text.R | (text.G << 8) | (text.B << 16);
                DwmSetWindowAttribute(f.Handle, 36, ref t, 4);
            }
            catch
            {
                // Windows cũ: bỏ qua
            }
        }
        if (f.IsHandleCreated) Apply(); else f.HandleCreated += (_, _) => Apply();
    }
}

internal sealed class LogoBadge : Control
{
    public LogoBadge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(28, 28);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var br = new SolidBrush(Color.FromArgb(251, 188, 4));
        using var path = Gfx.RoundedRect(new Rectangle(0, 0, 27, 27), 8);
        e.Graphics.FillPath(br, path);
        using var f = new Font("Segoe UI Semibold", 12f);
        using var ink = new SolidBrush(Color.FromArgb(32, 33, 36));
        e.Graphics.DrawString("K", f, ink, new RectangleF(0, 0, 28, 28), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
    }
}

/// <summary>Hàng nút chọn một trong nhiều (nút đang chọn tô vàng).</summary>
internal sealed class SegmentedControl : FlowLayoutPanel
{
    private readonly System.Collections.Generic.List<FlatButton> _buttons = new();
    private int _selected = -1;

    public SegmentedControl(params string[] items)
    {
        AutoSize = true;
        WrapContents = false;
        FlowDirection = FlowDirection.LeftToRight;
        BackColor = Color.Transparent;
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            var b = new FlatButton(items[i]) { Margin = new Padding(0, 0, 6, 0), TabStop = false };
            b.Click += (_, _) => SelectedIndex = index;
            _buttons.Add(b);
            Controls.Add(b);
        }
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            _selected = value;
            for (int i = 0; i < _buttons.Count; i++)
            {
                bool on = i == value;
                var b = _buttons[i];
                b.BackColor = on ? Color.FromArgb(251, 188, 4) : Color.White;
                b.FlatAppearance.BorderSize = on ? 0 : 1;
                b.FlatAppearance.MouseOverBackColor = on ? Color.FromArgb(249, 171, 0) : Color.FromArgb(241, 243, 244);
            }
        }
    }
}
