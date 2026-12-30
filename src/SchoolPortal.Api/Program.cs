using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using SchoolPortal.Api;
using SchoolPortal.Api.Shared.OpenApi;

var builder = WebApplication.CreateBuilder(args);
// The tests turn it off, or their errors would hide the real ones.
if (builder.Environment.IsDevelopment() && builder.Configuration["ErrorLog"] != "Off")
    ErrorLog.AddTo(builder);

var connection = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Set ConnectionStrings:Database before starting the API.");

// Shared
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(ConnectionStrings.Read(connection)));
builder.Services.AddScoped<SchoolDatabase>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SchoolClock>();
builder.Services.AddErrorHandling();
builder.Services.ConfigureHttpJsonOptions(json =>
    json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddSwagger();

// Checks requests before the endpoint starts, including the checks that read the database.
builder.Services.AddValidation();

// Logins and access
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentSchool, CurrentSchool>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<SchoolAccess>();
builder.Services.AddSingleton<JwtSettings>();
builder.Services.AddSingleton<Secrets>();
builder.Services.AddRateLimits(builder.Configuration);
builder.Services.AddWebOrigins(builder.Configuration);
builder.Services.AddDataProtection();
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, jwt =>
{
    // Keep the claim names as they are in the token, such as "sub".
    jwt.MapInboundClaims = false;
    // The default lets a token live 5 minutes longer than it says.
    jwt.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<IAuthorizationHandler, AccessHandler>();
builder.Services.AddAuthorizationBuilder()
    // An endpoint with no rule still needs a login, in case somebody forgets to add one.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddSchoolPolicies();

// Features
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<InviteService>();
builder.Services.AddScoped<ResetPasswordService>();
builder.Services.AddFileStorage();
builder.Services.AddSingleton<PhotoLinks>();
builder.Services.AddScoped<UploadStudentsService>();
builder.Services.AddScoped<UploadScoresService>();
builder.Services.AddScoped<ClassResultsService>();
builder.Services.AddScoped<GradingService>();
builder.Services.AddScoped<ReportCardService>();
builder.Services.AddScoped<AlertWriter>();

// Real alerts go out only when Push:Sender is "Expo". Otherwise development writes them to the log, and
// elsewhere they wait in the database instead of being marked as sent when they were not.
var sendsReal = builder.Configuration["Push:Sender"] == "Expo";
if (sendsReal)
    builder.Services.AddHttpClient<IPushSender, ExpoPushSender>(http => http.Timeout = TimeSpan.FromSeconds(20));
else if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<IPushSender, FakePushSender>();
if (sendsReal || builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<AlertDispatcher>();
    if (builder.Configuration.GetValue("Alerts:RunJob", true))
        builder.Services.AddHostedService<AlertJob>();
}

var app = builder.Build();

if (args is [MigrateCommand.Name])
    return await MigrateCommand.Run(app.Services, Console.Out);
if (args is [CreateSchoolCommand.Name, ..])
    return await CreateSchoolCommand.Run(app.Services, app.Configuration, Console.Out);
if (args is [ResetPasswordCommand.Name, ..])
    return await ResetPasswordCommand.Run(app.Services, app.Configuration, Console.Out);

// Stop now, not at the first login, if the signing key or the Cloudinary details are missing.
app.Services.GetRequiredService<JwtSettings>();
app.Services.GetRequiredService<IFileStore>();

app.UseErrorHandling();
// Always on in development. On a live server only when Swagger:Enabled is true.
var showsSwagger = app.Configuration.GetValue("Swagger:Enabled", app.Environment.IsDevelopment());
if (showsSwagger)
    app.UseSwaggerPage();
// Before the login check, because a browser asks for permission without sending the login.
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

if (showsSwagger)
    app.MapOpenApi().AllowAnonymous();
app.MapEndpoints();

app.Run();
return 0;
