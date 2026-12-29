using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Shared.Database;

namespace SchoolPortal.Api.Shared.Security;

/// <summary>The person must be an active member of the current school with this role.</summary>
public sealed record SchoolRoleRequirement(SchoolRole Role) : IAuthorizationRequirement;

/// <summary>
/// Reads the role from the database, not the token, so a removed teacher loses access at once.
/// </summary>
public sealed class SchoolRoleHandler(AppDbContext db, ICurrentUser currentUser)
    : AuthorizationHandler<SchoolRoleRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, SchoolRoleRequirement requirement)
    {
        if (currentUser.UserId is not { } userId)
            return;

        // The school filter on SchoolMembers limits this to the current school.
        if (await db.SchoolMembers.AnyAsync(member => member.UserId == userId
                && member.Role == requirement.Role && member.Status == MemberStatus.Active))
            context.Succeed(requirement);
    }
}
