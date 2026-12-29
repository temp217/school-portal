namespace SchoolPortal.Api.Shared.Security;

/// <summary>The school that the logged-in person is working in.</summary>
public interface ICurrentSchool
{
    /// <summary>Null when nobody is logged in. School data then comes back empty.</summary>
    Guid? SchoolId { get; }
}

public sealed class CurrentSchool(IHttpContextAccessor http) : ICurrentSchool
{
    public const string ClaimType = "school_id";

    // The login step will put this claim in the token. It is never read from the URL or the body,
    // because a caller could change those to another school's id.
    public Guid? SchoolId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(ClaimType)?.Value, out var id) ? id : null;
}
