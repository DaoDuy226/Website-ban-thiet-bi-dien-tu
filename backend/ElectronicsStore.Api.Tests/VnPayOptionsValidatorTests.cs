using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class VnPayOptionsValidatorTests
{
    [Fact]
    public void Production_RejectsMissingExpectedGatewayHost()
    {
        var result = Validate(Environments.Production, ProductionOptions(expectedHost: null));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("ExpectedGatewayHost", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("sandbox.vnpayment.vn", true)]
    [InlineData("sandbox.vnpaytest.vn", true)]
    [InlineData("vnpaytest.vn.example.com", false)]
    [InlineData("other.vnpaytest.vn", false)]
    public void Sandbox_AcceptsOnlyKnownGatewayHosts(string host, bool accepted)
    {
        var options = SandboxOptions(profile: VnPayProfile.Sandbox);
        options.Sandbox.GatewayUrl = $"https://{host}/paymentv2/vpcpay.html";

        Assert.Equal(accepted, Validate(Environments.Development, options).Succeeded);
    }

    [Theory]
    [InlineData("sandbox.vnpayment.vn")]
    [InlineData("sandbox.vnpaytest.vn")]
    public void Production_RejectsSandboxGatewayHost(string host)
    {
        var options = ProductionOptions(expectedHost: host);
        options.Production.GatewayUrl = $"https://{host}/payment";

        var result = Validate(Environments.Production, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("must not use the Sandbox host", StringComparison.Ordinal));
    }

    [Fact]
    public void Production_RejectsGatewayHostThatDoesNotMatchExpectedHost()
    {
        var options = ProductionOptions(expectedHost: "payments.example.test");
        options.Production.GatewayUrl = "https://other.example.test/payment";

        var result = Validate(Environments.Production, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("must match ExpectedGatewayHost", StringComparison.Ordinal));
    }

    [Fact]
    public void Staging_RequiresExplicitProfile()
    {
        var result = Validate("Staging", SandboxOptions(profile: null));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Profile must be explicitly set", StringComparison.Ordinal));
    }

    [Fact]
    public void Development_RejectsProductionProfile()
    {
        var result = Validate(Environments.Development, ProductionOptions(profile: VnPayProfile.Production,
            expectedHost: "payments.example.test"));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("Development may only use", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsNonHttpsReturnUrl()
    {
        var options = SandboxOptions();
        options.ReturnUrl = "http://example.test/return";

        var result = Validate(Environments.Development, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("ReturnUrl must be an absolute HTTPS URL", StringComparison.Ordinal));
    }

    [Fact]
    public void SandboxConfiguration_IsValid()
    {
        var result = Validate(Environments.Development, SandboxOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validator_RejectsMalformedMerchantCode()
    {
        var options = SandboxOptions();
        options.Sandbox.TmnCode = "TEST 234";

        var result = Validate(Environments.Development, options);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Failures!, failure => failure.Contains("TmnCode must contain exactly 8 ASCII letters or digits", StringComparison.Ordinal));
    }

    [Fact]
    public void ProductionConfiguration_IsValid()
    {
        var result = Validate(Environments.Production,
            ProductionOptions(expectedHost: "payments.example.test"));

        Assert.True(result.Succeeded);
    }

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(string environmentName, VnPayOptions options)
    {
        var environment = new TestHostEnvironment { EnvironmentName = environmentName };
        return new VnPayOptionsValidator(environment).Validate(VnPayOptions.SectionName, options);
    }

    private static VnPayOptions SandboxOptions(VnPayProfile? profile = null) => new()
    {
        Profile = profile,
        ReturnUrl = "https://shop.example.test/payment/return",
        Sandbox = new VnPayEnvironmentOptions
        {
            GatewayUrl = "https://sandbox.vnpayment.vn/payment",
            TmnCode = "TEST1234",
            HashSecret = "unit-test-secret"
        }
    };

    private static VnPayOptions ProductionOptions(
        string? expectedHost,
        VnPayProfile? profile = VnPayProfile.Production) => new()
    {
        Profile = profile,
        ReturnUrl = "https://shop.example.test/payment/return",
        Production = new VnPayEnvironmentOptions
        {
            GatewayUrl = "https://payments.example.test/payment",
            ExpectedGatewayHost = expectedHost,
            TmnCode = "TEST1234",
            HashSecret = "unit-test-secret"
        }
    };

    private sealed class TestHostEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "ElectronicsStore.Api.Tests";
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
