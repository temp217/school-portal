using System.Security.Cryptography;
using System.Text;

namespace SchoolPortal.Api.Shared.Security;

/// <summary>Makes invite codes and refresh tokens. Only their hashes are saved.</summary>
public sealed class Secrets(JwtSettings settings)
{
    // No 0, O, 1 or I, because people read these aloud.
    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string NewInviteCode() => RandomNumberGenerator.GetString(CodeLetters, 8);
    public static string NewRefreshToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// Uses the server key, because a code is short enough to guess from a plain hash if the
    /// database ever leaks.
    /// </summary>
    public string Hash(string secret) => Convert.ToHexString(HMACSHA256.HashData(
        settings.Key, Encoding.UTF8.GetBytes(secret.Trim().ToUpperInvariant())));
}
