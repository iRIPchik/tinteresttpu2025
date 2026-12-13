using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Configuration;
using StorageService.Controllers;
using StorageService;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StorageService.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class StorageControllerTests : IDisposable
{
    private readonly string _contentRoot = Path.Combine(
        Path.GetTempPath(),
        "tinterest-storage-tests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public void ProductionConfiguration_RequiresOwnerAuthorization()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:RequireInternalStorageAuth"] = "true",
                ["InternalAuth:ApiKey"] = "api-key",
                ["InternalAuth:MessengerStorageApiKey"] = "messenger-key"
            })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => StorageProductionConfiguration.Validate(configuration, isProduction: true));

        Assert.Contains("Security:RequireStorageOwnerAuthorization", error.Message);
    }

    [Fact]
    public void ProductionConfiguration_AcceptsRequiredStorageAuthorizationSettings()
    {
        var configuration = CreateOwnerAuthConfiguration();

        StorageProductionConfiguration.Validate(configuration, isProduction: true);
    }

    [Fact]
    public void StorageRateLimiting_SeparatesKnownInternalCallers()
    {
        Assert.Equal(
            "api",
            StorageRateLimitingConfiguration.GetCallerPartition(
                "api-key",
                "api-key",
                "messenger-key"));
        Assert.Equal(
            "messenger",
            StorageRateLimitingConfiguration.GetCallerPartition(
                "messenger-key",
                "api-key",
                "messenger-key"));
        Assert.Equal(
            "unknown",
            StorageRateLimitingConfiguration.GetCallerPartition(
                "bad-key",
                "api-key",
                "messenger-key"));
    }

    [Fact]
    public void StorageRateLimiting_RegistersOptions()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:RequireInternalStorageAuth"] = "true",
                ["Security:RequireStorageOwnerAuthorization"] = "true",
                ["InternalAuth:ApiKey"] = "api-key",
                ["InternalAuth:MessengerStorageApiKey"] = "messenger-key"
            })
            .Build();

        StorageRateLimitingConfiguration.AddRateLimiting(services, configuration, isProduction: true);

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>>().Value);
    }

    [Fact]
    public async Task Upload_RejectsPathTraversalBeforeCreatingDirectories()
    {
        var controller = CreateController();
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF]);
        var file = new FormFile(stream, 0, stream.Length, "file", "avatar.jpg");

        var result = await controller.Upload(file, "../outside", null, false);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.False(Directory.Exists(Path.Combine(_contentRoot, "storage")));
    }

    [Fact]
    public void Delete_RejectsSiblingPathThatOnlySharesStoragePrefix()
    {
        var controller = CreateController();
        var storageRoot = Path.Combine(_contentRoot, "storage");
        var siblingDirectory = Path.Combine(_contentRoot, "storage-backup");
        Directory.CreateDirectory(storageRoot);
        Directory.CreateDirectory(siblingDirectory);
        var protectedFile = Path.Combine(siblingDirectory, "keep.txt");
        File.WriteAllText(protectedFile, "keep");

        var result = controller.Delete("/../storage-backup/keep.txt");

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.True(File.Exists(protectedFile));
    }

    [Fact]
    public async Task Upload_RequiresServiceKeyWhenProductionProtectionIsEnabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:RequireInternalStorageAuth"] = "true",
                ["InternalAuth:ApiKey"] = "expected-key"
            })
            .Build();
        var controller = CreateController(configuration);
        using var stream = new MemoryStream([
            0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46,
            0x49, 0x46, 0x00, 0x01
        ]);
        var file = new FormFile(stream, 0, stream.Length, "file", "avatar.jpg");

        var result = await controller.Upload(file, "avatars", "user-1", true);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.False(Directory.Exists(Path.Combine(_contentRoot, "storage")));
    }

    [Fact]
    public async Task Upload_RequiresMatchingOwnerForAvatarFolderWhenEnabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:RequireStorageOwnerAuthorization"] = "true",
                ["InternalAuth:ApiKey"] = "expected-key"
            })
            .Build();
        var controller = CreateController(configuration);
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "expected-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "user-2";
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01]);
        var file = new FormFile(stream, 0, stream.Length, "file", "avatar.jpg");

        var result = await controller.Upload(file, "avatars", "user-1", true);

        Assert.IsType<ForbidResult>(result);
        Assert.False(Directory.Exists(Path.Combine(_contentRoot, "storage")));
    }

    [Fact]
    public void Delete_RequiresMatchingOwnerForAvatarPathWhenEnabled()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:RequireStorageOwnerAuthorization"] = "true",
                ["InternalAuth:ApiKey"] = "expected-key"
            })
            .Build();
        var controller = CreateController(configuration);
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "expected-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "user-2";

        var result = controller.Delete("/avatars/user-1/avatar.webp");

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public void Delete_AllowsDedicatedApiReconcilerToDeleteAvatarPath()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());
        var avatarPath = Path.Combine(_contentRoot, "storage", "avatars", "user-1", "orphan.webp");
        Directory.CreateDirectory(Path.GetDirectoryName(avatarPath)!);
        File.WriteAllText(avatarPath, "orphan");
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "api-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "api-reconciler";

        var result = controller.Delete("/avatars/user-1/orphan.webp");

        Assert.IsType<OkObjectResult>(result);
        Assert.False(File.Exists(avatarPath));
    }

    [Fact]
    public void Inventory_RejectsUnauthenticatedRequest()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());

        var result = controller.Inventory("avatars", olderThanUtc: DateTime.UtcNow);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void Inventory_RejectsWrongOwnerIdentity()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "api-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "user-1";

        var result = controller.Inventory("avatars", olderThanUtc: DateTime.UtcNow);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void Inventory_ReturnsOnlyOldFilesAndHonorsMaximum()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "api-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "api-reconciler";
        var directory = Path.Combine(_contentRoot, "storage", "avatars", "user-1");
        Directory.CreateDirectory(directory);
        var oldA = Path.Combine(directory, "old-a.webp");
        var oldB = Path.Combine(directory, "old-b.webp");
        var recent = Path.Combine(directory, "recent.webp");
        File.WriteAllText(oldA, "a");
        File.WriteAllText(oldB, "b");
        File.WriteAllText(recent, "recent");
        File.SetLastWriteTimeUtc(oldA, DateTime.UtcNow.AddDays(-2));
        File.SetLastWriteTimeUtc(oldB, DateTime.UtcNow.AddDays(-2));

        var result = controller.Inventory(
            "avatars",
            olderThanUtc: DateTime.UtcNow.AddHours(-24),
            maxEntries: 1);

        var objectResult = Assert.IsType<OkObjectResult>(result);
        var items = Assert.IsAssignableFrom<IEnumerable<StorageInventoryItem>>(objectResult.Value);
        Assert.Single(items);
        Assert.DoesNotContain(items, item => item.Path.EndsWith("recent.webp", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Inventory_RejectsSubfolderEnumerationAndKeepsPathsBounded()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "api-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "api-reconciler";

        var result = controller.Inventory(
            "avatars",
            subfolder: "user-1",
            olderThanUtc: DateTime.UtcNow);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public void Inventory_ReturnsServiceUnavailableWhenScanBudgetIsExhausted()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "api-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "api-reconciler";
        var directory = Path.Combine(_contentRoot, "storage", "avatars", "user-1");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "old.webp"), "old");
        File.SetLastWriteTimeUtc(
            Path.Combine(directory, "old.webp"),
            DateTime.UtcNow.AddDays(-2));
        File.WriteAllText(Path.Combine(directory, "recent.webp"), "recent");

        var result = controller.Inventory(
            "avatars",
            olderThanUtc: DateTime.UtcNow.AddHours(-24),
            maxEntries: 1,
            maxScanEntries: 1);

        Assert.IsType<ObjectResult>(result);
        Assert.Equal(
            StatusCodes.Status503ServiceUnavailable,
            ((ObjectResult)result).StatusCode);
    }

    [Fact]
    public async Task Upload_AllowsApiKeyForMatchingAvatarOwner()
    {
        var configuration = CreateOwnerAuthConfiguration();
        var controller = CreateController(configuration);
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "api-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "user-1";
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01]);
        var file = new FormFile(stream, 0, stream.Length, "file", "avatar.jpg");

        var result = await controller.Upload(file, "avatars", "user-1", true);

        Assert.IsType<OkObjectResult>(result);
        Assert.Single(Directory.EnumerateFiles(Path.Combine(_contentRoot, "storage", "avatars", "user-1")));
    }

    [Fact]
    public async Task Upload_RestrictsMessengerStorageIdentityToUploads()
    {
        var controller = CreateController(CreateOwnerAuthConfiguration());
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Api-Key"] = "messenger-key";
        controller.ControllerContext.HttpContext.Request.Headers["X-Storage-Owner-Id"] = "messenger-service";
        using var stream = new MemoryStream([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01]);
        var file = new FormFile(stream, 0, stream.Length, "file", "message.jpg");

        var result = await controller.Upload(file, "uploads", "messages/message-1", true);

        Assert.IsType<OkObjectResult>(result);
        Assert.Single(Directory.EnumerateFiles(
            Path.Combine(_contentRoot, "storage", "uploads", "messages", "message-1")));
    }

    private static IConfiguration CreateOwnerAuthConfiguration()
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:RequireInternalStorageAuth"] = "true",
                ["Security:RequireStorageOwnerAuthorization"] = "true",
                ["InternalAuth:ApiKey"] = "api-key",
                ["InternalAuth:MessengerStorageApiKey"] = "messenger-key"
            })
            .Build();

    public void Dispose()
    {
        if (Directory.Exists(_contentRoot))
            Directory.Delete(_contentRoot, recursive: true);
    }

    private StorageController CreateController(IConfiguration? configuration = null)
    {
        Directory.CreateDirectory(_contentRoot);
        var controller = new StorageController(new TestWebHostEnvironment(_contentRoot), configuration);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public TestWebHostEnvironment(string contentRootPath)
        {
            ContentRootPath = contentRootPath;
            ContentRootFileProvider = new NullFileProvider();
            WebRootPath = contentRootPath;
            WebRootFileProvider = new NullFileProvider();
            EnvironmentName = "Testing";
            ApplicationName = "TInterestAPI.Tests";
        }

        public string ApplicationName { get; set; }
        public IFileProvider WebRootFileProvider { get; set; }
        public string WebRootPath { get; set; }
        public string EnvironmentName { get; set; }
        public string ContentRootPath { get; set; }
        public IFileProvider ContentRootFileProvider { get; set; }
    }
}
