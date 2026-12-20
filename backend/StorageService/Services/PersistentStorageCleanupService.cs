namespace StorageService.Services;

public interface IStorageReferenceLookup
{
    Task<IReadOnlySet<string>> FindReferencedPathsAsync(
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken);
}

public sealed record StorageInventoryItem(string Path, DateTime LastWriteTimeUtc, long Length);

public static class PersistentStorageCleanupService
{
    private static readonly string[] ManagedPrefixes =
    [
        "avatars/",
        "uploads/messages/"
    ];

    public static async Task<int> DeleteOrphanFilesAsync(
        string storageRoot,
        DateTime cutoffUtc,
        int maxFiles,
        int maxEntries,
        int batchSize,
        IStorageReferenceLookup referenceLookup,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
        ArgumentNullException.ThrowIfNull(referenceLookup);
        if (maxFiles <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFiles));
        if (maxEntries <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxEntries));
        if (batchSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(batchSize));

        if (!Directory.Exists(storageRoot))
            return 0;

        var root = Path.GetFullPath(storageRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootWithSeparator = root + Path.DirectorySeparatorChar;
        var candidates = new List<string>(Math.Min(maxEntries, maxFiles));
        var scanned = 0;

        foreach (var prefix in ManagedPrefixes)
        {
            var directory = Path.Combine(
                root,
                prefix[..^1].Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(directory))
                continue;

            foreach (var path in EnumerateFilesWithoutReparsePoints(
                         directory,
                         maxEntries - scanned))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (scanned++ >= maxEntries)
                    break;

                var fullPath = Path.GetFullPath(path);
                if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) ||
                    IsReparsePoint(fullPath) ||
                    File.GetLastWriteTimeUtc(fullPath) >= cutoffUtc)
                {
                    continue;
                }

                var relativePath = Path.GetRelativePath(root, fullPath).Replace('\\', '/');
                if (ManagedPrefixes.Any(prefixValue =>
                        relativePath.StartsWith(prefixValue, StringComparison.OrdinalIgnoreCase)))
                {
                    candidates.Add(relativePath);
                }

                if (candidates.Count >= maxFiles)
                    break;
            }

            if (scanned >= maxEntries || candidates.Count >= maxFiles)
                break;
        }

        var deleted = 0;
        foreach (var batch in candidates.Chunk(batchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var paths = batch.ToArray();
            IReadOnlySet<string> referenced;
            try
            {
                referenced = await referenceLookup.FindReferencedPathsAsync(paths, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // A missing reference source is fail-closed: retain all candidates.
                break;
            }

            foreach (var relativePath in paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (referenced.Contains(relativePath))
                    continue;

                var fullPath = Path.GetFullPath(Path.Combine(
                    root,
                    relativePath.Replace('/', Path.DirectorySeparatorChar)));
                if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) ||
                    IsReparsePoint(fullPath))
                {
                    continue;
                }

                try
                {
                    File.Delete(fullPath);
                    deleted++;
                }
                catch (FileNotFoundException)
                {
                    // Another cleanup pass or a request already removed it.
                }
                catch (DirectoryNotFoundException)
                {
                    // Another cleanup pass or a request already removed it.
                }
                catch (IOException)
                {
                    // Retry on a later bounded pass.
                }
                catch (UnauthorizedAccessException)
                {
                    // Retry on a later bounded pass.
                }
            }
        }

        return deleted;
    }

    private static IEnumerable<string> EnumerateFilesWithoutReparsePoints(
        string root,
        int maxEntries)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        var scanned = 0;
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            if (IsReparsePoint(directory))
                continue;

            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                if (scanned++ >= maxEntries)
                    yield break;
                if (Directory.Exists(entry))
                {
                    if (!IsReparsePoint(entry))
                        pending.Push(entry);
                }
                else if (System.IO.File.Exists(entry) && !IsReparsePoint(entry))
                {
                    yield return entry;
                }
            }
        }
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
    }
}
