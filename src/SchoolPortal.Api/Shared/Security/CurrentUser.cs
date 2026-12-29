namespace SchoolPortal.Api.Shared.Security;

/// <summary>The logged-in person.</summary>
public interface ICurrentUser
{
    /// <summary>Null when nobody is logged in.</summary>
    Guid? UserId { get; }

    /// <summary>For endpoints that need a login, where there is always somebody.</summary>
    Guid Id => UserId ?? throw new InvalidOperationException("Nobody is logged in.");
}

public sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public const string ClaimType = "sub";

    public Guid? UserId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(ClaimType)?.Value, out var id) ? id : null;
}
