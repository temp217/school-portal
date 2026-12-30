using System.Net;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace SchoolPortal.Api.Shared.Files;

/// <summary>
/// Keeps files in Cloudinary. A private file is "authenticated" there, so a link without our signature
/// fails. That signed link does not expire, so it is used only by the API and never sent to anybody.
/// </summary>
public sealed class CloudinaryFileStore(Cloudinary cloudinary, IHttpClientFactory http, ILogger<CloudinaryFileStore> log)
    : IFileStore
{
    public async Task Save(string key, byte[] file, FileAccessLevel access, CancellationToken stop)
    {
        using var content = new MemoryStream(file);
        var result = await cloudinary.UploadAsync(new ImageUploadParams
        {
            File = new FileDescription(Path.GetFileName(key), content),
            PublicId = IdOf(key), Type = TypeOf(access), Overwrite = false,
            // The folder shown in the Cloudinary console. The path in the id alone does not make one.
            AssetFolder = Path.GetDirectoryName(key)
        }, stop);
        if (result.Error is { } error)
            throw new FileNotSavedException($"Cloudinary did not save the file: {error.Message}");
    }

    public async Task<Stream?> OpenPrivate(string key, CancellationToken stop)
    {
        var link = cloudinary.Api.UrlImgUp.Secure().Type(TypeOf(FileAccessLevel.Private)).Signed(true).BuildUrl(key);
        using var response = await http.CreateClient(nameof(CloudinaryFileStore)).GetAsync(link, stop);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return new MemoryStream(await response.Content.ReadAsByteArrayAsync(stop));
    }

    public async Task<byte[]?> ReadPublic(string key, CancellationToken stop)
    {
        using var response = await http.CreateClient(nameof(CloudinaryFileStore)).GetAsync(PublicLink(key), stop);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(stop);
    }

    public string PublicLink(string key) =>
        cloudinary.Api.UrlImgUp.Secure().Type(TypeOf(FileAccessLevel.Public)).BuildUrl(key);

    /// <summary>A file that cannot be deleted is only left over, so this never fails the request.</summary>
    public async Task Delete(string key, FileAccessLevel access)
    {
        try
        {
            var result = await cloudinary.DestroyAsync(
                new DeletionParams(IdOf(key)) { Type = TypeOf(access), Invalidate = true });
            if (result.Error is { } error)
                log.LogWarning("Cloudinary did not delete {Key}: {Message}", key, error.Message);
        }
        catch (Exception error)
        {
            log.LogWarning(error, "Cloudinary did not delete {Key}", key);
        }
    }

    private static string IdOf(string key) => Path.ChangeExtension(key, null);
    private static string TypeOf(FileAccessLevel access) => access == FileAccessLevel.Public ? "upload" : "authenticated";
}

public static class FileStorageSetup
{
    public static void AddFileStorage(this IServiceCollection services)
    {
        // The link in this client's log would open a private photo.
        services.AddHttpClient(nameof(CloudinaryFileStore)).RemoveAllLoggers();
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IConfiguration>().GetSection("Cloudinary");
            string Need(string name) => options[name] is { Length: > 0 } value
                ? value
                : throw new InvalidOperationException($"Set Cloudinary:{name} before starting the API. See README.md.");
            return new Cloudinary(new Account(Need("CloudName"), Need("ApiKey"), Need("ApiSecret")));
        });
        services.AddSingleton<IFileStore, CloudinaryFileStore>();
        services.AddScoped<SchoolFolders>();
    }
}
