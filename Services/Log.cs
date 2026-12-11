using System;
using System.IO;
using System.Linq;
using System.Text;

namespace KeepOffline.Services;

/// <summary>
/// Log mỗi lần chạy app vào một file riêng trong thư mục logs: yyyyMMdd-HHmmss-001.log (số cuối tăng nếu trùng giây).
/// Tự dọn: chỉ giữ 20 file mới nhất. KHÔNG ghi nội dung ghi chú, chỉ ghi sự kiện và số lượng.
/// </summary>
internal static class Log
{
    private const int KeepFiles = 20;
    private static readonly object Gate = new();
    private static string? _file;

    public static string Dir { get; } = Path.Combine(AppPaths.BaseDir, "logs");

    public static void Init()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            int seq = 1;
            string path;
            do { path = Path.Combine(Dir, $"{stamp}-{seq++:000}.log"); } while (File.Exists(path));
            _file = path;
            Info($"=== Keep Offline khởi động (v{typeof(Log).Assembly.GetName().Version}, {Environment.OSVersion.VersionString}) ===");
            Cleanup();
        }
        catch
        {
            _file = null;
        }
    }

    public static void Info(string msg) => Write("INFO ", msg);
    public static void Warn(string msg) => Write("WARN ", msg);
    public static void Error(string msg, Exception? ex = null) => Write("ERROR", ex == null ? msg : $"{msg}: {ex.GetType().Name}: {ex.Message}");

    private static void Write(string level, string msg)
    {
        if (_file == null) return;
        try
        {
            lock (Gate)
            {
                File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {msg}{Environment.NewLine}", Encoding.UTF8);
            }
        }
        catch
        {
            // Log lỗi thì bỏ qua, không làm hỏng app
        }
    }

    private static void Cleanup()
    {
        foreach (var f in new DirectoryInfo(Dir).GetFiles("*.log").OrderByDescending(x => x.Name).Skip(KeepFiles))
        {
            try { f.Delete(); } catch { }
        }
    }
}
