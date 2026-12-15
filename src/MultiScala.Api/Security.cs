using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace MultiScala.Api;

public static class PasswordHash
{
    private const int Iterations = 600_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    public static string Create(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"pbkdf2-sha256${Iterations}${WebEncoders.Base64UrlEncode(salt)}${WebEncoders.Base64UrlEncode(hash)}";
    }

    public static bool Verify(string password, string encoded)
    {
        try
        {
            var parts = encoded.Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" || !int.TryParse(parts[1], out var iterations) || iterations < 100_000 || iterations > 2_000_000) return false;
            var salt = WebEncoders.Base64UrlDecode(parts[2]);
            var expected = WebEncoders.Base64UrlDecode(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
        catch (ArgumentException) { return false; }
    }
}

public sealed class LoginThrottle
{
    private readonly object _gate = new();
    private readonly Dictionary<string, (int Count, DateTimeOffset Since, DateTimeOffset? LockedUntil)> _attempts = new();
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(10);

    public bool IsLocked(string key)
    {
        lock (_gate)
        {
            if (!_attempts.TryGetValue(key, out var state)) return false;
            if (state.LockedUntil is { } until && until > DateTimeOffset.UtcNow) return true;
            if (state.Since + Window <= DateTimeOffset.UtcNow) _attempts.Remove(key);
            return false;
        }
    }

    public void Failure(string key)
    {
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (!_attempts.TryGetValue(key, out var state) || state.Since + Window <= now) state = (0, now, null);
            state.Count++;
            if (state.Count >= 5) state.LockedUntil = now + LockDuration;
            _attempts[key] = state;
        }
    }

    public void Success(string key) { lock (_gate) _attempts.Remove(key); }
}
