using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace KeepOffline.Services;

internal sealed class PackageData
{
    public string SourceName { get; set; } = string.Empty;
    public string ExportedAt { get; set; } = string.Empty;
    public List<NoteItem> Notes { get; set; } = new();
}

/// <summary>
/// Gói .keepoffline: "KOFF1" | salt(16) | iv(16) | AES-256-CBC(JSON) | HMAC-SHA256(tất cả phần trước).
/// Khóa suy ra từ mật khẩu bằng PBKDF2, nên mang sang máy khác vẫn mở được (khác DPAPI chỉ dùng trên máy này).
/// </summary>
internal static class NotePackage
{
    private const string Magic = "KOFF1";
    private const int Iterations = 150_000;
    private static readonly JavaScriptSerializer Serializer = new() { MaxJsonLength = int.MaxValue };

    public static void Write(string path, string password, string sourceName, IEnumerable<NoteItem> notes)
    {
        var data = new PackageData
        {
            SourceName = sourceName,
            ExportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Notes = notes.ToList()
        };
        byte[] plain = Encoding.UTF8.GetBytes(Serializer.Serialize(data));

        byte[] salt = RandomBytes(16);
        byte[] iv = RandomBytes(16);
        DeriveKeys(password, salt, out byte[] encKey, out byte[] macKey);

        byte[] cipher;
        using (var aes = Aes.Create())
        {
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var enc = aes.CreateEncryptor();
            cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
        }

        using var ms = new MemoryStream();
        byte[] magic = Encoding.ASCII.GetBytes(Magic);
        ms.Write(magic, 0, magic.Length);
        ms.Write(salt, 0, salt.Length);
        ms.Write(iv, 0, iv.Length);
        ms.Write(cipher, 0, cipher.Length);
        byte[] body = ms.ToArray();
        using var hmac = new HMACSHA256(macKey);
        byte[] tag = hmac.ComputeHash(body);

        using var fs = File.Create(path);
        fs.Write(body, 0, body.Length);
        fs.Write(tag, 0, tag.Length);
    }

    /// <exception cref="InvalidDataException">Sai mật khẩu hoặc file không hợp lệ/bị sửa.</exception>
    public static PackageData Read(string path, string password)
    {
        byte[] all = File.ReadAllBytes(path);
        int headerLen = Magic.Length + 16 + 16;
        if (all.Length < headerLen + 16 + 32 || Encoding.ASCII.GetString(all, 0, Magic.Length) != Magic)
        {
            throw new InvalidDataException(Loc.T("Không phải file .keepoffline hợp lệ."));
        }

        byte[] salt = new byte[16];
        byte[] iv = new byte[16];
        Buffer.BlockCopy(all, Magic.Length, salt, 0, 16);
        Buffer.BlockCopy(all, Magic.Length + 16, iv, 0, 16);
        DeriveKeys(password, salt, out byte[] encKey, out byte[] macKey);

        int bodyLen = all.Length - 32;
        byte[] body = new byte[bodyLen];
        Buffer.BlockCopy(all, 0, body, 0, bodyLen);
        byte[] tag = new byte[32];
        Buffer.BlockCopy(all, bodyLen, tag, 0, 32);

        using (var hmac = new HMACSHA256(macKey))
        {
            byte[] expected = hmac.ComputeHash(body);
            int diff = 0;
            for (int i = 0; i < 32; i++) diff |= expected[i] ^ tag[i];
            if (diff != 0) throw new InvalidDataException(Loc.T("Sai mật khẩu hoặc file bị hỏng."));
        }

        byte[] plain;
        try
        {
            using var aes = Aes.Create();
            aes.Key = encKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            using var dec = aes.CreateDecryptor();
            plain = dec.TransformFinalBlock(body, headerLen, bodyLen - headerLen);
        }
        catch (CryptographicException)
        {
            throw new InvalidDataException(Loc.T("Sai mật khẩu hoặc file bị hỏng."));
        }

        return Serializer.Deserialize<PackageData>(Encoding.UTF8.GetString(plain)) ?? new PackageData();
    }

    private static void DeriveKeys(string password, byte[] salt, out byte[] encKey, out byte[] macKey)
    {
        using var kdf = new Rfc2898DeriveBytes(password, salt, Iterations);
        encKey = kdf.GetBytes(32);
        macKey = kdf.GetBytes(32);
    }

    private static byte[] RandomBytes(int n)
    {
        byte[] b = new byte[n];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(b);
        return b;
    }
}
