namespace SchoolPortal.Api.Shared.Files;

/// <summary>Knows an image by its first bytes, because a file name or content type can lie.</summary>
public static class ImageFile
{
    public const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>The file ending to save it with, or null when it is not an image we accept.</summary>
    public static string? EndingOf(ReadOnlySpan<byte> file) => file switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "jpg",
        [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, ..] => "png",
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _,
            (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => "webp",
        _ => null
    };

    public static string ContentTypeOf(string key) => Path.GetExtension(key) switch
    {
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        _ => "image/webp"
    };

    /// <summary>The image and its file ending, or what is wrong with it.</summary>
    public static async Task<ImageCheck> Read(IFormFile file, CancellationToken stop)
    {
        if (file.Length > MaxBytes)
            return new ImageCheck([], "", "The image is larger than 5 MB.");
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, stop);
        var bytes = memory.ToArray();
        return EndingOf(bytes) is { } ending
            ? new ImageCheck(bytes, ending, null)
            : new ImageCheck([], "", "Use a JPEG, PNG or WebP image.");
    }
}

/// <summary>Problem is empty when the image can be used.</summary>
public sealed record ImageCheck(byte[] Bytes, string Ending, string? Problem);
