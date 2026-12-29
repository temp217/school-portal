using System.Security.Cryptography;

namespace SchoolPortal.Api.Modules.Schools;

/// <summary>
/// For the platform owner only, run on the server. It is not an endpoint, so nobody can reach it
/// from the internet:
/// dotnet run -- create-school --name "Hope School" --owner "Ada Obi" --phone +2348012345678
/// </summary>
public static class CreateSchoolCommand
{
    public const string Name = "create-school";

    public static async Task<int> Run(IServiceProvider services, IConfiguration options, TextWriter output)
    {
        string? name = options["name"], owner = options["owner"], phone = options["phone"];
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(owner)
            || !new InternationalPhoneAttribute().IsValid(phone) || string.IsNullOrEmpty(phone))
        {
            await output.WriteLineAsync(
                $"Use: {Name} --name \"School name\" --owner \"Full name\" --phone +2348012345678");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proprietor = await db.Users.SingleOrDefaultAsync(user => user.Phone == phone);
        if (proprietor is null)
            db.Users.Add(proprietor = new User { FullName = owner, Phone = phone });

        var school = new School
        {
            Name = name, Proprietor = proprietor,
            JoinCode = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 6)
        };
        var invite = new Invite
        {
            School = school, FullName = owner, Phone = phone, Role = SchoolRole.Proprietor,
            InvitedBy = proprietor, CodeHash = ""
        };
        var code = scope.ServiceProvider.GetRequiredService<InviteService>().GiveCode(invite);
        db.AddRange(school, invite);
        await db.SaveChangesAsync();

        await output.WriteLineAsync($"Created {name}. Join code: {school.JoinCode}");
        await output.WriteLineAsync($"Give {owner} this invite code: {code.Code} (expires {code.ExpiresAt:yyyy-MM-dd})");
        return 0;
    }
}
