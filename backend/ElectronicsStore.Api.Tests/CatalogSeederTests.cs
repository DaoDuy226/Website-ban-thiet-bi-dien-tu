using System.Text.Json;
using System.Reflection;
using ElectronicsStore.Api.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ElectronicsStore.Api.Tests;

[Collection(CatalogSeederUnitCollection.Name)]
public sealed class CatalogSeederTests
{
    [Fact]
    public void ValidSeedJsonPassesValidation()
    {
        CatalogSeeder.ValidateSeedJson(CreateJson(CreateProduct("valid-product", "VALID-SKU")));
    }

    [Fact]
    public void MalformedJsonIsRejected()
    {
        Assert.Throws<JsonException>(() => CatalogSeeder.ValidateSeedJson("{ invalid json"));
    }

    [Theory]
    [InlineData("{\"brands\":[],\"products\":[]}")]
    [InlineData("{\"categories\":[],\"products\":[]}")]
    [InlineData("{\"categories\":[],\"brands\":[]}")]
    public void MissingRequiredArraysAreRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }

    [Fact]
    public void DuplicateProductSlugIsRejected()
    {
        var json = CreateJson(
            CreateProduct("same-product", "SKU-ONE"),
            CreateProduct("same-product", "SKU-TWO"));

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }

    [Fact]
    public void DuplicateSkuIsRejected()
    {
        var json = CreateJson(
            CreateProduct("product-one", "SAME-SKU"),
            CreateProduct("product-two", "SAME-SKU"));

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }

    [Fact]
    public void DuplicateSlugAndSkuAreRejectedIgnoringCase()
    {
        var duplicateSlugJson = CreateJson(
            CreateProduct("same-product", "SKU-ONE"),
            CreateProduct("SAME-PRODUCT", "SKU-TWO"));
        var duplicateSkuJson = CreateJson(
            CreateProduct("product-one", "same-sku"),
            CreateProduct("product-two", "SAME-SKU"));

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(duplicateSlugJson));
        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(duplicateSkuJson));
    }

    [Fact]
    public void SkuLongerThanDatabaseLimitIsRejected()
    {
        var json = CreateJson(CreateProduct("long-sku", new string('S', 65)));

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }

    [Fact]
    public void ProductWithoutVariantsIsRejected()
    {
        var json = CreateJson(CreateProduct("no-variants", Array.Empty<object>()));

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100, -1)]
    public void NonPositivePriceOrNegativeStockIsRejected(long price, int stock)
    {
        var json = CreateJson(CreateProduct("invalid-values", CreateVariant("INVALID-VALUES", price, stock)));

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(json));
    }

    [Fact]
    public void PackagedSeedDataContainsThirtyProductsAndSixtyThreeVariants()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", "seed-data.json");
        Assert.True(File.Exists(path), $"Expected copied catalog seed data at {path}.");
        var json = File.ReadAllText(path);
        CatalogSeeder.ValidateSeedJson(json);
        using var document = JsonDocument.Parse(json);
        var products = document.RootElement.GetProperty("products");
        Assert.Equal(30, products.GetArrayLength());
        Assert.Equal(63, products.EnumerateArray().Sum(product => product.GetProperty("variants").GetArrayLength()));
    }

    [Fact]
    public void PackagedSeedDataHasModelSpecificImagesAndNoDemoPlaceholders()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", "seed-data.json");
        var json = File.ReadAllText(path);
        using var document = JsonDocument.Parse(json);
        var products = document.RootElement.GetProperty("products");
        var thumbnailUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var product in products.EnumerateArray())
        {
            var slug = product.GetProperty("slug").GetString() ?? string.Empty;
            var shortDescription = product.GetProperty("shortDescription").GetString() ?? string.Empty;
            var description = product.GetProperty("description").GetString() ?? string.Empty;
            Assert.DoesNotContain("demo", shortDescription, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("demo", description, StringComparison.OrdinalIgnoreCase);

            var isAppleIphone = slug.StartsWith("apple-iphone-", StringComparison.OrdinalIgnoreCase);
            if (isAppleIphone)
            {
                Assert.DoesNotContain("mAh", shortDescription, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("mAh", description, StringComparison.OrdinalIgnoreCase);
            }

            foreach (var spec in product.GetProperty("specifications").EnumerateObject())
            {
                var specValue = spec.Value.ToString();
                Assert.False(string.IsNullOrWhiteSpace(specValue), $"Spec '{spec.Name}' for '{slug}' is empty.");
                Assert.DoesNotContain("demo", specValue, StringComparison.OrdinalIgnoreCase);
                if (isAppleIphone && string.Equals(spec.Name, "Pin", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.DoesNotContain("mAh", specValue, StringComparison.OrdinalIgnoreCase);
                }
            }

            var thumbnailUrl = product.GetProperty("thumbnailUrl").GetString() ?? string.Empty;
            AssertValidModelImageUrl(thumbnailUrl, $"thumbnailUrl for '{slug}'");
            Assert.True(thumbnailUrls.Add(thumbnailUrl),
                $"Expected distinct thumbnailUrl across products, but '{slug}' reuses '{thumbnailUrl}'.");

            var images = product.GetProperty("images");
            Assert.True(images.GetArrayLength() > 0, $"Expected at least one image for '{slug}'.");
            var galleryUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var image in images.EnumerateArray())
            {
                var imageUrl = image.GetString() ?? string.Empty;
                AssertValidModelImageUrl(imageUrl, $"gallery image for '{slug}'");
                Assert.True(galleryUrls.Add(imageUrl),
                    $"Expected unique gallery images for '{slug}', but '{imageUrl}' is duplicated.");
            }

            foreach (var variant in product.GetProperty("variants").EnumerateArray())
            {
                var sku = variant.GetProperty("sku").GetString();
                var variantImageUrl = variant.GetProperty("imageUrl").GetString() ?? string.Empty;
                AssertValidModelImageUrl(variantImageUrl, $"imageUrl for variant '{sku}'");
            }
        }

        Assert.Equal(products.GetArrayLength(), thumbnailUrls.Count);
    }

    private static void AssertValidModelImageUrl(string url, string fieldDescription)
    {
        Assert.True(url.Length <= 500, $"Expected {fieldDescription} to be at most 500 characters.");
        Assert.True(Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps,
            $"Expected valid HTTPS {fieldDescription}.");
        Assert.DoesNotContain("images.unsplash.com", uri.Host, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PackagedSeedDataHasRefreshRateWheneverScreenMentionsIt()
    {
        foreach (var product in ReadPackagedProducts())
        {
            var specs = product.GetProperty("specifications");
            if (!specs.TryGetProperty("Màn hình", out var screen))
                continue;

            var match = System.Text.RegularExpressions.Regex.Match(screen.GetString()!, @"(\d+)\s*Hz");
            if (!match.Success)
                continue;

            var slug = product.GetProperty("slug").GetString();
            Assert.True(specs.TryGetProperty("Tần số quét", out var refreshRate), $"'{slug}' is missing 'Tần số quét'.");
            Assert.Equal($"{match.Groups[1].Value}Hz", refreshRate.GetString());
        }
    }

    [Fact]
    public void PackagedVariantColorsMatchColorNamedInImageUrl()
    {
        var colorsByToken = new Dictionary<string, string>
        {
            ["-xam-"] = "xám", ["-tim-"] = "tím", ["-hong-"] = "hồng", ["_mau_den_"] = "đen", ["-xanh-duong-"] = "xanh dương",
            ["-black"] = "đen", ["-ultramarine"] = "xanh", ["-silver"] = "bạc", ["-purple"] = "tím",
            ["-space-gray"] = "xám", ["-naturaltitanium"] = "tự nhiên"
        };

        foreach (var product in ReadPackagedProducts())
        {
            foreach (var variant in product.GetProperty("variants").EnumerateArray())
            {
                var imageUrl = variant.GetProperty("imageUrl").GetString()!;
                var color = variant.GetProperty("color").GetString() ?? string.Empty;
                foreach (var (token, expected) in colorsByToken)
                {
                    if (imageUrl.Contains(token, StringComparison.OrdinalIgnoreCase))
                    {
                        Assert.True(color.Contains(expected, StringComparison.OrdinalIgnoreCase),
                            $"Variant '{variant.GetProperty("sku").GetString()}' is '{color}' but its image is '{expected}'.");
                    }
                }
            }
        }
    }

    private static List<JsonElement> ReadPackagedProducts()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "SeedData", "seed-data.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("products").EnumerateArray().Select(product => product.Clone()).ToList();
    }

    [Fact]
    public async Task RollbackFailureDoesNotHideOriginalSeedError()
    {
        var original = new InvalidDataException("original seed error");

        var thrown = await Assert.ThrowsAsync<InvalidDataException>(() => CatalogSeeder.RunWithRollbackAsync<int>(
            () => Task.FromException<int>(original),
            () => Task.FromException(new InvalidOperationException("rollback failed"))));

        Assert.Same(original, thrown);
    }

    [Fact]
    public async Task RollbackRunsOnlyWhenSeedFails()
    {
        var rollbacks = 0;
        Task Rollback()
        {
            rollbacks++;
            return Task.CompletedTask;
        }

        Assert.Equal(5, await CatalogSeeder.RunWithRollbackAsync(() => Task.FromResult(5), Rollback));
        Assert.Equal(0, rollbacks);

        await Assert.ThrowsAsync<InvalidDataException>(() => CatalogSeeder.RunWithRollbackAsync<int>(
            () => Task.FromException<int>(new InvalidDataException()), Rollback));
        Assert.Equal(1, rollbacks);
    }

    [Fact]
    public void ValidThumbnailAndImagesPassValidation()
    {
        var json = CreateJson(new
        {
            name = "Product with images",
            slug = "product-with-images",
            categorySlug = "dien-thoai",
            brandSlug = "apple",
            specifications = new { model = "test" },
            thumbnailUrl = "https://cdn.example.com/products/phone-front.jpg",
            images = new[]
            {
                "https://cdn.example.com/products/phone-front.jpg",
                "/uploads/products/sample.jpg"
            },
            variants = new[]
            {
                new
                {
                    name = "128 GB",
                    sku = "IMG-SKU-1",
                    color = "Black",
                    storage = "128 GB",
                    price = 100L,
                    originalPrice = (long?)null,
                    stockQuantity = 1,
                    imageUrl = "https://cdn.example.com/products/phone-black.jpg"
                }
            }
        });

        CatalogSeeder.ValidateSeedJson(json);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com/image.jpg")]
    [InlineData("//evil.example.com/image.jpg")]
    [InlineData("/\\evil.example.com/image.jpg")]
    public void InvalidImageUrlsAreRejected(string invalidUrl)
    {
        var galleryJson = CreateJson(new
        {
            name = "Invalid gallery",
            slug = "invalid-gallery",
            categorySlug = "dien-thoai",
            brandSlug = "apple",
            specifications = new { model = "test" },
            images = new[] { invalidUrl },
            variants = new[] { CreateVariant("INV-GALLERY") }
        });

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(galleryJson));
    }

    [Fact]
    public void TooLongAndUnsafeThumbnailOrVariantImageUrlsAreRejected()
    {
        var tooLong = "https://cdn.example.com/" + new string('a', 500);
        var thumbnailJson = CreateJson(new
        {
            name = "Long thumbnail",
            slug = "long-thumbnail",
            categorySlug = "dien-thoai",
            brandSlug = "apple",
            specifications = new { model = "test" },
            thumbnailUrl = tooLong,
            images = Array.Empty<string>(),
            variants = new[] { CreateVariant("LONG-THUMB") }
        });
        var variantJson = CreateJson(new
        {
            name = "Unsafe variant image",
            slug = "unsafe-variant-image",
            categorySlug = "dien-thoai",
            brandSlug = "apple",
            specifications = new { model = "test" },
            images = Array.Empty<string>(),
            variants = new[]
            {
                new
                {
                    name = "Variant",
                    sku = "UNSAFE-VAR",
                    color = "Black",
                    storage = (string?)null,
                    price = 100L,
                    originalPrice = (long?)null,
                    stockQuantity = 1,
                    imageUrl = "javascript:alert(1)"
                }
            }
        });

        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(thumbnailJson));
        Assert.Throws<InvalidDataException>(() => CatalogSeeder.ValidateSeedJson(variantJson));
    }

    [Fact]
    public void CatalogSeederIsDisabledByDefaultAndOnlyRunsWhenEnabledInDevelopment()
    {
        var defaultConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var enabledConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SeedCatalog:Enabled"] = "true" })
            .Build();
        var explicitlyDisabledConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SeedCatalog:Enabled"] = "false" })
            .Build();

        Assert.False(CatalogSeeder.IsEnabled(isDevelopment: true, defaultConfiguration));
        Assert.False(CatalogSeeder.IsEnabled(isDevelopment: true, explicitlyDisabledConfiguration));
        Assert.True(CatalogSeeder.IsEnabled(isDevelopment: true, enabledConfiguration));
        Assert.False(CatalogSeeder.IsEnabled(isDevelopment: false, enabledConfiguration));
    }

    [Fact]
    public async Task StartupCatalogSeedFailureIsLoggedAndDoesNotEscape()
    {
        var loggerProvider = new CapturingLoggerProvider();
        await using var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(loggerProvider))
            .BuildServiceProvider();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SeedCatalog:Enabled"] = "true" })
            .Build();

        var exception = await Record.ExceptionAsync(() => CatalogStartup.TrySeedCatalogAsync(
            services, isDevelopment: true, configuration, CancellationToken.None));

        Assert.Null(exception);
        var entry = Assert.Single(loggerProvider.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("Catalog seed failed", entry.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    [Fact]
    public void FactoryUsesExplicitEnvironmentArgumentAndDoesNotDefaultToProduction()
    {
        Assert.Equal("Development", AppDbContextFactory.ResolveEnvironmentName(["--environment", "Development"]));
        Assert.Equal("Test", AppDbContextFactory.ResolveEnvironmentName(["--environment=Test"]));
        Assert.Throws<InvalidOperationException>(() => AppDbContextFactory.ResolveEnvironmentName(["--environment"]));
    }

    [Fact]
    public void FactoryEnvironmentPrecedenceIsArgsThenDotnetThenAspnetcoreThenDevelopment()
    {
        var previousDotnet = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var previousAspnetcore = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        try
        {
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "FromDotnet");
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "FromAspnetcore");
            Assert.Equal("FromArgs", AppDbContextFactory.ResolveEnvironmentName(["--environment=FromArgs"]));
            Assert.Equal("FromDotnet", AppDbContextFactory.ResolveEnvironmentName([]));

            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", " ");
            Assert.Equal("FromAspnetcore", AppDbContextFactory.ResolveEnvironmentName([]));

            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "");
            Assert.Equal("Development", AppDbContextFactory.ResolveEnvironmentName([]));
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnet);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspnetcore);
        }
    }

    [Fact]
    public void FactoryFindsApiProjectFromAssemblyOrNestedWorkingDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"catalog-factory-{Guid.NewGuid():N}");
        var project = Path.Combine(root, "backend", "ElectronicsStore.Api");
        var nested = Path.Combine(project, "bin", "Debug", "net10.0");
        Directory.CreateDirectory(nested);
        try
        {
            File.WriteAllText(Path.Combine(project, "ElectronicsStore.Api.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(project, "appsettings.json"), "{}");
            Assert.Equal(project, AppDbContextFactory.ResolveContentRoot(nested, root));
            Assert.Equal(project, AppDbContextFactory.ResolveContentRoot(nested, Path.Combine(root, "external")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void FactoryLoadsEnvironmentJsonAndEnvironmentVariables()
    {
        var root = Path.Combine(Path.GetTempPath(), $"catalog-config-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var previous = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        try
        {
            File.WriteAllText(Path.Combine(root, "appsettings.json"), "{\"ConnectionStrings\":{\"DefaultConnection\":\"base\"}}");
            File.WriteAllText(Path.Combine(root, "appsettings.SeedTest.json"), "{\"ConnectionStrings\":{\"DefaultConnection\":\"environment-file\"}}");
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", null);
            var baseConfiguration = AppDbContextFactory.BuildConfiguration(root, "Other", typeof(AppDbContextFactory).Assembly);
            Assert.Equal("base", baseConfiguration.GetConnectionString("DefaultConnection"));
            (baseConfiguration as IDisposable)?.Dispose();

            var configuration = AppDbContextFactory.BuildConfiguration(root, "SeedTest", typeof(AppDbContextFactory).Assembly);
            Assert.Equal("environment-file", configuration.GetConnectionString("DefaultConnection"));
            (configuration as IDisposable)?.Dispose();

            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", "environment-variable");
            var overridden = AppDbContextFactory.BuildConfiguration(root, "SeedTest", typeof(AppDbContextFactory).Assembly);
            Assert.Equal("environment-variable", overridden.GetConnectionString("DefaultConnection"));
            (overridden as IDisposable)?.Dispose();
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", previous);
            Directory.Delete(root, recursive: true);
        }
    }
    [Fact]
    public void DevelopmentConfigurationReadsApiProjectUserSecretsFromAnIsolatedDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"catalog-dev-config-{Guid.NewGuid():N}");
        var secretsRoot = Path.Combine(root, "roaming");
        var previousAppData = Environment.GetEnvironmentVariable("APPDATA");
        var previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "appsettings.json"),
                "{\"ConnectionStrings\":{\"DefaultConnection\":\"appsettings-value\"}}");
            File.WriteAllText(Path.Combine(root, "appsettings.Development.json"),
                "{\"ConnectionStrings\":{\"DefaultConnection\":\"development-file-value\"}}");
            var apiAssembly = typeof(AppDbContextFactory).Assembly;
            var userSecretsId = apiAssembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId;
            Assert.False(string.IsNullOrWhiteSpace(userSecretsId));

            var secretsDirectory = Path.Combine(secretsRoot, "Microsoft", "UserSecrets", userSecretsId!);
            Directory.CreateDirectory(secretsDirectory);
            File.WriteAllText(Path.Combine(secretsDirectory, "secrets.json"),
                "{\"ConnectionStrings\":{\"DefaultConnection\":\"isolated-user-secrets-value\"}}");

            Environment.SetEnvironmentVariable("APPDATA", secretsRoot);
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", null);
            var configuration = AppDbContextFactory.BuildConfiguration(
                root, "Development", apiAssembly);
            Assert.Equal("isolated-user-secrets-value", configuration.GetConnectionString("DefaultConnection"));
            (configuration as IDisposable)?.Dispose();

            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", "environment-variable-value");
            var overridden = AppDbContextFactory.BuildConfiguration(root, "Development", apiAssembly);
            Assert.Equal("environment-variable-value", overridden.GetConnectionString("DefaultConnection"));
            (overridden as IDisposable)?.Dispose();
        }
        finally
        {
            Environment.SetEnvironmentVariable("APPDATA", previousAppData);
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", previousConnectionString);
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DevelopmentConfigurationAllowsMissingSecretsFileAndMissingUserSecretsId()
    {
        var root = Path.Combine(Path.GetTempPath(), $"catalog-dev-no-secrets-{Guid.NewGuid():N}");
        var secretsRoot = Path.Combine(root, "roaming");
        var previousAppData = Environment.GetEnvironmentVariable("APPDATA");
        var previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "appsettings.json"),
                "{\"ConnectionStrings\":{\"DefaultConnection\":\"base-value\"}}");
            File.WriteAllText(Path.Combine(root, "appsettings.Development.json"),
                "{\"ConnectionStrings\":{\"DefaultConnection\":\"development-file-value\"}}");

            Environment.SetEnvironmentVariable("APPDATA", secretsRoot);
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", null);

            var apiAssemblyWithoutSecretFile = AppDbContextFactory.BuildConfiguration(
                root, "Development", typeof(AppDbContextFactory).Assembly);
            Assert.Equal("development-file-value", apiAssemblyWithoutSecretFile.GetConnectionString("DefaultConnection"));
            (apiAssemblyWithoutSecretFile as IDisposable)?.Dispose();

            var assemblyWithoutUserSecretsId = AppDbContextFactory.BuildConfiguration(
                root, "Development", typeof(string).Assembly);
            Assert.Equal("development-file-value", assemblyWithoutUserSecretsId.GetConnectionString("DefaultConnection"));
            (assemblyWithoutUserSecretsId as IDisposable)?.Dispose();
        }
        finally
        {
            Environment.SetEnvironmentVariable("APPDATA", previousAppData);
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", previousConnectionString);
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void MissingDefaultConnectionFailsClearlyWithoutEnvironmentFallback()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            AppDbContextFactory.GetRequiredConnectionString(configuration, environmentName: null));

        Assert.Contains("DefaultConnection", exception.Message, StringComparison.Ordinal);
        Assert.Contains("no Production fallback", exception.Message, StringComparison.Ordinal);
    }

    private static string CreateJson(params object[] products) => JsonSerializer.Serialize(new
    {
        categories = new[] { new { name = "Phones", slug = "dien-thoai" } },
        brands = new[] { new { name = "Apple", slug = "apple" } },
        products
    });

    private static object CreateProduct(string slug, string sku) =>
        CreateProduct(slug, [CreateVariant(sku)]);

    private static object CreateProduct(string slug, object[] variants) => new
    {
        name = $"Product {slug}",
        slug,
        categorySlug = "dien-thoai",
        brandSlug = "apple",
        specifications = new { model = "test" },
        images = Array.Empty<object>(),
        variants
    };

    private static object CreateProduct(string slug, object variant) => CreateProduct(slug, [variant]);

    private static object CreateVariant(string sku, long price = 100, int stock = 1) => new
    {
        name = "Variant",
        sku,
        color = "Black",
        storage = (string?)null,
        price,
        originalPrice = (long?)null,
        stockQuantity = stock,
        imageUrl = (string?)null
    };

    private sealed record CapturedLog(LogLevel Level, string Message, Exception? Exception);

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<CapturedLog> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(List<CapturedLog> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            entries.Add(new CapturedLog(logLevel, formatter(state, exception), exception));
        }
    }
}
