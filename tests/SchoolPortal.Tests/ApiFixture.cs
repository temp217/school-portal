using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SchoolPortal.Api.Shared.Database;
using SchoolPortal.Api.Shared.Files;
using SchoolPortal.Api.Shared.Security;
using SchoolPortal.Tests;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ApiFixture))]

namespace SchoolPortal.Tests;

/// <summary>
/// The real API on a real PostgreSQL, built by the real migrations. Shared by every test, so each
/// test makes its own school instead of expecting an empty database.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Issuer = "tests";
    private readonly byte[] signingKey = RandomNumberGenerator.GetBytes(32);
    /// <summary>Kept in memory, so tests never touch the real Cloudinary account.</summary>
    public FakeFileStore Files { get; } = new();
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync()
    {
        await postgres.StartAsync();
        await using var db = OpenDatabase(null);
        await db.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        const string bearer = "Authentication:Schemes:Bearer";
        builder.UseSetting("ErrorLog", "Off");
        builder.UseSetting("ConnectionStrings:Database", postgres.GetConnectionString());
        builder.UseSetting("RateLimits:RequestsPerMinutePerAddress", "100000");
        // Tests run the sender themselves, so that they know when it has finished.
        builder.UseSetting("Alerts:RunJob", "false");
        builder.ConfigureTestServices(services => services.AddSingleton<IFileStore>(Files));
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "None");
        builder.UseSetting($"{bearer}:ValidIssuer", Issuer);
        builder.UseSetting($"{bearer}:ValidAudience", Issuer);
        builder.UseSetting($"{bearer}:SigningKeys:0:Issuer", Issuer);
        builder.UseSetting($"{bearer}:SigningKeys:0:Value", Convert.ToBase64String(signingKey));
    }

    /// <summary>The database as one school sees it. Null is setup, with no school logged in.</summary>
    public AppDbContext OpenDatabase(Guid? schoolId) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(postgres.GetConnectionString()).Options,
        new FixedSchool(schoolId));

    public HttpClient LoginAs(Guid userId, Guid schoolId)
    {
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Issuer,
            Expires = DateTime.UtcNow.AddMinutes(10),
            Claims = new Dictionary<string, object>
            {
                [CurrentUser.ClaimType] = userId.ToString(),
                [CurrentSchool.ClaimType] = schoolId.ToString()
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(signingKey), SecurityAlgorithms.HmacSha256)
        });
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await postgres.DisposeAsync();
    }

    private sealed record FixedSchool(Guid? SchoolId) : ICurrentSchool;
}
