using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class TemporaryAvatarUploadCleanupTests
{
    [Fact]
    public void CleanupExpiredFiles_IsBoundedAndPreservesRecentFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "tinterest-avatar-cleanup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var oldOne = Path.Combine(directory, "old-1.upload");
            var oldTwo = Path.Combine(directory, "old-2.upload");
            var recent = Path.Combine(directory, "recent.upload");
            File.WriteAllText(oldOne, "old");
            File.WriteAllText(oldTwo, "old");
            File.WriteAllText(recent, "recent");
            File.SetLastWriteTimeUtc(oldOne, DateTime.UtcNow.AddHours(-48));
            File.SetLastWriteTimeUtc(oldTwo, DateTime.UtcNow.AddHours(-48));
            File.SetLastWriteTimeUtc(recent, DateTime.UtcNow);

            var deleted = TemporaryAvatarUploadCleanupService.CleanupExpiredFiles(
                directory,
                DateTime.UtcNow,
                TimeSpan.FromHours(24),
                maxFiles: 1,
                maxEntries: 10);

            Assert.Equal(1, deleted);
            Assert.True(File.Exists(recent));
            Assert.Equal(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
