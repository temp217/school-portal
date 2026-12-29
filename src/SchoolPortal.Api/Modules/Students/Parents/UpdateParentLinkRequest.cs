namespace SchoolPortal.Api.Modules.Students;

public sealed record UpdateParentLinkRequest
{
    public required Relationship Relationship { get; init; }
    public required bool CanPickUp { get; init; }
}
