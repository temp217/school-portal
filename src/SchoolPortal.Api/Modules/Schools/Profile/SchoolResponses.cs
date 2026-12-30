namespace SchoolPortal.Api.Modules.Schools;

/// <summary>LogoUrl and Theme are empty until the proprietor sets them.</summary>
public sealed record SchoolResponse(
    Guid Id, string Name, string JoinCode, string? Address, string? LogoUrl, ThemeResponse? Theme)
{
    public static SchoolResponse From(School school, IFileStore files) =>
        new(school.Id, school.Name, school.JoinCode, school.Address,
            school.LogoKey is { } key ? files.PublicLink(key) : null,
            school.Theme is { } theme
                ? new ThemeResponse(theme.Primary, theme.Secondary, theme.Accent, theme.Background, theme.Text)
                : null);
}

public sealed record ThemeResponse(string Primary, string Secondary, string Accent, string Background, string Text);
