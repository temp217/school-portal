using System.Text;

namespace SchoolPortal.Api.Shared.Files;

public enum FileAccessLevel
{
    /// <summary>Only the API can open it. Use this for anything about a child.</summary>
    Private,

    /// <summary>Anybody with the link can open it, such as a school logo.</summary>
    Public
}

/// <summary>Where uploaded files are kept. A key is a path such as hope-school-AB12CD/logo/1f3c.png.</summary>
public interface IFileStore
{
    Task Save(string key, byte[] file, FileAccessLevel access, CancellationToken stop);

    /// <summary>Null when the file is missing.</summary>
    Task<Stream?> OpenPrivate(string key, CancellationToken stop);
    /// <summary>Null when the file is missing.</summary>
    Task<byte[]?> ReadPublic(string key, CancellationToken stop);
    string PublicLink(string key);
    Task Delete(string key, FileAccessLevel access);
}

/// <summary>Gives each school its own folder, named after the school.</summary>
public sealed class SchoolFolders(AppDbContext db, ICurrentSchool current)
{
    /// <summary>The folder of the school in the login. The caller saves the change.</summary>
    public async Task<string> Current(CancellationToken stop)
    {
        var school = await db.Schools.SingleAsync(row => row.Id == current.SchoolId, stop);
        return school.FileFolder ??= NameFor(school.Name, school.JoinCode);
    }

    /// <summary>Two schools can have the same name, so the join code keeps their folders apart.</summary>
    public static string NameFor(string schoolName, string joinCode)
    {
        var name = new StringBuilder();
        foreach (var letter in schoolName.ToLowerInvariant())
            if (char.IsAsciiLetterOrDigit(letter))
                name.Append(letter);
            else if (name.Length > 0 && name[^1] != '-')
                name.Append('-');
        var start = name.ToString(0, Math.Min(name.Length, 60)).Trim('-');
        return start.Length == 0 ? $"school-{joinCode}" : $"{start}-{joinCode}";
    }
}

/// <summary>The file storage refused a file. The reason is for our log, and people get a plain message.</summary>
public sealed class FileNotSavedException(string reason) : Exception(reason)
{
    public const string ForPeople =
        "The photo storage refused this picture. Nothing is wrong with the picture. Tell the people who run School Portal.";
}
