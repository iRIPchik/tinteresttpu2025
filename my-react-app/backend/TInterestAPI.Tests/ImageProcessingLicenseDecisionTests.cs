using Xunit;

namespace TInterestAPI.Tests;

public sealed class ImageProcessingLicenseDecisionTests
{
    [Fact]
    public void ProductionDecisionUsesSkiaSharpWithoutImageSharpLicenseGate()
    {
        var root = FindRepositoryRoot();
        var document = File.ReadAllText(
            Path.Combine(root, "docs", "imagesharp-license-decision.md"));
        var project = File.ReadAllText(
            Path.Combine(root, "my-react-app", "backend", "TInterestAPI", "TInterestAPI.csproj"));

        Assert.Contains("SkiaSharp", document, StringComparison.Ordinal);
        Assert.Contains("MIT", document, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SixLabors.ImageSharp", project, StringComparison.Ordinal);
        Assert.DoesNotContain("SixLaborsLicenseKey", document, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "tasks", "backend-readiness-plan.md")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
