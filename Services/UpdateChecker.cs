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

    public static async Task<UpdateResult> CheckAsync()
    {
        try
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            using var wc = new WebClient { Encoding = System.Text.Encoding.UTF8 };
            wc.Headers[HttpRequestHeader.UserAgent] = "KeepOffline-UpdateCheck";
            wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            string json;
            var dl = wc.DownloadStringTaskAsync("https://api.github.com/repos/" + Repo + "/releases/latest");
            if (await Task.WhenAny(dl, Task.Delay(10000)) != dl) { wc.CancelAsync(); return new UpdateResult { State = UpdateState.Unavailable, Reason = "timeout" }; }
            json = await dl;   // 404: repo riêng tư hoặc chưa có bản phát hành → WebException bên dưới
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            string tag = d.TryGetValue("tag_name", out var t) ? t?.ToString() ?? "" : "";
            string url = d.TryGetValue("html_url", out var u) ? u?.ToString() ?? "" : "";
            return Compare(tag, url, Current);
        }
        catch (Exception ex)
        {
            string code = (ex as WebException)?.Response is HttpWebResponse r ? ((int)r.StatusCode).ToString() : ex.GetType().Name;
            return new UpdateResult { State = UpdateState.Unavailable, Reason = code };
        }
    }
}
