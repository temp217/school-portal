namespace SchoolPortal.Api.Modules.Students;

/// <summary>Private storage for photos. Swap this for cloud storage when the API goes live.</summary>
public interface IPhotoStore
{
    Task Save(string key, byte[] photo, CancellationToken stop);

    /// <summary>Null when the file is missing.</summary>
    Stream? Open(string key);
    void Delete(string key);
}

/// <summary>A folder on the server that the web server never serves directly.</summary>
public sealed class FolderPhotoStore(IConfiguration configuration, IHostEnvironment host) : IPhotoStore
{
    private readonly string root = Path.GetFullPath(
        configuration["Storage:PhotoFolder"] ?? "App_Data/photos", host.ContentRootPath);

    public async Task Save(string key, byte[] photo, CancellationToken stop)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, photo, stop);
    }

    public Stream? Open(string key) => File.Exists(PathOf(key)) ? File.OpenRead(PathOf(key)) : null;

    public void Delete(string key) => File.Delete(PathOf(key));

    // Keys are made by the API, never by a person, but check anyway.
    private string PathOf(string key)
    {
        var path = Path.GetFullPath(key, root);
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? path
            : throw new InvalidOperationException("The photo key points outside the photo folder.");
    }
}
