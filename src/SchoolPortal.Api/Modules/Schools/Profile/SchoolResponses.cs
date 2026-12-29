namespace SchoolPortal.Api.Modules.Schools;

public sealed record SchoolResponse(Guid Id, string Name, string JoinCode, string? Address);
