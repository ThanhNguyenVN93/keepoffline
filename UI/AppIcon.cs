using System;
using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

/// <summary>Biểu tượng dùng chung (exe, cửa sổ, hộp thoại, khay) lấy từ Assets\app.ico đã nhúng vào exe.</summary>
internal static class AppIcon
{
    private static Icon? _icon;

    public static Icon Icon => _icon ??= Load();

    private static Icon Load()
    {
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application; }
        catch { return SystemIcons.Application; }   // dự phòng: biểu tượng mặc định của Windows
    }

    public static void Apply(Form f)
    {
        try { f.Icon = Icon; f.ShowIcon = true; } catch { }
    }
}
