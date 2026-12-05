using System.Security.Cryptography;
using System.Text;

namespace Recipts_Verification.Services;

public static class PasswordHasher
{
    /// <summary>
    /// Matches SQL Server: HASHBYTES('SHA2_512', @Salt + CONVERT(varbinary(...), @Password))
    /// where @Password is nvarchar (UTF-16 LE).
    /// </summary>
    public static byte[] Hash(string password, byte[] salt)
    {
        var passwordBytes = Encoding.Unicode.GetBytes(password);
        var combined = new byte[salt.Length + passwordBytes.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        Buffer.BlockCopy(passwordBytes, 0, combined, salt.Length, passwordBytes.Length);
        return SHA512.HashData(combined);
    }

    public static bool Verify(string password, byte[] salt, byte[] expectedHash)
    {
        var actual = Hash(password, salt);
        return CryptographicOperations.FixedTimeEquals(actual, expectedHash);
    }

    public static byte[] CreateSalt(int size = 16)
    {
        var salt = new byte[size];
        RandomNumberGenerator.Fill(salt);
        return salt;
    }
}
