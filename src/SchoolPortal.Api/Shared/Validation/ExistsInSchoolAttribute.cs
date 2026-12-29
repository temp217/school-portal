using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SchoolPortal.Api.Shared.Database;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Api.Shared.Validation;

/// <summary>
/// The id must be a row in the current school. Put it on every id that a request sends, because
/// AppDbContext checks the row being saved but not the ids inside it.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class ExistsInSchoolAttribute<T> : AsyncValidationAttribute where T : SchoolEntity
{
    protected override async Task<ValidationResult?> IsValidAsync(
        object? value, ValidationContext context, CancellationToken stop)
    {
        // An optional id that was left out. Use [Required] or "required" when it must be sent.
        if (value is not Guid id)
            return ValidationResult.Success;

        // ASP.NET Core validates properties at the same time, and a DbContext can only run one
        // query at a time. So each check gets its own.
        await using var scope = context.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // The same message for "no such row" and "another school's row", so neither is revealed.
        return await db.Set<T>().AnyAsync(row => row.Id == id, stop)
            ? ValidationResult.Success
            : new ValidationResult("Not found in this school.", [context.MemberName!]);
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
        throw new NotSupportedException("This check reads the database, so it must run async.");
}
