namespace SchoolPortal.Api.Shared.Database;

/// <summary>
/// Creates or updates the tables on a live server, before the new version starts:
/// dotnet SchoolPortal.Api.dll migrate
/// </summary>
public static class MigrateCommand
{
    public const string Name = "migrate";

    public static async Task<int> Run(IServiceProvider services, TextWriter output)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database;
        var waiting = (await database.GetPendingMigrationsAsync()).ToList();
        await database.MigrateAsync();
        await output.WriteLineAsync(waiting.Count == 0
            ? "The tables are up to date." : $"Applied: {string.Join(", ", waiting)}");
        return 0;
    }
}
