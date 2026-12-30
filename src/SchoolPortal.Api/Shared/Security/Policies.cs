using Microsoft.AspNetCore.Authorization;

namespace SchoolPortal.Api.Shared.Security;

/// <summary>
/// The rules endpoints can ask for. They run before validation and before the endpoint. The ones
/// about a class or a child read {classId} or {studentId} from the URL.
/// </summary>
public static class Policies
{
    public const string Proprietor = nameof(Proprietor);
    public const string Head = nameof(Head);
    public const string Manager = nameof(Manager);
    public const string Office = nameof(Office);
    public const string Gate = nameof(Gate);
    public const string Teacher = nameof(Teacher);
    public const string Staff = nameof(Staff);
    public const string Parent = nameof(Parent);
    public const string Member = nameof(Member);

    /// <summary>The class teacher of {classId}.</summary>
    public const string ClassTeacher = nameof(ClassTeacher);

    /// <summary>The class teacher of {classId}, or the head. They choose who is in the class, and open its
    /// approved results for parents.</summary>
    public const string ClassPlacer = nameof(ClassPlacer);

    /// <summary>Any teacher in {classId}, for their own subjects.</summary>
    public const string ClassMarker = nameof(ClassMarker);

    /// <summary>Any teacher in {classId}, or the proprietor, head or office.</summary>
    public const string ClassViewer = nameof(ClassViewer);

    /// <summary>The class teacher of {studentId} this term.</summary>
    public const string ChildClassTeacher = nameof(ChildClassTeacher);

    /// <summary>A linked parent, a teacher of the child, or the proprietor, head or office.</summary>
    public const string ChildViewer = nameof(ChildViewer);

    /// <summary>A teacher of the child, or the proprietor, head or office. Not parents.</summary>
    public const string ChildStaff = nameof(ChildStaff);

    /// <summary>A teacher of the child, the head or the office. The proprietor only looks.</summary>
    public const string ChildCard = nameof(ChildCard);

    /// <summary>A parent linked to {studentId}.</summary>
    public const string ChildParent = nameof(ChildParent);

    public static void AddSchoolPolicies(this AuthorizationBuilder authorization)
    {
        void Add(string name, Func<SchoolAccess, HttpContext, Task<bool>> isAllowed) =>
            authorization.AddPolicy(name, policy => policy.RequireAuthenticatedUser()
                .AddRequirements(new AccessRequirement(isAllowed)));

        Add(Proprietor, (access, _) => access.HasRole(SchoolRole.Proprietor));
        Add(Head, (access, _) => access.HasRole(SchoolRole.Head));
        Add(Manager, (access, _) => access.HasRole(SchoolAccess.Managers));
        Add(Office, (access, _) => access.HasRole(SchoolAccess.Office));
        Add(Gate, (access, _) => access.HasRole(SchoolRole.Gate, SchoolRole.Office));
        Add(Teacher, (access, _) => access.HasRole(SchoolRole.Teacher));
        Add(Staff, (access, _) => access.HasRole(SchoolAccess.Staff));
        Add(Parent, (access, _) => access.HasRole(SchoolRole.Parent));
        Add(Member, (access, _) => access.HasRole([.. SchoolAccess.Staff, SchoolRole.Parent]));

        Add(ClassTeacher, async (access, http) => Id(http, "classId") is { } id && await access.IsClassTeacher(id));
        Add(ClassPlacer, async (access, http) => Id(http, "classId") is { } id
            && (await access.HasRole(SchoolRole.Head) || await access.IsClassTeacher(id)));
        Add(ClassMarker, async (access, http) => Id(http, "classId") is { } id && await access.TeachesIn(id));
        Add(ClassViewer, async (access, http) => Id(http, "classId") is { } id
            && (await access.HasRole(SchoolAccess.Office) || await access.TeachesIn(id)));

        Add(ChildClassTeacher, async (access, http) =>
            Id(http, "studentId") is { } id && await access.IsClassTeacherOf(id));
        Add(ChildParent, async (access, http) => Id(http, "studentId") is { } id && await access.IsParentOf(id));
        Add(ChildStaff, async (access, http) => Id(http, "studentId") is { } id
            && (await access.HasRole(SchoolAccess.Office) || await access.TeachesPupil(id)));
        Add(ChildCard, async (access, http) => Id(http, "studentId") is { } id
            && (await access.HasRole(SchoolAccess.Desk) || await access.TeachesPupil(id)));
        Add(ChildViewer, async (access, http) => Id(http, "studentId") is { } id
            && (await access.IsParentOf(id) || await access.HasRole(SchoolAccess.Office)
                || await access.TeachesPupil(id)));
    }

    private static Guid? Id(HttpContext http, string name) =>
        Guid.TryParse(http.GetRouteValue(name)?.ToString(), out var id) ? id : null;
}

public sealed record AccessRequirement(Func<SchoolAccess, HttpContext, Task<bool>> IsAllowed)
    : IAuthorizationRequirement;

public sealed class AccessHandler(SchoolAccess access) : AuthorizationHandler<AccessRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, AccessRequirement requirement)
    {
        // Without this check, a request with no login would still reach the database.
        if (context.User.Identity?.IsAuthenticated == true && context.Resource is HttpContext http
            && await requirement.IsAllowed(access, http))
            context.Succeed(requirement);
    }
}
