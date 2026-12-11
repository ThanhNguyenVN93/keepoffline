using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace KeepOffline.Services;

/// <summary>
/// Tự cập nhật: tải zip của bản phát hành → giải nén ra thư mục tạm → kiểm tra → tập lệnh chờ app thoát, sao lưu bản cũ,
/// chép đè, mở lại; nếu chép lỗi thì khôi phục bản cũ. Dữ liệu người dùng nằm ở %LOCALAPPDATA% nên không bị đụng tới.
/// </summary>
internal static class Updater
{
    public const string ExeName = "KeepOffline.exe";
    private static readonly string Prefix = "https://github.com/" + UpdateChecker.Repo + "/releases/download/";

    public static string AppDir => AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
    public static string WorkDir => Path.Combine(Path.GetTempPath(), "KeepOffline-update");

    /// <summary>Chỉ tải file đính kèm do chính repo này phát hành (https).</summary>
    public static bool IsTrustedAsset(string url) => !string.IsNullOrEmpty(url) && url.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Thư mục cài đặt có ghi được không (Program Files thường không).</summary>
    public static bool CanWrite(string dir)
    {
        try
        {
            string f = Path.Combine(dir, ".write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(f, "x");
            File.Delete(f);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Giải nén zip vào destDir, tìm KeepOffline.exe (ở gốc hoặc trong một thư mục con) và trả về thư mục chứa nó. Ném lỗi nếu thiếu hoặc phiên bản không mới hơn.</summary>
    public static string Stage(string zipPath, string destDir, Version current)
    {
        if (Directory.Exists(destDir)) Directory.Delete(destDir, true);
        Directory.CreateDirectory(destDir);
        ZipFile.ExtractToDirectory(zipPath, destDir);
        string? exe = Directory.GetFiles(destDir, ExeName, SearchOption.AllDirectories).OrderBy(f => f.Length).FirstOrDefault();
        if (exe == null) throw new InvalidDataException(Loc.T("Gói cập nhật không chứa KeepOffline.exe"));
        var v = UpdateChecker.ParseTag(FileVersionInfo.GetVersionInfo(exe).FileVersion);
        if (v == null || v <= current) throw new InvalidDataException(Loc.F("Gói cập nhật có phiên bản {0}, không mới hơn bản đang chạy", v?.ToString(3) ?? "?"));
        return Path.GetDirectoryName(exe)!;
    }

    public static async Task<string> DownloadAsync(string url, IProgress<int>? progress)
    {
        if (!IsTrustedAsset(url)) throw new InvalidOperationException("URL không hợp lệ");
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
        Directory.CreateDirectory(WorkDir);
        string zip = Path.Combine(WorkDir, "update.zip");
        using var wc = new WebClient();
        wc.Headers[HttpRequestHeader.UserAgent] = "KeepOffline-Updater";
        wc.DownloadProgressChanged += (_, e) => progress?.Report(e.ProgressPercentage);
        var t = wc.DownloadFileTaskAsync(new Uri(url), zip);
        if (await Task.WhenAny(t, Task.Delay(TimeSpan.FromMinutes(3))) != t) { wc.CancelAsync(); throw new TimeoutException(Loc.T("Tải quá lâu")); }
        await t;
        return zip;
    }

    /// <summary>Nội dung tập lệnh .cmd thực hiện việc thay file sau khi app thoát (tách riêng để kiểm thử).</summary>
    public static string BuildScript(int pid, string stagedDir, string appDir, string backupDir, string exeName)
    {
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("chcp 65001 >nul");
        sb.AppendLine("set /a n=0");
        sb.AppendLine(":wait");
        sb.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul");
        sb.AppendLine("if %errorlevel%==0 (");
        sb.AppendLine("  set /a n+=1");
        sb.AppendLine("  if %n% GEQ 60 goto start");
        sb.AppendLine("  ping -n 2 127.0.0.1 >nul");
        sb.AppendLine("  goto wait");
        sb.AppendLine(")");
        sb.AppendLine($"if exist \"{backupDir}\" rd /s /q \"{backupDir}\"");
        sb.AppendLine($"xcopy \"{appDir}\\*\" \"{backupDir}\\\" /E /I /Y /Q >nul");
        sb.AppendLine($"robocopy \"{stagedDir}\" \"{appDir}\" /E /R:10 /W:1 /NFL /NDL /NJH /NJS /NP >nul");
        sb.AppendLine("if errorlevel 8 (");
        sb.AppendLine($"  robocopy \"{backupDir}\" \"{appDir}\" /E /R:5 /W:1 /NFL /NDL /NJH /NJS /NP >nul");
        sb.AppendLine(")");
        sb.AppendLine(":start");
        sb.AppendLine($"start \"\" \"{appDir}\\{exeName}\"");
        sb.AppendLine($"rd /s /q \"{stagedDir}\" 2>nul");
        sb.AppendLine("del \"%~f0\"");
        return sb.ToString();
    }

    /// <summary>Ghi và chạy tập lệnh thay file. Gọi xong thì app phải thoát ngay.</summary>
    public static void LaunchSwap(string stagedDir)
    {
        string script = Path.Combine(WorkDir, "apply.cmd");
        string backup = Path.Combine(WorkDir, "backup");
        File.WriteAllText(script, BuildScript(Process.GetCurrentProcess().Id, stagedDir, AppDir, backup, ExeName), new UTF8Encoding(false));
        Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + script + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
        Log.Info("Bắt đầu thay file cập nhật từ " + stagedDir);
    }
}
