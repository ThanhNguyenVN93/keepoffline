using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KeepOffline.Services;

/// <summary>
/// Dò cục bộ (không gửi đi đâu) các ghi chú trông giống mật khẩu/khóa API/số thẻ để cảnh báo người dùng.
/// Heuristic: có thể báo nhầm hoặc sót, chỉ mang tính nhắc nhở.
/// </summary>
internal static class SecretScanner
{
    private static readonly Regex LabeledValue = new(
        @"(?i)(?<![\p{L}\d])(pass(word|wd)?|pwd|mật\s*khẩu|mat\s*khau|mk|passcode|otp|secret|token|api[\s_\-]?key|apikey|recovery\s*code|mã\s*khôi\s*phục)(?![\p{L}\d])\s*[:=\-]\s*\S{4,}",
        RegexOptions.Compiled);

    private static readonly Regex KnownToken = new(
        @"(?<![A-Za-z0-9])(sk-[A-Za-z0-9_\-]{16,}|gh[pousr]_[A-Za-z0-9]{20,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z_\-]{30,}|xox[baprs]-[A-Za-z0-9\-]{10,})",
        RegexOptions.Compiled);

    private static readonly Regex Jwt = new(@"eyJ[\w\-]{10,}\.[\w\-]{10,}\.[\w\-]{5,}", RegexOptions.Compiled);
    private static readonly Regex PrivateKey = new(@"-----BEGIN [A-Z ]*PRIVATE KEY-----", RegexOptions.Compiled);
    private static readonly Regex LongRandom = new(@"(?<![A-Za-z0-9+/_\-])[A-Za-z0-9+/_\-]{32,}(?![A-Za-z0-9+/_\-])", RegexOptions.Compiled);
    private static readonly Regex CardLike = new(@"(?<!\d)(?:\d[ \-]?){13,19}(?!\d)", RegexOptions.Compiled);

    /// <summary>Danh sách loại dấu hiệu tìm thấy (rỗng = có vẻ an toàn). Mã loại ổn định: password, token, jwt, key, random, card.</summary>
    public static List<string> Detect(NoteItem n)
    {
        string text = n.Title + "\n" + n.Content + "\n" + string.Join("\n", n.Checklist.Select(c => c.Text));
        var found = new List<string>();
        if (LabeledValue.IsMatch(text)) found.Add("password");
        if (KnownToken.IsMatch(text)) found.Add("token");
        if (Jwt.IsMatch(text)) found.Add("jwt");
        if (PrivateKey.IsMatch(text)) found.Add("key");
        foreach (Match m in LongRandom.Matches(text))
        {
            string s = m.Value;
            if (s.Any(char.IsDigit) && s.Any(char.IsLetter) && s.Distinct().Count() >= 12) { found.Add("random"); break; }
        }
        foreach (Match m in CardLike.Matches(text))
        {
            string digits = new string(m.Value.Where(char.IsDigit).ToArray());
            if (digits.Length >= 13 && digits.Length <= 19 && Luhn(digits)) { found.Add("card"); break; }
        }
        return found;
    }

    public static bool IsSensitive(NoteItem n) => !n.DeletedOnKeep && Detect(n).Count > 0;

    private static bool Luhn(string digits)
    {
        int sum = 0; bool alt = false;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int d = digits[i] - '0';
            if (alt) { d *= 2; if (d > 9) d -= 9; }
            sum += d; alt = !alt;
        }
        return sum % 10 == 0;
    }
}
