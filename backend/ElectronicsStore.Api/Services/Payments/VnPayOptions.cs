using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Services.Payments;

public enum VnPayProfile
{
    Sandbox,
    Production
}

public sealed class VnPayOptions
{
    public const string SectionName = "VnPay";

    // Development/Production are inferred safely from the host environment.
    // Staging and other environments must set this explicitly.
    public VnPayProfile? Profile { get; set; }
    public string ReturnUrl { get; set; } = string.Empty;
    public VnPayEnvironmentOptions Sandbox { get; set; } = new();
    public VnPayEnvironmentOptions Production { get; set; } = new();

    public static bool IsValidTmnCode(string? value) =>
        value is { Length: 8 } && value.All(character =>
            character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9');

    public static VnPayProfile ResolveProfile(VnPayProfile? configuredProfile, IHostEnvironment hostEnvironment)
    {
        if (configuredProfile is not null && !Enum.IsDefined(configuredProfile.Value))
            throw new InvalidOperationException("VnPay:Profile contains an unsupported profile value.");

        if (hostEnvironment.IsDevelopment())
        {
            if (configuredProfile is VnPayProfile.Production)
                throw new InvalidOperationException("Development may only use the VNPay Sandbox profile.");
            return VnPayProfile.Sandbox;
        }

        if (hostEnvironment.IsProduction())
        {
            if (configuredProfile is VnPayProfile.Sandbox)
                throw new InvalidOperationException("Production may only use the VNPay Production profile.");
            return VnPayProfile.Production;
        }

        return configuredProfile
            ?? throw new InvalidOperationException(
                "VnPay:Profile must be explicitly set for Staging and other environments.");
    }
}

public sealed class VnPayEnvironmentOptions
{
    public string GatewayUrl { get; set; } = string.Empty;

    // Required only for Production. Populate both this and GatewayUrl from the official
    // merchant integration information supplied by VNPay; no Production host is assumed here.
    public string? ExpectedGatewayHost { get; set; }
    public string TmnCode { get; set; } = string.Empty;
    public string HashSecret { get; set; } = string.Empty;
}

public sealed class VnPayOptionsValidator(IHostEnvironment hostEnvironment) : IValidateOptions<VnPayOptions>
{
    // VNPay cấp merchant Sandbox trên một trong hai host này, tùy thời điểm đăng ký.
    private static readonly string[] OfficialSandboxHosts = ["sandbox.vnpayment.vn", "sandbox.vnpaytest.vn"];

    public ValidateOptionsResult Validate(string? name, VnPayOptions options)
    {
        var errors = new List<string>();
        VnPayProfile profile;
        try
        {
            profile = VnPayOptions.ResolveProfile(options.Profile, hostEnvironment);
        }
        catch (InvalidOperationException ex)
        {
            errors.Add(ex.Message);
            return ValidateOptionsResult.Fail(errors);
        }

        ValidateHttpsUrl(options.ReturnUrl, "VnPay:ReturnUrl", errors);

        var selectedName = profile.ToString();
        var selected = profile == VnPayProfile.Sandbox ? options.Sandbox : options.Production;
        if (selected is null)
        {
            errors.Add($"VnPay:{selectedName} configuration is required for the selected environment.");
        }
        else
        {
            ValidateGateway(selected, profile, errors);
            if (!VnPayOptions.IsValidTmnCode(selected.TmnCode))
                errors.Add($"VnPay:{selectedName}:TmnCode must contain exactly 8 ASCII letters or digits.");
            if (string.IsNullOrWhiteSpace(selected.HashSecret))
                errors.Add($"VnPay:{selectedName}:HashSecret is required.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    private static void ValidateGateway(
        VnPayEnvironmentOptions options,
        VnPayProfile profile,
        ICollection<string> errors)
    {
        var key = $"VnPay:{profile}:GatewayUrl";
        if (!ValidateHttpsUrl(options.GatewayUrl, key, errors, out var uri))
            return;

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
            errors.Add($"{key} must not contain query, fragment, or user information.");

        if (profile == VnPayProfile.Sandbox)
        {
            if (!IsSandboxHost(uri))
                errors.Add($"{key} must use the documented VNPay Sandbox host.");
            return;
        }

        if (string.IsNullOrWhiteSpace(options.ExpectedGatewayHost))
        {
            errors.Add("VnPay:Production:ExpectedGatewayHost must be set from official VNPay merchant configuration.");
        }
        else if (!string.Equals(uri.IdnHost, options.ExpectedGatewayHost.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("VnPay:Production:GatewayUrl host must match ExpectedGatewayHost.");
        }

        if (IsSandboxHost(uri))
            errors.Add("VnPay:Production:GatewayUrl must not use the Sandbox host.");
    }

    private static bool IsSandboxHost(Uri uri) =>
        OfficialSandboxHosts.Contains(uri.IdnHost, StringComparer.OrdinalIgnoreCase);

    private static bool ValidateHttpsUrl(string? value, string key, ICollection<string> errors) =>
        ValidateHttpsUrl(value, key, errors, out _);

    private static bool ValidateHttpsUrl(
        string? value,
        string key,
        ICollection<string> errors,
        out Uri uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var parsed)
            && parsed.Scheme == Uri.UriSchemeHttps
            && !string.IsNullOrWhiteSpace(parsed.Host))
        {
            uri = parsed;
            return true;
        }

        errors.Add($"{key} must be an absolute HTTPS URL.");
        uri = null!;
        return false;
    }
}
