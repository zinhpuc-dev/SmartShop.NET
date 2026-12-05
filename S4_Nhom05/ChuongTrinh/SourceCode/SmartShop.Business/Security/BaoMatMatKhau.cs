using System.Security.Cryptography;
using System.Buffers.Binary;

// Mục đích: Tạo, xác minh và chuyển đổi định dạng băm mật khẩu.
namespace SmartShop.Business.Security;

public static class PasswordSecurity
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 120_000;

    public static (string Salt, string Hash) CreateHash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return (Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    // Giải thích: So sánh mật khẩu với salt và hash đã lưu.
    public static bool Verify(string password, string saltBase64, string hashBase64)
    {
        try
        {
            var salt = Convert.FromBase64String(saltBase64);
            var expected = Convert.FromBase64String(hashBase64);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // Giải thích: Đọc salt và hash từ chuỗi định dạng Identity V3.
    public static bool TryReadIdentityV3Hash(string encodedHash, out string saltBase64, out string hashBase64)
    {
        saltBase64 = string.Empty;
        hashBase64 = string.Empty;
        try
        {
            var bytes = Convert.FromBase64String(encodedHash);
            if (bytes.Length < 14 || bytes[0] != 1) return false;
            var prf = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(1, 4));
            var iterations = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(5, 4));
            var saltLength = checked((int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(9, 4)));
            if (prf != 1 || iterations != Iterations || saltLength < 16 || bytes.Length <= 13 + saltLength) return false;

            saltBase64 = Convert.ToBase64String(bytes, 13, saltLength);
            hashBase64 = Convert.ToBase64String(bytes, 13 + saltLength, bytes.Length - 13 - saltLength);
            return true;
        }
        catch (Exception exception) when (exception is FormatException or ArgumentOutOfRangeException or OverflowException)
        {
            return false;
        }
    }

    // Giải thích: Đóng gói salt/hash theo định dạng Identity V3.
    public static string ToIdentityV3Hash(string saltBase64, string hashBase64)
    {
        var salt = Convert.FromBase64String(saltBase64);
        var hash = Convert.FromBase64String(hashBase64);
        var encoded = new byte[13 + salt.Length + hash.Length];
        encoded[0] = 1;
        BinaryPrimitives.WriteUInt32BigEndian(encoded.AsSpan(1, 4), 1); // HMAC-SHA256
        BinaryPrimitives.WriteUInt32BigEndian(encoded.AsSpan(5, 4), Iterations);
        BinaryPrimitives.WriteUInt32BigEndian(encoded.AsSpan(9, 4), (uint)salt.Length);
        salt.CopyTo(encoded, 13);
        hash.CopyTo(encoded, 13 + salt.Length);
        return Convert.ToBase64String(encoded);
    }
}
