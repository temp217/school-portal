using System.Net;
using Microsoft.EntityFrameworkCore;
using SchoolPortal.Api.Modules.Schools;
using SchoolPortal.Api.Shared.Domain;

namespace SchoolPortal.Tests;

public class DatabaseTests(ApiFixture api)
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_says_connected()
    {
        var response = await api.CreateClient().GetAsync("/health", Stop);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"database\":\"connected\"", await response.Content.ReadAsStringAsync(Stop));
    }

    [Fact]
    public async Task Migrations_match_the_models()
    {
        await using var db = api.OpenDatabase(null);

        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(Stop));
    }

    [Fact]
    public void Every_school_table_has_the_school_filter()
    {
        using var db = api.OpenDatabase(null);
        var schoolTables = db.Model.GetEntityTypes()
            .Where(type => typeof(SchoolEntity).IsAssignableFrom(type.ClrType)).ToList();

        Assert.Equal(21, schoolTables.Count);
        Assert.All(schoolTables, type => Assert.NotEmpty(type.GetDeclaredQueryFilters()));
    }

    [Fact]
    public async Task A_school_sees_only_its_own_rows()
    {
        var mine = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);
        await using var db = api.OpenDatabase(mine.Id);

        Assert.Equal(2, await db.Students.CountAsync(Stop));
        Assert.False(await db.Students.AnyAsync(row => row.Id == theirs.PupilId, Stop));
    }

    [Fact]
    public async Task No_login_sees_no_school_rows()
    {
        await TestSchool.Create(api, Stop);
        await using var db = api.OpenDatabase(null);

        Assert.False(await db.Students.AnyAsync(Stop));
    }

    [Fact]
    public async Task Saving_a_row_for_another_school_is_blocked()
    {
        var mine = await TestSchool.Create(api, Stop);
        var theirs = await TestSchool.Create(api, Stop);
        await using var db = api.OpenDatabase(mine.Id);
        db.Subjects.Add(new Subject { SchoolId = theirs.Id, Name = "Physics" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Stop));
        Assert.Contains("another school", error.Message);
    }

    [Fact]
    public async Task A_school_can_have_only_one_current_term()
    {
        var school = await TestSchool.Create(api, Stop);
        await using var db = api.OpenDatabase(school.Id);
        db.Terms.Add(new Term
        {
            Session = "2026/2027", Name = TermName.Second, IsCurrent = true,
            StartsOn = new DateOnly(2027, 1, 11), EndsOn = new DateOnly(2027, 4, 9)
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Stop));
    }
}
