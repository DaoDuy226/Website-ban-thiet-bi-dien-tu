using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Services.Payments;

public sealed class VnPayService
{
    private const string SecureHashKey = "vnp_SecureHash";
    private const string SecureHashTypeKey = "vnp_SecureHashType";
    private readonly IOptions<VnPayOptions> options;
    private readonly IHostEnvironment hostEnvironment;
    private readonly VnPayOptionsValidator optionsValidator;

    public VnPayService(
        IOptions<VnPayOptions> options,
        IHostEnvironment hostEnvironment,
        VnPayOptionsValidator optionsValidator)
    {
        this.options = options;
        this.hostEnvironment = hostEnvironment;
        this.optionsValidator = optionsValidator;
    }

    public string CreatePaymentUrl(IReadOnlyDictionary<string, string?> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var (environment, returnUrl) = GetValidatedSettings();
        var values = NormalizeParameters(parameters, rejectSignatureFields: true);
        values.Add("vnp_TmnCode", environment.TmnCode);
        values.Add("vnp_ReturnUrl", returnUrl);

        var signature = ComputeSignature(BuildOutboundSignData(values), environment.HashSecret);
        var query = string.Join("&", values.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));

        // GatewayUrl is validated to contain no query, fragment, or user information.
        return $"{environment.GatewayUrl}?{query}&{SecureHashKey}={signature}";
    }

    /// <summary>
    /// Creates callback parameters from already URL-decoded key/value pairs. Values must be
    /// decoded exactly once by the HTTP query parser; this method never URL-decodes them.
    /// All values for each key must be supplied so duplicate keys can be rejected before a dictionary is made.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> CreateCallbackParameters(
        IEnumerable<KeyValuePair<string, string?>> decodedParameters)
    {
        ArgumentNullException.ThrowIfNull(decodedParameters);
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in decodedParameters)
        {
            ValidateParameterName(key);
            if (!seen.Add(key))
                throw new ArgumentException("Callback query contains a duplicate parameter name.", nameof(decodedParameters));
            result.Add(key, value);
        }

        return result;
    }

    /// <summary>
    /// Verifies callback values that have been URL-decoded exactly once by the caller.
    /// Does not decode values. The caller must reject duplicate query keys before constructing the dictionary.
    /// </summary>
    public bool VerifySignature(IReadOnlyDictionary<string, string?> decodedParameters)
    {
        ArgumentNullException.ThrowIfNull(decodedParameters);

        var (environment, _) = GetValidatedSettings();
        if (!decodedParameters.TryGetValue("vnp_TmnCode", out var tmnCode)
            || !VnPayOptions.IsValidTmnCode(tmnCode)
            || !string.Equals(tmnCode, environment.TmnCode, StringComparison.Ordinal))
        {
            return false;
        }

        var suppliedSignature = decodedParameters
            .FirstOrDefault(pair => string.Equals(pair.Key, SecureHashKey, StringComparison.OrdinalIgnoreCase))
            .Value;
        if (string.IsNullOrWhiteSpace(suppliedSignature))
            return false;

        byte[] suppliedBytes;
        try
        {
            suppliedBytes = Convert.FromHexString(suppliedSignature);
        }
        catch (FormatException)
        {
            return false;
        }

        SortedDictionary<string, string> values;
        try
        {
            values = NormalizeParameters(decodedParameters, rejectSignatureFields: false);
        }
        catch (ArgumentException)
        {
            return false;
        }

        var expectedBytes = Convert.FromHexString(ComputeSignature(
            BuildCallbackSignData(values), environment.HashSecret));
        return suppliedBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
    }

    private (VnPayEnvironmentOptions Environment, string ReturnUrl) GetValidatedSettings()
    {
        var value = options.Value;
        var validation = optionsValidator.Validate(Options.DefaultName, value);
        if (validation.Failed)
        {
            throw new VnPayConfigurationException(
                $"VNPay configuration is invalid: {string.Join(" ", validation.Failures)}");
        }

        var profile = VnPayOptions.ResolveProfile(value.Profile, hostEnvironment);
        var environment = profile == VnPayProfile.Sandbox ? value.Sandbox : value.Production;
        return (environment, value.ReturnUrl);
    }

    private static SortedDictionary<string, string> NormalizeParameters(
        IEnumerable<KeyValuePair<string, string?>> parameters,
        bool rejectSignatureFields)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in parameters)
        {
            ValidateParameterName(key);
            if (!seen.Add(key))
                throw new ArgumentException("VNPay parameter names must be unique, including case variants.", nameof(parameters));

            if (string.Equals(key, SecureHashKey, StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, SecureHashTypeKey, StringComparison.OrdinalIgnoreCase))
            {
                if (rejectSignatureFields)
                    throw new ArgumentException("Signature parameters are generated by the service.", nameof(parameters));
                continue;
            }

            if (rejectSignatureFields
                && (string.Equals(key, "vnp_TmnCode", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "vnp_ReturnUrl", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("Configured VNPay parameters are generated by the service.", nameof(parameters));
            }

            // VNPay's signing examples omit null and empty values, but include whitespace values.
            if (!string.IsNullOrEmpty(value))
                values.Add(key, value);
        }

        return values;
    }

    private static void ValidateParameterName(string key)
    {
        if (string.IsNullOrEmpty(key)
            || !key.StartsWith("vnp_", StringComparison.Ordinal)
            || key.Any(character => !IsAsciiLetterOrDigit(character) && character != '_'))
        {
            throw new ArgumentException("VNPay parameter names must use the documented vnp_ ASCII naming form.", nameof(key));
        }
    }

    private static bool IsAsciiLetterOrDigit(char character) =>
        character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9';

    private static string BuildOutboundSignData(IEnumerable<KeyValuePair<string, string>> values) =>
        string.Join("&", values.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));

    private static string BuildCallbackSignData(IEnumerable<KeyValuePair<string, string>> values) =>
        string.Join("&", values.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));

    private static string ComputeSignature(string signData, string secret)
    {
        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signData));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
