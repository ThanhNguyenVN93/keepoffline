using System;
using System.Drawing;
using Microsoft.Win32;

namespace KeepOffline.UI;

internal sealed class Palette
{
    public bool Dark;
    public Color Sidebar, SidebarHover, SidebarSelected, SidebarText, SidebarMuted, SidebarButton, SidebarButtonHover;
    public Color Header, Page, Card, Text, Muted, Line, Button, ButtonBorder, ButtonHover, ButtonDown, Input;
}

/// <summary>Bảng màu dùng chung cho cửa sổ chính, sidebar, hộp thoại. Mode: auto | light | dark.</summary>
internal static class Theme
{
    public static readonly Color Accent = Color.FromArgb(251, 188, 4);
    public static readonly Color AccentHover = Color.FromArgb(249, 171, 0);
    public static readonly Color AccentDown = Color.FromArgb(234, 160, 0);
    public static readonly Color Ink = Color.FromArgb(32, 33, 36);

    private static readonly Palette Light = new()
    {
        Dark = false,
        Sidebar = Color.FromArgb(241, 243, 244),
        SidebarHover = Color.FromArgb(232, 234, 237),
        SidebarSelected = Color.FromArgb(218, 220, 224),
        SidebarText = Color.FromArgb(32, 33, 36),
        SidebarMuted = Color.FromArgb(95, 99, 104),
        SidebarButton = Color.White,
        SidebarButtonHover = Color.FromArgb(232, 234, 237),
        Header = Color.White,
        Page = Color.FromArgb(250, 250, 250),
        Card = Color.White,
        Text = Color.FromArgb(32, 33, 36),
        Muted = Color.FromArgb(95, 99, 104),
        Line = Color.FromArgb(224, 224, 224),
        Button = Color.White,
        ButtonBorder = Color.FromArgb(218, 220, 224),
        ButtonHover = Color.FromArgb(241, 243, 244),
        ButtonDown = Color.FromArgb(232, 234, 237),
        Input = Color.White
    };

    private static readonly Palette Dark = new()
    {
        Dark = true,
        Sidebar = Color.FromArgb(32, 33, 36),
        SidebarHover = Color.FromArgb(45, 47, 51),
        SidebarSelected = Color.FromArgb(60, 64, 67),
        SidebarText = Color.FromArgb(232, 234, 237),
        SidebarMuted = Color.FromArgb(154, 160, 166),
        SidebarButton = Color.FromArgb(45, 47, 51),
        SidebarButtonHover = Color.FromArgb(60, 64, 67),
        Header = Color.FromArgb(41, 42, 45),
        Page = Color.FromArgb(32, 33, 36),
        Card = Color.FromArgb(41, 42, 45),
        Text = Color.FromArgb(232, 234, 237),
        Muted = Color.FromArgb(154, 160, 166),
        Line = Color.FromArgb(60, 64, 67),
        Button = Color.FromArgb(60, 64, 67),
        ButtonBorder = Color.FromArgb(95, 99, 104),
        ButtonHover = Color.FromArgb(74, 77, 81),
        ButtonDown = Color.FromArgb(90, 94, 99),
        Input = Color.FromArgb(32, 33, 36)
    };

    public static string Mode { get; private set; } = "auto";
    public static Palette Current { get; private set; } = Light;
    public static event Action? Changed;

    public static void Apply(string? mode)
    {
        Mode = mode == "light" || mode == "dark" ? mode : "auto";
        bool dark = Mode == "dark" || (Mode == "auto" && SystemIsDark());
        Current = dark ? Dark : Light;
        Changed?.Invoke();
    }

    public static bool SystemIsDark()
    {
        try
        {
            object? v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return v is int i && i == 0;
        }
        catch
        {
            return false;
        }
    }
}
