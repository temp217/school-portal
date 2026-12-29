using Microsoft.AspNetCore.Identity;

namespace SchoolPortal.Api.Modules.Identity;

public static class Passwords
{
    private static readonly PasswordHasher<User> Hasher = new();
    private static readonly string NobodysHash = Hasher.HashPassword(null!, Guid.NewGuid().ToString());

    public static string Hash(string password) => Hasher.HashPassword(null!, password);

    /// <summary>
    /// Takes the same time when the person does not exist, so the wait does not reveal who has a login.
    /// </summary>
    public static bool IsCorrect(User? user, string password) =>
        Hasher.VerifyHashedPassword(null!, user?.PasswordHash ?? NobodysHash, password)
            is not PasswordVerificationResult.Failed && user?.PasswordHash is not null;
}
