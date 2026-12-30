using System.Security.Cryptography;

namespace GeziraClubDine.Services;

public interface IPasswordHashingService
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

/// <summary>
/// PBKDF2-HMAC-SHA256 password hashing with per-password random salt and fixed-time verification.
/// Format: PBKDF2$SHA256$&lt;iterations&gt;$&lt;base64Salt&gt;$&lt;base64Hash&gt;
/// </summary>
public sealed class PasswordHashingService : IPasswordHashingService
{
    private const int SaltSizeBytes = 16;
    private const int KeySizeBytes = 32;
    private const int DefaultIterations = 100_000;
    private const string Prefix = "PBKDF2";
    private const string Algorithm = "SHA256";

    public string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ArgumentException("Password cannot be empty.", nameof(password));

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            DefaultIterations,
            HashAlgorithmName.SHA256,
            KeySizeBytes);

        return $"{Prefix}${Algorithm}${DefaultIterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        var parts = storedHash.Split('$');
        if (parts.Length != 5 ||
            !string.Equals(parts[0], Prefix, StringComparison.Ordinal) ||
            !string.Equals(parts[1], Algorithm, StringComparison.Ordinal) ||
            !int.TryParse(parts[2], out var iterations) ||
            iterations < 10_000)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[3]);
            var expectedHash = Convert.FromBase64String(parts[4]);
            if (salt.Length < 8 || expectedHash.Length < 16)
                return false;

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
