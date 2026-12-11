using System;
using System.Collections.Generic;
using System.Globalization;

namespace KeepOffline;

/// <summary>
/// Đa ngôn ngữ (Vi/En). Khóa là chính câu tiếng Việt gốc: thiếu bản dịch thì trả về nguyên câu Việt
/// (dự phòng, không bao giờ hiện chuỗi rỗng/khóa trần). Đổi ngôn ngữ cần khởi động lại app.
/// </summary>
public static class Loc
{
    /// <summary>"vi" hoặc "en" (ngôn ngữ đang dùng thực tế).</summary>
    public static string Lang { get; private set; } = "vi";

    /// <summary>setting: "auto" (theo Windows), "vi" hoặc "en".</summary>
    public static void Init(string? setting)
    {
        string s = (setting ?? "auto").Trim().ToLowerInvariant();
        if (s != "vi" && s != "en")
        {
            string ui = "vi";
            try { ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; } catch { }
            s = ui == "vi" ? "vi" : "en";
        }
        Lang = s;
    }

    public static string T(string vi)
    {
        if (Lang == "vi" || string.IsNullOrEmpty(vi)) return vi;
        return LocEn.Map.TryGetValue(vi, out var en) ? en : vi;
    }

    public static string F(string vi, params object?[] args)
    {
        string fmt = T(vi);
        try { return string.Format(fmt, args); }
        catch (FormatException) { try { return string.Format(vi, args); } catch (FormatException) { return fmt; } }
    }
}
