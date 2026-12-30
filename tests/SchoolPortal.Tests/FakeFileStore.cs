using System.Collections.Concurrent;
using SchoolPortal.Api.Shared.Files;

namespace SchoolPortal.Tests;

public sealed class FakeFileStore : IFileStore
{
    public ConcurrentDictionary<string, (byte[] Bytes, FileAccessLevel Access)> Saved { get; } = new();

    public Task Save(string key, byte[] file, FileAccessLevel access, CancellationToken stop)
    {
        Assert.True(Saved.TryAdd(key, (file, access)));
        return Task.CompletedTask;
    }

    public Task<Stream?> OpenPrivate(string key, CancellationToken stop) => Task.FromResult<Stream?>(
        Saved.TryGetValue(key, out var file) && file.Access == FileAccessLevel.Private ? new MemoryStream(file.Bytes) : null);

    public Task<byte[]?> ReadPublic(string key, CancellationToken stop) => Task.FromResult(
        Saved.TryGetValue(key, out var file) && file.Access == FileAccessLevel.Public ? file.Bytes : null);

    public string PublicLink(string key) => $"https://files.test/{key}";

    public Task Delete(string key, FileAccessLevel access)
    {
        Saved.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}
