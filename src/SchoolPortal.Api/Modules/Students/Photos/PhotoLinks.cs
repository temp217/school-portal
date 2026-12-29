using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace SchoolPortal.Api.Modules.Students;

/// <summary>
/// Makes links that work for a few minutes without a login, so an img tag can use them. The file
/// key inside is encrypted, so it is never shown.
/// </summary>
public sealed class PhotoLinks(IDataProtectionProvider protection)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly ITimeLimitedDataProtector protector =
        protection.CreateProtector("StudentPhotos").ToTimeLimitedDataProtector();

    public string For(string fileKey) => $"/photos/{protector.Protect(fileKey, Lifetime)}";

    /// <summary>Null when the link was changed or is too old.</summary>
    public string? Read(string token)
    {
        try
        {
            return protector.Unprotect(token);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
