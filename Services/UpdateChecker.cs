using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace KeepOffline.Services;

internal enum UpdateState { UpToDate, Newer, Unavailable }

internal sealed class UpdateResult
{
    public UpdateState State { get; set; }
    public string Latest { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    /// <summary>Ghi chú phát hành (Markdown thô) — hiển thị ở hộp thoại "Có gì mới".</summary>
    public string Notes { get; set; } = string.Empty;
    /// <summary>Địa chỉ file zip đính kèm bản phát hành (rỗng nếu không có).</summary>
    public string AssetUrl { get; set; } = string.Empty;
}

/// <summary>
/// Hỏi GitHub Releases xem có bản mới không. Chỉ gửi một yêu cầu GET công khai, không kèm dữ liệu người dùng.
/// Dự phòng: repo riêng tư/chưa có bản phát hành/mất mạng đều trả về Unavailable, không bao giờ làm app lỗi.
/// </summary>
internal static class UpdateChecker
{
    public const string Repo = "ThanhNguyenVN93/keepoffline";
    public static string ReleasesPage => "https://github.com/" + Repo + "/releases";

    public static Version Current => typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0);

    /// <summary>"v1.2.3" / "1.2.3-beta" → Version (null nếu không đọc được).</summary>
    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string t = tag.Trim().TrimStart('v', 'V');
        int cut = t.IndexOfAny(new[] { '-', '+', ' ' });
        if (cut >= 0) t = t.Substring(0, cut);
        if (t.IndexOf('.') < 0) t += ".0";
        return Version.TryParse(t, out var v) ? v : null;
    }

    public static UpdateResult Compare(string tag, string url, Version current)
    {
        var latest = ParseTag(tag);
        if (latest == null) return new UpdateResult { State = UpdateState.Unavailable, Reason = "tag" };
        return new UpdateResult { State = latest > current ? UpdateState.Newer : UpdateState.UpToDate, Latest = latest.ToString(3), Url = string.IsNullOrEmpty(url) ? ReleasesPage : url };
    }

    /// <summary>Đọc JSON từ GitHub API; ném WebException khi 404 v.v.</summary>
    private static async Task<Dictionary<string, object>> GetJsonAsync(string path)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
        using var wc = new WebClient { Encoding = System.Text.Encoding.UTF8 };
        wc.Headers[HttpRequestHeader.UserAgent] = "KeepOffline-UpdateCheck";
        wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
        var dl = wc.DownloadStringTaskAsync("https://api.github.com/repos/" + Repo + path);
        if (await Task.WhenAny(dl, Task.Delay(10000)) != dl) { wc.CancelAsync(); throw new TimeoutException(); }
        return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(await dl);
    }

    private static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";

    /// <summary>Lấy file .zip trong danh sách assets của bản phát hành (chỉ nhận địa chỉ thuộc repo này).</summary>
    public static string PickAsset(Dictionary<string, object> release)
    {
        if (release.TryGetValue("assets", out var a) && a is System.Collections.IEnumerable list)
            foreach (var x in list)
                if (x is Dictionary<string, object> d && Str(d, "name").EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    string url = Str(d, "browser_download_url");
                    if (Updater.IsTrustedAsset(url)) return url;
                }
        return string.Empty;
    }

    public static async Task<UpdateResult> CheckAsync()
    {
        try
        {
            var d = await GetJsonAsync("/releases/latest");   // 404: chưa có bản phát hành
            var r = Compare(Str(d, "tag_name"), Str(d, "html_url"), Current);
            r.Notes = Str(d, "body");
            r.AssetUrl = PickAsset(d);
            return r;
        }
        catch (Exception ex)
        {
            string code = (ex as WebException)?.Response is HttpWebResponse r ? ((int)r.StatusCode).ToString() : ex.GetType().Name;
            return new UpdateResult { State = UpdateState.Unavailable, Reason = code };
        }
    }

    /// <summary>Ghi chú của đúng phiên bản đang chạy (dùng cho "Có gì mới" sau khi cập nhật). Rỗng nếu không lấy được.</summary>
    public static async Task<string> FetchNotesAsync(Version v)
    {
        try { return Str(await GetJsonAsync("/releases/tags/v" + v.ToString(3)), "body"); }
        catch { return string.Empty; }
    }
}
