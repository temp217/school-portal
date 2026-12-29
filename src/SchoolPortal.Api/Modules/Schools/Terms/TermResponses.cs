namespace SchoolPortal.Api.Modules.Schools;

public sealed record TermResponse(
    Guid Id, string Session, TermName Name, DateOnly StartsOn, DateOnly EndsOn, bool IsCurrent);
