using System;
using System.IO;

namespace KeepOffline.Services;

internal static class AppPaths
{
    public static string BaseDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KeepOffline");

    public static string WebViewProfileDir { get; } = Path.Combine(BaseDir, ".webview_profile");

    public static string NotesFilePath { get; } = Path.Combine(BaseDir, "notes.enc.json");

    public static void EnsureDirectories()
    {
        EnsureHiddenDirectory(BaseDir);
        EnsureHiddenDirectory(WebViewProfileDir);
    }

    private static void EnsureHiddenDirectory(string path)
    {
        var dir = Directory.CreateDirectory(path);
        if ((dir.Attributes & FileAttributes.Hidden) == 0)
        {
            dir.Attributes |= FileAttributes.Hidden;
        }
    }
}
