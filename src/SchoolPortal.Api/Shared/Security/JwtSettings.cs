namespace SchoolPortal.Api.Shared.Security;

/// <summary>Read from Authentication:Schemes:Bearer, the same place the token check reads.</summary>
public sealed class JwtSettings
{
    public const string Section = "Authentication:Schemes:Bearer";

    public JwtSettings(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        Issuer = section["ValidIssuer"] ?? throw Missing("ValidIssuer");
        Audience = section["ValidAudience"] ?? throw Missing("ValidAudience");
        Key = Convert.FromBase64String(section["SigningKeys:0:Value"] ?? throw Missing("SigningKeys:0:Value"));
        if (Key.Length < 32)
            throw new InvalidOperationException("The signing key must be at least 32 bytes.");
    }

    public string Issuer { get; }
    public string Audience { get; }
    public byte[] Key { get; }

    private static InvalidOperationException Missing(string name) =>
        new($"Set {Section}:{name} before starting the API. The README shows how.");
}
