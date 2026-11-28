using System.Security.Cryptography;
using System.Text;

namespace sklad.Services;

// Хешування паролів: SHA-256 від (сіль + пароль). Сіль унікальна для кожного користувача.
public static class PasswordHasher
{
    public static string GenerateSalt()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(bytes);
    }

    public static string Hash(string password, string salt)
    {
        byte[] data = Encoding.UTF8.GetBytes(salt + password);
        byte[] hash = SHA256.HashData(data);
        return Convert.ToHexString(hash);
    }

    public static bool Verify(string password, string salt, string expectedHash)
    {
        byte[] actual = Encoding.UTF8.GetBytes(Hash(password, salt));
        byte[] expected = Encoding.UTF8.GetBytes(expectedHash);

        // Порівняння за постійний час — щоб не «підказувати» хеш за часом відповіді.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
