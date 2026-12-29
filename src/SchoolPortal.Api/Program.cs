using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SchoolPortal.Api.Modules.Identity;
using SchoolPortal.Api.Modules.Students;
using SchoolPortal.Api.Shared.Database;
using SchoolPortal.Api.Shared.Security;

var builder = WebApplication.CreateBuilder(args);

var connection = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database before starting the API.");

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentSchool, CurrentSchool>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddProblemDetails();

// Checks requests before the endpoint starts, including the checks that read the database.
builder.Services.AddValidation();

// Keep the claim names as they are in the token, such as "sub".
builder.Services.AddAuthentication().AddJwtBearer(jwt => jwt.MapInboundClaims = false);
builder.Services.AddScoped<IAuthorizationHandler, SchoolRoleHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Teacher, policy => policy.RequireAuthenticatedUser()
        .AddRequirements(new SchoolRoleRequirement(SchoolRole.Teacher)));

builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseExceptionHandler();

app.MapGet("/health", async (AppDbContext db, CancellationToken stop) =>
    await db.Database.CanConnectAsync(stop)
        ? Results.Ok(new { api = "running", database = "connected" })
        : Results.Json(new { api = "running", database = "not reachable" }, statusCode: 503));

app.MapAddParent();

app.Run();
