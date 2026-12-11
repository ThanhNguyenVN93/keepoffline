using System;
using System.Security.Cryptography;

namespace KeepOffline.Services;

/// <summary>Băm và kiểm tra mật khẩu khóa app (PBKDF2-SHA1, 120k vòng, salt ngẫu nhiên).</summary>
internal static class AppLock
{
    private const int Iterations = 120_000;

    public static void SetPassword(AppSettings s, string password)
    {
        byte[] salt = new byte[16];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
        s.LockSalt = Convert.ToBase64String(salt);
        s.LockHash = Convert.ToBase64String(Derive(password, salt));
    }

    public static void Clear(AppSettings s)
    {
        s.LockSalt = string.Empty;
        s.LockHash = string.Empty;
    }

    public static bool IsEnabled(AppSettings s) => !string.IsNullOrEmpty(s.LockHash) && !string.IsNullOrEmpty(s.LockSalt);

    public static bool Verify(AppSettings s, string password)
    {
        if (!IsEnabled(s)) return true;
        byte[] expected = Convert.FromBase64String(s.LockHash);
        byte[] actual = Derive(password, Convert.FromBase64String(s.LockSalt));
        int diff = expected.Length ^ actual.Length;
        for (int i = 0; i < expected.Length && i < actual.Length; i++) diff |= expected[i] ^ actual[i];
        return diff == 0;
    }

    private static byte[] Derive(string password, byte[] salt)
    {
        using var kdf = new Rfc2898DeriveBytes(password, salt, Iterations);
        return kdf.GetBytes(32);
    }
}
