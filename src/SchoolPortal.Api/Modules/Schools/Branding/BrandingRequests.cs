using System.Text.Json.Serialization;

namespace SchoolPortal.Api.Modules.Schools;

/// <summary>All five colours, each like #0B5D3B. Any other name is refused.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveThemeRequest
{
    private const string Colour = "^#[0-9A-Fa-f]{6}$";
    private const string Wrong = "Use a colour like #0B5D3B.";

    [Required, RegularExpression(Colour, ErrorMessage = Wrong)]
    public required string Primary { get; init; }

    [Required, RegularExpression(Colour, ErrorMessage = Wrong)]
    public required string Secondary { get; init; }

    [Required, RegularExpression(Colour, ErrorMessage = Wrong)]
    public required string Accent { get; init; }

    [Required, RegularExpression(Colour, ErrorMessage = Wrong)]
    public required string Background { get; init; }

    [Required, RegularExpression(Colour, ErrorMessage = Wrong)]
    public required string Text { get; init; }
}
