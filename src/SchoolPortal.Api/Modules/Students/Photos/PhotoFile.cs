namespace SchoolPortal.Api.Modules.Students;

/// <summary>Knows a photo by its first bytes, because a file name or content type can lie.</summary>
public static class PhotoFile
{
    public const int MaxBytes = 5 * 1024 * 1024;

    /// <summary>The file ending to save it with, or null when it is not a photo we accept.</summary>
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
}
