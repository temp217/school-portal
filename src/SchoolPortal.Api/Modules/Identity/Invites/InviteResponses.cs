namespace SchoolPortal.Api.Modules.Identity;

/// <summary>Give the code to the person yourself. It is shown only this once.</summary>
public sealed record InviteCodeResponse(Guid InviteId, string Code, DateTimeOffset ExpiresAt);

public enum InviteState { Waiting, Accepted, Expired, Cancelled }

public sealed record InviteResponse(
    Guid Id, string FullName, string Phone, SchoolRole Role, Guid? StudentId, string? StudentName,
    InviteState State, bool CanEdit, DateTimeOffset ExpiresAt);
