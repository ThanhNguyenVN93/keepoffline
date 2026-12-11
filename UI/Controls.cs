using System;
using System.Collections.Generic;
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

internal static class Dwm
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Đặt màu thanh tiêu đề (Windows 11) và chế độ tối cho tiêu đề.</summary>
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

internal sealed class StatusPill : Control
{
    private string _text = string.Empty;
    private StatusKind _kind = StatusKind.Info;

    public StatusPill()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI Semibold", 9f);
        Height = 26;
        Action repaint = Invalidate;
        Theme.Changed += repaint;
        Disposed += (_, _) => Theme.Changed -= repaint;
    }

    public void Set(string text, StatusKind kind)
    {
        _text = text;
        _kind = kind;
        Width = TextRenderer.MeasureText(text, Font).Width + 34;
        Invalidate();
    }

    private (Color fg, Color bg) Colors()
    {
        bool dark = Theme.Current.Dark;
        return _kind switch
        {
            StatusKind.Online => dark ? (Color.FromArgb(129, 201, 149), Color.FromArgb(30, 58, 42)) : (Color.FromArgb(19, 115, 51), Color.FromArgb(230, 244, 234)),
            StatusKind.Offline => dark ? (Color.FromArgb(253, 214, 99), Color.FromArgb(58, 47, 16)) : (Color.FromArgb(176, 96, 0), Color.FromArgb(254, 247, 224)),
            _ => dark ? (Color.FromArgb(138, 180, 248), Color.FromArgb(31, 47, 74)) : (Color.FromArgb(26, 115, 232), Color.FromArgb(232, 240, 254))
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var (fg, bgc) = Colors();
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Gfx.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2);
        using var bg = new SolidBrush(bgc);
        e.Graphics.FillPath(bg, path);
        using var dot = new SolidBrush(fg);
        e.Graphics.FillEllipse(dot, 11, Height / 2 - 3, 7, 7);
        TextRenderer.DrawText(e.Graphics, _text, Font, new Rectangle(22, 0, Width - 22, Height), fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    }
}

internal sealed class FlatButton : Button
{
    private readonly bool _primary;
    private readonly bool _sidebar;
    private bool _selected;

    protected override bool ShowFocusCues => false;

    public FlatButton(string text, bool primary = false, bool dark = false)
    {
        _primary = primary;
        _sidebar = dark;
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
        if (dark)
        {
            TabStop = false;
            TextAlign = ContentAlignment.MiddleLeft;
        }
        ApplyColors();
        Action reapply = ApplyColors;
        Theme.Changed += reapply;
        Disposed += (_, _) => Theme.Changed -= reapply;
    }

    /// <summary>Dùng cho nút chọn dạng segmented: nút đang chọn tô vàng.</summary>
    public bool Selected
    {
        get => _selected;
        set { _selected = value; ApplyColors(); }
    }

    private void ApplyColors()
    {
        var p = Theme.Current;
        if (_primary || _selected)
        {
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.Accent;
            ForeColor = Theme.Ink;
            FlatAppearance.MouseOverBackColor = Theme.AccentHover;
            FlatAppearance.MouseDownBackColor = Theme.AccentDown;
        }
        else if (_sidebar)
        {
            FlatAppearance.BorderSize = 0;
            BackColor = p.SidebarButton;
            ForeColor = p.SidebarText;
            FlatAppearance.MouseOverBackColor = p.SidebarButtonHover;
            FlatAppearance.MouseDownBackColor = p.SidebarSelected;
        }
        else
        {
            FlatAppearance.BorderSize = 1;
            FlatAppearance.BorderColor = p.ButtonBorder;
            BackColor = p.Button;
            ForeColor = p.Text;
            FlatAppearance.MouseOverBackColor = p.ButtonHover;
            FlatAppearance.MouseDownBackColor = p.ButtonDown;
        }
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
        Action repaint = Invalidate;
        Theme.Changed += repaint;
        Disposed += (_, _) => Theme.Changed -= repaint;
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
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(p.Sidebar);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color rowBg = _selected ? p.SidebarSelected : _hover ? p.SidebarHover : p.Sidebar;
        if (_selected || _hover)
        {
            using var path = Gfx.RoundedRect(rect, 10);
            using var br = new SolidBrush(rowBg);
            g.FillPath(br, path);
        }
        if (_selected)
        {
            using var bar = new SolidBrush(Theme.Accent);
            g.FillRectangle(bar, 0, 14, 3, Height - 28);
        }

        var av = new Rectangle(14, 10, 36, 36);
        int hue = Math.Abs(AccountId.GetHashCode()) % 360;
        using (var avBrush = new SolidBrush(FromHsl(hue, 0.45, 0.42)))
        {
            g.FillEllipse(avBrush, av);
        }
        string initial = string.IsNullOrWhiteSpace(_name) ? "?" : _name.Trim().Substring(0, 1).ToUpperInvariant();
        using (var f = new Font("Segoe UI Semibold", 12f))
        {
            TextRenderer.DrawText(g, initial, f, av, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        using (var ring = new SolidBrush(rowBg))
        using (var dot = new SolidBrush(Gfx.StatusColor(_kind)))
        {
            g.FillEllipse(ring, 37, 34, 15, 15);
            g.FillEllipse(dot, 40, 37, 9, 9);
        }

        using (var f = new Font("Segoe UI Semibold", 10f))
        {
            TextRenderer.DrawText(g, _name, f, new Rectangle(60, 9, Width - 70, 20), p.SidebarText,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        using (var f = new Font("Segoe UI", 8.5f))
        {
            TextRenderer.DrawText(g, _sub, f, new Rectangle(60, 30, Width - 70, 18), p.SidebarMuted,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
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
        using var br = new SolidBrush(Theme.Accent);
        using var path = Gfx.RoundedRect(new Rectangle(0, 0, 27, 27), 8);
        e.Graphics.FillPath(br, path);
        using var f = new Font("Segoe UI Semibold", 12f);
        using var ink = new SolidBrush(Theme.Ink);
        e.Graphics.DrawString("K", f, ink, new RectangleF(0, 0, 28, 28), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
    }
}

/// <summary>Hàng nút chọn một trong nhiều (nút đang chọn tô vàng).</summary>
internal sealed class SegmentedControl : FlowLayoutPanel
{
    private readonly List<FlatButton> _buttons = new();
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
            for (int i = 0; i < _buttons.Count; i++) _buttons[i].Selected = i == value;
        }
    }
}
