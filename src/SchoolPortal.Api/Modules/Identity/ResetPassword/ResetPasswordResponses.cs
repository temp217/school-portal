namespace SchoolPortal.Api.Modules.Identity;

/// <summary>Pass it on to the person. They must choose their own password as soon as they log in.</summary>
public sealed record TemporaryPasswordResponse(string Password, DateTimeOffset ExpiresAt);
