using ElectronicsStore.Api.Controllers;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ElectronicsStore.Api.Tests;

/// <summary>Regression test cho audit P1-4 và P2-20: validate URL ảnh, chỉ xóa ảnh đúng phạm vi và không còn ai dùng.</summary>
public sealed class ImageReferencesTests
{
    private const string Stored = "/uploads/products/0123456789abcdef0123456789abcdef.jpg";
    private static readonly HostString Host = new("localhost:7140");

    private sealed class FakeStorage(params string[] existing) : IImageStorage
    {
        public HashSet<string> Files { get; } = [.. existing];
        public bool FailOnDelete { get; init; }

        public Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task DeleteAsync(string? url, CancellationToken ct)
        {
            if (FailOnDelete)
            {
                throw new IOException("file đang bị khóa");
            }
            Files.Remove(url!);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string url, CancellationToken ct) => Task.FromResult(Files.Contains(url));
    }

    private sealed class FakeUsage(params string[] used) : IImageUsage
    {
        public Task<bool> IsUsedAsync(string path, CancellationToken ct) => Task.FromResult(used.Contains(path));
    }

    private static ImageReferences Create(FakeStorage storage, FakeUsage? usage = null) =>
        new(usage ?? new FakeUsage(), storage, new ImageReferenceGate(), NullLogger<ImageReferences>.Instance);

    [Theory]
    [InlineData("//evil.com/a.png")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("ftp://example.com/a.png")]
    [InlineData("uploads/products/a.jpg")]
    [InlineData("/uploads/../appsettings.json")]
    [InlineData("/uploads/products/../banners/a.jpg")]
    [InlineData("/uploads/unknown/a.jpg")]
    [InlineData("/uploads/products//a.jpg")]
    [InlineData("/uploads/products/a.jpg?x=1")]
    [InlineData("/etc/passwd")]
    [InlineData("https:\\\\evil.com\\a.png")]
    [InlineData("https://user:pass@example.com/a.png")]
    [InlineData("https://localhost:7140/uploads/unknown/a.jpg")]
    public void InvalidUrlsAreRejected(string value)
    {
        Assert.False(ImageUrlPolicy.TryNormalize(value, Host, default, out _));
    }

    [Theory]
    [InlineData(Stored, Stored)]
    [InlineData("  " + Stored + "  ", Stored)]
    [InlineData("https://localhost:7140" + Stored, Stored)]
    [InlineData("https://LOCALHOST:7140" + Stored, Stored)]
    [InlineData("https://cdn.example.com/a.png?w=600", "https://cdn.example.com/a.png?w=600")]
    [InlineData("https://cdn.example.com" + Stored, "https://cdn.example.com" + Stored)]
    public void ValidUrlsAreNormalized(string value, string expected)
    {
        Assert.True(ImageUrlPolicy.TryNormalize(value, Host, default, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public async Task MissingUploadedFileIsRejected()
    {
        var result = await Create(new FakeStorage()).ResolveAsync(Stored, null, Host, default, CancellationToken.None);

        Assert.Null(result.Url);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData("/images/legacy.png", "/images/legacy.png")]
    [InlineData(Stored, Stored)]
    public async Task UnchangedLegacyValueDoesNotBlockEditing(string value, string current)
    {
        var result = await Create(new FakeStorage()).ResolveAsync(value, current, Host, default, CancellationToken.None);

        Assert.Null(result.Error);
        Assert.Equal(current, result.Url);
    }

    [Fact]
    public async Task ResendingAbsoluteUrlOfCurrentImageKeepsStoredPath()
    {
        var result = await Create(new FakeStorage(Stored))
            .ResolveAsync("https://localhost:7140" + Stored, Stored, Host, default, CancellationToken.None);

        Assert.Equal(Stored, result.Url);
    }

    [Fact]
    public async Task EmptyValueClearsImage()
    {
        var result = await Create(new FakeStorage()).ResolveAsync("  ", Stored, Host, default, CancellationToken.None);

        Assert.Null(result.Url);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task CleanupDeletesOnlyUnusedImages()
    {
        const string unused = "/uploads/variants/aaaa.png";
        var storage = new FakeStorage(Stored, unused);

        await Create(storage, new FakeUsage(Stored))
            .CleanupAsync([Stored, unused, null, "https://cdn.example.com/a.png"], ImageReferences.ProductFolders);

        Assert.Equal(Stored, Assert.Single(storage.Files));
    }

    [Fact]
    public async Task CleanupNeverDeletesOutsideAllowedFolders()
    {
        const string banner = "/uploads/banners/bbbb.webp";
        var storage = new FakeStorage(banner);

        await Create(storage).CleanupAsync([banner], ImageReferences.ProductFolders);

        Assert.Contains(banner, storage.Files);
    }

    [Fact]
    public async Task CleanupFailureDoesNotFailTheRequest()
    {
        var storage = new FakeStorage(Stored) { FailOnDelete = true };

        await Create(storage).CleanupAsync([Stored], ImageReferences.ProductFolders);
    }

    [Fact]
    public async Task GateSerializesAssignAndCleanup()
    {
        var gate = new ImageReferenceGate();
        var first = await gate.EnterAsync(CancellationToken.None);
        var second = gate.EnterAsync(CancellationToken.None);

        Assert.False(second.IsCompleted);
        first.Dispose();
        first.Dispose();   // Dispose hai lần không được mở khóa thừa

        using (await second.WaitAsync(TimeSpan.FromSeconds(5)))
        {
            Assert.False(gate.EnterAsync(CancellationToken.None).IsCompleted);
        }
    }

    [Theory]
    [InlineData(new[] { 3, 1, 2 }, new[] { 1, 2, 3 }, true)]
    [InlineData(new[] { 1, 2 }, new[] { 1, 2, 3 }, false)]      // vừa có banner mới
    [InlineData(new[] { 1, 2, 3 }, new[] { 1, 2 }, false)]      // vừa có banner bị xóa
    [InlineData(new[] { 1, 2, 3 }, new[] { 1, 2, 4 }, false)]   // xóa một, thêm một
    [InlineData(new[] { 1, 1, 2 }, new[] { 1, 2, 3 }, false)]
    [InlineData(new int[0], new int[0], true)]
    public void ReorderDetectsChangedBannerList(int[] requested, int[] current, bool expected)
    {
        Assert.Equal(expected, AdminBannersController.IsSameBannerSet(requested, current));
    }

    private sealed class FakeEnvironment(string root) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Testing";
    }

    [Fact]
    public async Task LocalStorageChecksAndDeletesOnlyInsideUploads()
    {
        var root = Path.Combine(Path.GetTempPath(), $"image-tests-{Guid.NewGuid():N}");
        var folder = Path.Combine(root, "wwwroot", "uploads", "products");
        Directory.CreateDirectory(folder);
        try
        {
            var inside = Path.Combine(folder, "a.jpg");
            var outside = Path.Combine(root, "secret.txt");
            await File.WriteAllTextAsync(inside, "x");
            await File.WriteAllTextAsync(outside, "x");
            var storage = new LocalImageStorage(new FakeEnvironment(root));

            Assert.True(await storage.ExistsAsync("/uploads/products/a.jpg", CancellationToken.None));
            Assert.False(await storage.ExistsAsync("/uploads/../../secret.txt", CancellationToken.None));

            await storage.DeleteAsync("/uploads/../../secret.txt", CancellationToken.None);
            await storage.DeleteAsync("/uploads/products/a.jpg", CancellationToken.None);

            Assert.True(File.Exists(outside));
            Assert.False(File.Exists(inside));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
