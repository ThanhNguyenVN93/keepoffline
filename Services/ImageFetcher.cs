using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;

namespace KeepOffline.Services;

/// <summary>
/// Lấy ảnh đính kèm của ghi chú: JS trong trang Keep không fetch được ảnh (CORS) nên đọc thẳng nội dung tài nguyên
/// của trang qua CDP (Page.getResourceContent), rồi thu nhỏ để bản sao lưu không phình to. Mọi lỗi đều bị nuốt: ảnh chỉ là phần thêm.
/// </summary>
internal static class ImageFetcher
{
    public const int MaxPerNote = 6;
    public const int MaxFetchPerSnapshot = 24;
    private const int MaxSide = 900;
    private const int MaxBytes = 700_000;
    private static readonly JavaScriptSerializer Json = new() { MaxJsonLength = int.MaxValue };

    /// <summary>Thu nhỏ ảnh về tối đa 900px cạnh dài, mã hóa JPEG; ảnh đã nhỏ (≤150 KB) giữ nguyên. Trả null nếu không đọc được hoặc vẫn quá lớn.</summary>
    public static Attachment? Shrink(byte[] raw, string mime, string url)
    {
        try
        {
            if (raw.Length == 0) return null;
            if (raw.Length <= 150_000) return new Attachment { Url = url, Mime = string.IsNullOrEmpty(mime) ? "image/png" : mime, Data = Convert.ToBase64String(raw) };
            using var ms = new MemoryStream(raw);
            using var src = Image.FromStream(ms);
            double k = Math.Min(1.0, (double)MaxSide / Math.Max(src.Width, src.Height));
            int w = Math.Max(1, (int)(src.Width * k)), h = Math.Max(1, (int)(src.Height * k));
            using var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(src, 0, 0, w, h);
            }
            var enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
            using var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 75L);
            using var outMs = new MemoryStream();
            bmp.Save(outMs, enc, ep);
            if (outMs.Length > MaxBytes) return null;
            return new Attachment { Url = url, Mime = "image/jpeg", Data = Convert.ToBase64String(outMs.ToArray()) };
        }
        catch { return null; }
    }

    /// <summary>Gắn ảnh cho các ghi chú online: dùng lại ảnh đã lưu (cùng URL), chỉ tải ảnh mới.</summary>
    public static async Task AttachAsync(CoreWebView2 web, List<NoteItem> notes, IEnumerable<NoteItem> old)
    {
        try
        {
            var cache = new Dictionary<string, Attachment>();
            foreach (var o in old) foreach (var a in o.Images) if (!string.IsNullOrEmpty(a.Url)) cache[a.Url] = a;

            var need = new List<string>();
            foreach (var n in notes)
                foreach (string u in n.ImageUrls.Take(MaxPerNote))
                    if (!cache.ContainsKey(u) && !need.Contains(u)) need.Add(u);

            if (need.Count > 0)
            {
                await Cdp(web, "Page.enable", "{}");
                using var doc = await Cdp(web, "Page.getResourceTree", "{}");
                var tree = Json.Deserialize<Dictionary<string, object>>(doc.json);
                var frameTree = (Dictionary<string, object>)tree["frameTree"];
                string frameId = (string)((Dictionary<string, object>)frameTree["frame"])["id"];
                var known = new HashSet<string>();
                if (frameTree.TryGetValue("resources", out var res) && res is System.Collections.IEnumerable list)
                    foreach (var r in list) if (r is Dictionary<string, object> d && d.TryGetValue("url", out var u)) known.Add(u?.ToString() ?? "");

                int fetched = 0;
                foreach (string u in need)
                {
                    if (fetched >= MaxFetchPerSnapshot || !known.Contains(u)) continue;
                    fetched++;
                    try
                    {
                        using var c = await Cdp(web, "Page.getResourceContent", Json.Serialize(new { frameId, url = u }));
                        var cd = Json.Deserialize<Dictionary<string, object>>(c.json);
                        if (cd == null || !cd.TryGetValue("content", out var content) || content == null) continue;
                        bool b64 = cd.TryGetValue("base64Encoded", out var be) && be is bool bb && bb;
                        byte[] raw = b64 ? Convert.FromBase64String(content.ToString()!) : System.Text.Encoding.UTF8.GetBytes(content.ToString()!);
                        var att = Shrink(raw, GuessMime(raw), u);
                        if (att != null) cache[u] = att;
                    }
                    catch (Exception ex) { Log.Warn("Lấy ảnh đính kèm lỗi: " + ex.Message); }
                }
            }

            foreach (var n in notes)
            {
                n.Images = n.ImageUrls.Take(MaxPerNote).Where(cache.ContainsKey).Select(u => cache[u]).ToList();
            }
        }
        catch (Exception ex) { Log.Warn("Gắn ảnh đính kèm lỗi: " + ex.Message); }
    }

    private sealed class Doc : IDisposable { public string json = ""; public void Dispose() { } }

    private static async Task<Doc> Cdp(CoreWebView2 web, string method, string args) => new Doc { json = await web.CallDevToolsProtocolMethodAsync(method, args) };

    public static string GuessMime(byte[] b)
    {
        if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8) return "image/jpeg";
        if (b.Length > 4 && b[0] == 0x89 && b[1] == 0x50) return "image/png";
        if (b.Length > 3 && b[0] == 0x47 && b[1] == 0x49) return "image/gif";
        if (b.Length > 12 && b[8] == 0x57 && b[9] == 0x45) return "image/webp";
        return "image/png";
    }
}
