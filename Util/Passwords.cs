using System.Security.Cryptography;

namespace PassItOn.Util;

/// <summary>
/// PBKDF2-HMAC-SHA256 with 600,000 rounds, stored as pbkdf2_sha256$iterations$salt$hash (Lectures 3, 10 and 16).
/// The same format the Java version wrote, so every existing account still logs in.
/// </summary>
public static class Passwords
{
    private const string Prefix = "pbkdf2_sha256";
    private const int Iterations = 600_000;
    private const int SaltBytes = 16;
    private const int KeyBytes = 32;

    // checked when the email is unknown, so both login failures take the same time
    public static readonly string Dummy = Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(8)));

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeyBytes);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
    }

    public static bool Verify(string? password, string? stored)
    {
        if (password == null || stored == null) return false;
        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], out int iterations)) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, actual); // constant-time compare
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
