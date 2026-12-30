namespace SchoolPortal.Api.Modules.Identity;

/// <summary>
/// For the platform owner only, run on the server. For a proprietor, and for a person in two schools:
/// dotnet run -- reset-password --phone +2348012345678
/// </summary>
public static class ResetPasswordCommand
{
    public const string Name = "reset-password";

    public static async Task<int> Run(IServiceProvider services, IConfiguration options, TextWriter output)
    {
        var phone = options["phone"];
        if (string.IsNullOrEmpty(phone) || !new InternationalPhoneAttribute().IsValid(phone))
        {
            await output.WriteLineAsync($"Use: {Name} --phone +2348012345678");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Phone == phone);
        if (user?.PasswordHash is null)
        {
            await output.WriteLineAsync("Nobody has a login with this phone number.");
            return 1;
        }

        var schools = await scope.ServiceProvider.GetRequiredService<SessionService>().SchoolsOf(user.Id, default);
        if ((schools.Find(row => row.Roles.Contains(SchoolRole.Proprietor)) ?? schools.FirstOrDefault()) is not { } school)
        {
            await output.WriteLineAsync($"{user.FullName} does not belong to a school now.");
            return 1;
        }

        var given = await scope.ServiceProvider.GetRequiredService<ResetPasswordService>()
            .Give(user.Id, school.SchoolId, null, default);
        await output.WriteLineAsync($"{user.FullName}, {string.Join(", ", school.Roles)} at {school.Name}");
        await output.WriteLineAsync($"Temporary password: {given.Password} "
            + $"(works until {SchoolClock.ToLagos(given.ExpiresAt):yyyy-MM-dd HH:mm}, and must be changed at login)");
        return 0;
    }
}
