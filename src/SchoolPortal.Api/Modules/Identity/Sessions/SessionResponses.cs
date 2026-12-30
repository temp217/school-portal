namespace SchoolPortal.Api.Modules.Identity;

/// <summary>
/// CurrentSchoolId is empty when the person belongs to several schools and must pick one, and while
/// MustChangePassword is true. Then only POST /auth/change-password is of use.
/// </summary>
public sealed record SessionResponse(
    string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken,
    Guid? CurrentSchoolId, IReadOnlyList<MySchoolResponse> Schools, bool MustChangePassword);

public sealed record MySchoolResponse(Guid SchoolId, string Name, IReadOnlyList<SchoolRole> Roles);

public sealed record MeResponse(
    Guid UserId, string FullName, string Phone, Guid? CurrentSchoolId, IReadOnlyList<MySchoolResponse> Schools);
