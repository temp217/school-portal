namespace SchoolPortal.Api.Modules.Students;

/// <summary>Link works for 10 minutes. Ask for the list again to get a new one.</summary>
public sealed record PhotoResponse(
    Guid Id, string Link, string? Caption, DateOnly? TakenOn, bool IsHidden, bool IsMain);
