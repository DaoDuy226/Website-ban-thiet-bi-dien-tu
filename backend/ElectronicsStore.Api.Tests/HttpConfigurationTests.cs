using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Extensions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class HttpConfigurationTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value)).Build();

    private static CorsPolicy CorsPolicyOf(IConfiguration config, bool allowLocalhost)
    {
        using var provider = new ServiceCollection().AddLogging().AddFrontendCors(config, allowLocalhost).BuildServiceProvider();
        return provider.GetRequiredService<IOptions<CorsOptions>>().Value.GetPolicy(ServiceCollectionExtensions.FrontendCorsPolicy)!;
    }

    [Fact]
    public void LocalhostIsAllowedOnlyInDevelopmentWhenNothingIsConfigured()
    {
        Assert.Equal(["http://localhost:5173", "https://localhost:5173"], CorsPolicyOf(Config(), true).Origins);
        Assert.Empty(CorsPolicyOf(Config(), false).Origins);
    }

    [Fact]
    public void ConfiguredOriginsReplaceLocalhostAndCredentialsAreOff()
    {
        var policy = CorsPolicyOf(Config(("Cors:AllowedOrigins:0", "https://shop.example.com/")), true);

        Assert.Equal(["https://shop.example.com"], policy.Origins);
        Assert.False(policy.SupportsCredentials);
    }

    [Theory]
    [InlineData("Jwt:Key", "ngan")]
    [InlineData("Jwt:Issuer", "")]
    [InlineData("Jwt:Audience", " ")]
    [InlineData("Jwt:ExpiresInMinutes", "0")]
    [InlineData("Jwt:ExpiresInMinutes", "-5")]
    public void InvalidJwtSettingStopsStartup(string key, string value)
    {
        var config = Config(("Jwt:Key", new string('k', 40)), ("Jwt:Issuer", "a"), ("Jwt:Audience", "b"));
        config[key] = value;

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddJwtAuthentication(config));
    }

    [Fact]
    public void OnlyTheSigningAlgorithmInUseIsAccepted()
    {
        var config = Config(("Jwt:Key", new string('k', 40)), ("Jwt:Issuer", "a"), ("Jwt:Audience", "b"));
        using var provider = new ServiceCollection().AddLogging().AddJwtAuthentication(config).BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.Equal([SecurityAlgorithms.HmacSha256], options.TokenValidationParameters.ValidAlgorithms);
    }

    [Theory]
    [InlineData("/uploads/a.png?v=2", "https://api.example.com/uploads/a.png?v=2")]
    [InlineData("/uploads/a.svg#icon", "https://api.example.com/uploads/a.svg#icon")]
    [InlineData("uploads/ảnh 1.png", "https://api.example.com/uploads/%E1%BA%A3nh%201.png")]
    [InlineData("https://cdn.example.com/a.png?w=300", "https://cdn.example.com/a.png?w=300")]
    [InlineData(null, null)]
    public void ToAbsoluteUrlKeepsQueryAndFragment(string? url, string? expected)
    {
        var request = new DefaultHttpContext().Request;
        request.Scheme = "https";
        request.Host = new HostString("api.example.com");

        Assert.Equal(expected, request.ToAbsoluteUrl(url));
    }
}
