namespace SchoolPortal.Api.Modules.Students;

public sealed record ParentResponse(
    Guid ParentId, string FullName, string Phone, Relationship Relationship, bool CanPickUp,
    DateTimeOffset? ConsentAt);

public sealed record ConsentResponse(DateTimeOffset? ConsentAt);
