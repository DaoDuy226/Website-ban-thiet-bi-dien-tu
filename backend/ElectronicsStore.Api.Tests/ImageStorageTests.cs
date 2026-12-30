using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class ImageStorageTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 1, 2, 3];

    private readonly string root = Directory.CreateTempSubdirectory("image-storage-").FullName;
    private readonly LocalImageStorage storage;

    public ImageStorageTests() =>
        storage = new LocalImageStorage(new TestEnvironment(root));

    public void Dispose() => Directory.Delete(root, recursive: true);

    private static FormFile ToFile(byte[] content, string name = "anh.png") =>
        new(new MemoryStream(content), 0, content.Length, "file", name);

    private string[] SavedFiles() =>
        Directory.Exists(Path.Combine(root, "wwwroot"))
            ? Directory.GetFiles(Path.Combine(root, "wwwroot"), "*", SearchOption.AllDirectories)
            : [];

    [Fact]
    public async Task SavesThenDeletesImage()
    {
        var url = await storage.SaveAsync(ToFile(Png), "brands", CancellationToken.None);

        Assert.StartsWith("/uploads/brands/", url);
        Assert.Equal(Png, await File.ReadAllBytesAsync(Assert.Single(SavedFiles())));

        await storage.DeleteAsync(url, CancellationToken.None);
        Assert.Empty(SavedFiles());
    }

    [Theory]
    [InlineData("../ngoai")]
    [InlineData("/tmp")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("..")]
    [InlineData("")]
    [InlineData("brands\n")]
    public async Task RejectsUnsafeFolder(string folder)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => storage.SaveAsync(ToFile(Png), folder, CancellationToken.None));
        Assert.Empty(SavedFiles());
    }

    [Fact]
    public async Task RemovesPartialFileWhenCopyFails()
    {
        await Assert.ThrowsAsync<IOException>(() =>
            storage.SaveAsync(new BrokenFile(Png), "brands", CancellationToken.None));
        Assert.Empty(SavedFiles());
    }

    [Fact]
    public async Task DeleteNeverLeavesUploadsFolder()
    {
        var outside = Path.Combine(root, "wwwroot", "quan-trong.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
        await File.WriteAllTextAsync(outside, "x");

        await storage.DeleteAsync("/uploads/../quan-trong.txt", CancellationToken.None);

        Assert.True(File.Exists(outside));
    }

    [Fact]
    public async Task FileWithOnlyHalfPngSignatureIsRejected()
    {
        byte[] fake = [0x89, 0x50, 0x4E, 0x47, .. "<script>alert(1)</script>"u8];
        Assert.Null(await ImageUploadRules.DetectExtensionAsync(ToFile(fake), CancellationToken.None));
        Assert.Equal(".png", await ImageUploadRules.DetectExtensionAsync(ToFile(Png), CancellationToken.None));
    }

    /// <summary>File đọc được phần đầu nhưng lỗi khi chép, giống lúc người dùng ngắt kết nối giữa chừng.</summary>
    private sealed class BrokenFile(byte[] content) : IFormFile
    {
        public string ContentType => "image/png";
        public string ContentDisposition => "";
        public IHeaderDictionary Headers => new HeaderDictionary();
        public long Length => content.Length;
        public string Name => "file";
        public string FileName => "anh.png";
        public Stream OpenReadStream() => new MemoryStream(content);
        public void CopyTo(Stream target) => throw new NotSupportedException();

        public async Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
        {
            await target.WriteAsync(content.AsMemory(0, 4), cancellationToken);
            throw new IOException("Mất kết nối.");
        }
    }

    private sealed class TestEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string ContentRootPath { get; set; } = contentRoot;
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Tests";
        public string WebRootPath { get; set; } = Path.Combine(contentRoot, "wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
