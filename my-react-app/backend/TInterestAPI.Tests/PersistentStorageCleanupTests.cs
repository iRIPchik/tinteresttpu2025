using StorageService.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class PersistentStorageCleanupTests : IDisposable
{
    private readonly string _storageRoot = Path.Combine(
        Path.GetTempPath(),
        $"tinterest-persistent-storage-{Guid.NewGuid():N}");

    public PersistentStorageCleanupTests()
    {
        Directory.CreateDirectory(Path.Combine(_storageRoot, "avatars", "user-1"));
        Directory.CreateDirectory(Path.Combine(_storageRoot, "uploads", "messages", Guid.NewGuid().ToString("N")));
    }

    [Fact]
    public async Task Cleanup_DeletesOnlyOldUnreferencedAvatarAndAttachmentFiles()
    {
        var messageDirectory = Directory
            .EnumerateDirectories(Path.Combine(_storageRoot, "uploads", "messages"))
            .Single();
        var referencedAvatar = WriteFile("avatars/user-1/kept.webp", "reference");
        var orphanAvatar = WriteFile("avatars/user-1/orphan.webp", "orphan");
        var recentAvatar = WriteFile("avatars/user-1/recent.webp", "recent");
        var referencedAttachment = WriteFile(
            Path.GetRelativePath(_storageRoot, Path.Combine(messageDirectory, "kept.png")),
            "reference");
        var orphanAttachment = WriteFile(
            Path.GetRelativePath(_storageRoot, Path.Combine(messageDirectory, "orphan.png")),
            "orphan");
        var unrelatedUpload = WriteFile("uploads/profile-photo.webp", "leave outside managed tree");

        SetOld(referencedAvatar, orphanAvatar, referencedAttachment, orphanAttachment);

        var lookup = new FakeStorageReferenceLookup(
            "avatars/user-1/kept.webp",
            Path.GetRelativePath(_storageRoot, referencedAttachment).Replace('\\', '/'));

        var deleted = await PersistentStorageCleanupService.DeleteOrphanFilesAsync(
            _storageRoot,
            DateTime.UtcNow.AddHours(-24),
            maxFiles: 10,
            maxEntries: 100,
            batchSize: 10,
            lookup,
            CancellationToken.None);

        Assert.Equal(2, deleted);
        Assert.True(File.Exists(referencedAvatar));
        Assert.False(File.Exists(orphanAvatar));
        Assert.True(File.Exists(recentAvatar));
        Assert.True(File.Exists(referencedAttachment));
        Assert.False(File.Exists(orphanAttachment));
        Assert.True(File.Exists(unrelatedUpload));
    }

    [Fact]
    public async Task Cleanup_PreservesCandidatesWhenEitherReferenceStoreIsUnavailable()
    {
        var avatar = WriteFile("avatars/user-1/orphan.webp", "orphan");
        var attachment = WriteFile(
            $"uploads/messages/{Guid.NewGuid():N}/orphan.png",
            "orphan");
        SetOld(avatar, attachment);

        var lookup = new FakeStorageReferenceLookup
        {
            FailurePathPrefix = "uploads/"
        };

        var deleted = await PersistentStorageCleanupService.DeleteOrphanFilesAsync(
            _storageRoot,
            DateTime.UtcNow.AddHours(-24),
            maxFiles: 10,
            maxEntries: 100,
            batchSize: 10,
            lookup,
            CancellationToken.None);

        Assert.Equal(0, deleted);
        Assert.True(File.Exists(avatar));
        Assert.True(File.Exists(attachment));
    }

    [Fact]
    public async Task Cleanup_RespectsDeletionAndScanBudgets()
    {
        var files = Enumerable.Range(0, 5)
            .Select(index => WriteFile($"avatars/user-1/{index}.webp", "orphan"))
            .ToArray();
        SetOld(files);

        var lookup = new FakeStorageReferenceLookup();
        var deleted = await PersistentStorageCleanupService.DeleteOrphanFilesAsync(
            _storageRoot,
            DateTime.UtcNow.AddHours(-24),
            maxFiles: 2,
            maxEntries: 100,
            batchSize: 1,
            lookup,
            CancellationToken.None);

        Assert.Equal(2, deleted);
        Assert.Equal(3, files.Count(File.Exists));
        Assert.All(lookup.BatchSizes, size => Assert.InRange(size, 1, 1));
    }

    [Fact]
    public async Task Cleanup_StopsWhenCanceledBeforeDeletion()
    {
        var file = WriteFile("avatars/user-1/orphan.webp", "orphan");
        SetOld(file);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PersistentStorageCleanupService.DeleteOrphanFilesAsync(
                _storageRoot,
                DateTime.UtcNow.AddHours(-24),
                maxFiles: 10,
                maxEntries: 100,
                batchSize: 10,
                new FakeStorageReferenceLookup(),
                cancellation.Token));

        Assert.True(File.Exists(file));
    }

    public void Dispose()
    {
        if (Directory.Exists(_storageRoot))
            Directory.Delete(_storageRoot, recursive: true);
    }

    private string WriteFile(string relativePath, string contents)
    {
        var fullPath = Path.Combine(_storageRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, contents);
        return fullPath;
    }

    private static void SetOld(params string[] files)
    {
        foreach (var file in files)
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-2));
    }

    private sealed class FakeStorageReferenceLookup(params string[] referencedPaths)
        : IStorageReferenceLookup
    {
        public List<int> BatchSizes { get; } = [];
        public string? FailurePathPrefix { get; init; }

        public Task<IReadOnlySet<string>> FindReferencedPathsAsync(
            IReadOnlyList<string> paths,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BatchSizes.Add(paths.Count);
            if (FailurePathPrefix is not null &&
                paths.Any(path => path.StartsWith(FailurePathPrefix, StringComparison.Ordinal)))
            {
                throw new HttpRequestException("reference database unavailable");
            }

            IReadOnlySet<string> result = paths
                .Intersect(referencedPaths, StringComparer.Ordinal)
                .ToHashSet(StringComparer.Ordinal);
            return Task.FromResult(result);
        }
    }
}
