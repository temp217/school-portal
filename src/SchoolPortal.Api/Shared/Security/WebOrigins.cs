namespace SchoolPortal.Api.Shared.Security;

/// <summary>
/// The web addresses whose pages may call the API from a browser, from Cors:Origins in the settings.
/// None are allowed unless listed. Phone apps do not need this. Cookies are not allowed, because the
/// login is a header.
/// </summary>
public static class WebOrigins
{
    public static void AddWebOrigins(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
    }
}
