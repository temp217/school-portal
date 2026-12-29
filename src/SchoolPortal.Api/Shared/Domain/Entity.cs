using SchoolPortal.Api.Modules.Schools;

namespace SchoolPortal.Api.Shared.Domain;

/// <summary>What every table has.</summary>
public abstract class Entity
{
    // Version 7 ids are in time order, which keeps the database indexes fast.
    public Guid Id { get; init; } = Guid.CreateVersion7();

    /// <summary>Filled in by AppDbContext when the row is first saved.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// A row that belongs to one school. AppDbContext filters these by school in every query.
/// </summary>
public abstract class SchoolEntity : Entity
{
    public Guid SchoolId { get; set; }
    public School School { get; set; } = null!;
}
