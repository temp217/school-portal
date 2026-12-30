namespace SchoolPortal.Api.Modules.Schools;

/// <summary>What anybody may see before logging in. Never add anything private, such as the address.</summary>
public sealed record BrandingResponse(Guid Id, string Name, string JoinCode, string? LogoUrl, ThemeResponse? Theme)
{
    public static BrandingResponse From(SchoolResponse school) =>
        new(school.Id, school.Name, school.JoinCode, school.LogoUrl, school.Theme);
}
