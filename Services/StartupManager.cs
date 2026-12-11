using System;
using System.IO;
using Microsoft.Win32;

namespace KeepOffline.Services;

/// <summary>Khởi động cùng Windows (ẩn dưới khay). Ưu tiên khóa Run trong Registry; dự phòng bằng shortcut trong thư mục Startup.</summary>
internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "KeepOffline";
    private const string Arg = "--tray";

    private static string Command => "\"" + System.Windows.Forms.Application.ExecutablePath + "\" " + Arg;
    private static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Keep Offline.lnk");

    public static bool IsEnabled()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            if (k?.GetValue(ValueName) is string) return true;
        }
        catch { }
        try { return File.Exists(ShortcutPath); } catch { return false; }
    }

    /// <summary>Bật/tắt. Trả về mô tả cách đã dùng, hoặc ném lỗi nếu cả hai cách đều thất bại.</summary>
    public static string Set(bool enable)
    {
        if (!enable)
        {
            try { using var k = Registry.CurrentUser.OpenSubKey(RunKey, true); k?.DeleteValue(ValueName, false); } catch (Exception ex) { Log.Warn("Gỡ khóa Run lỗi: " + ex.Message); }
            try { if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath); } catch (Exception ex) { Log.Warn("Xóa shortcut Startup lỗi: " + ex.Message); }
            return Loc.T("đã tắt");
        }

        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            k.SetValue(ValueName, Command, RegistryValueKind.String);
            try { if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath); } catch { }
            return "Registry (Run)";
        }
        catch (Exception ex)
        {
            Log.Warn("Ghi khóa Run lỗi (" + ex.Message + "), dùng shortcut Startup");
        }

        var shell = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException(Loc.T("Không tạo được shortcut Startup."));
        object sh = Activator.CreateInstance(shell)!;
        object link = shell.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { ShortcutPath })!;
        var lt = link.GetType();
        void Put(string name, object val) => lt.InvokeMember(name, System.Reflection.BindingFlags.SetProperty, null, link, new[] { val });
        Put("TargetPath", System.Windows.Forms.Application.ExecutablePath);
        Put("Arguments", Arg);
        Put("WorkingDirectory", Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath) ?? string.Empty);
        lt.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, link, null);
        return "shortcut Startup";
    }

    /// <summary>Nếu đang bật mà đường dẫn exe đã đổi (di chuyển app) thì ghi lại cho đúng.</summary>
    public static void Heal(bool shouldBeEnabled)
    {
        try
        {
            if (!shouldBeEnabled) return;
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            if (k?.GetValue(ValueName) is string cur && cur == Command) return;
            Set(true);
        }
        catch (Exception ex) { Log.Warn("Làm mới khởi động cùng Windows lỗi: " + ex.Message); }
    }
}
