using Xunit;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using ElectronicsStore.Api.Services.Payments;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ElectronicsStore.Api.Tests;

public sealed class VnPayServiceTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef";

    [Fact]
    public void CreatePaymentUrl_CreatesSignedAndEncodedQuery()
    {
        var service = CreateService(ValidOptions());
        var url = service.CreatePaymentUrl(new Dictionary<string, string?>
        {
            ["vnp_TxnRef"] = "order 1",
            ["vnp_OrderInfo"] = "C\u1ED9ng + 50% & fee=1"
        });

        Assert.StartsWith("https://sandbox.vnpayment.vn/payment?", url);
        Assert.Contains(
            "vnp_OrderInfo=C%E1%BB%99ng+%2B+50%25+%26+fee%3D1",
            url,
            StringComparison.OrdinalIgnoreCase);

        var queryParameters = new SortedDictionary<string, string>(
            StringComparer.Ordinal);

        var query = new Uri(url).Query.TrimStart('?');

        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=');
            Assert.True(separator > 0);

            var key = WebUtility.UrlDecode(part[..separator])!;
            var value = WebUtility.UrlDecode(part[(separator + 1)..])!;

            queryParameters.Add(key, value);
        }

        Assert.True(queryParameters.Remove("vnp_SecureHash", out var actualSignature));

        var canonical = string.Join("&", queryParameters.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));

        var expectedSignature = Convert.ToHexString(
            HMACSHA512.HashData(
                Encoding.UTF8.GetBytes(Secret),
                Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();

        Assert.Equal(expectedSignature, actualSignature);
    }

    [Fact]
    public void CreatePaymentUrl_ThrowsForMissingOrInvalidConfiguration()
    {
        Assert.Throws<VnPayConfigurationException>(() => CreateService(new VnPayOptions()).CreatePaymentUrl(
            new Dictionary<string, string?>()));

        var invalid = ValidOptions();
        invalid.Sandbox.TmnCode = "short";
        Assert.Throws<VnPayConfigurationException>(() => CreateService(invalid).CreatePaymentUrl(
            new Dictionary<string, string?>()));
    }

    [Fact]
    public void VerifySignature_RejectsInvalidSignatures()
    {
        var service = CreateService(ValidOptions());
        Assert.False(service.VerifySignature(new Dictionary<string, string?>
        {
            ["vnp_TxnRef"] = "123",
            ["vnp_SecureHash"] = "not-a-hash"
        }));
        Assert.False(service.VerifySignature(new Dictionary<string, string?>
        {
            ["vnp_TxnRef"] = "123",
            ["vnp_SecureHash"] = new string('0', 128)
        }));
    }

    [Fact]
    public void VerifySignatureRequiresWellFormedMatchingMerchantCodeAndStillChecksHmac()
    {
        var service = CreateService(ValidOptions());
        var valid = SignedCallback(new Dictionary<string, string?>
        {
            ["vnp_TmnCode"] = "12345678",
            ["vnp_TxnRef"] = "123"
        });
        Assert.True(service.VerifySignature(valid));

        var missing = SignedCallback(new Dictionary<string, string?> { ["vnp_TxnRef"] = "123" });
        Assert.False(service.VerifySignature(missing));

        var empty = SignedCallback(new Dictionary<string, string?>
        {
            ["vnp_TmnCode"] = "",
            ["vnp_TxnRef"] = "123"
        });
        Assert.False(service.VerifySignature(empty));

        var malformed = SignedCallback(new Dictionary<string, string?>
        {
            ["vnp_TmnCode"] = "1234!678",
            ["vnp_TxnRef"] = "123"
        });
        Assert.False(service.VerifySignature(malformed));

        var mismatched = SignedCallback(new Dictionary<string, string?>
        {
            ["vnp_TmnCode"] = "87654321",
            ["vnp_TxnRef"] = "123"
        });
        Assert.False(service.VerifySignature(mismatched));

        var badSignature = new Dictionary<string, string?>(valid)
        {
            ["vnp_SecureHash"] = new string('0', 128)
        };
        Assert.False(service.VerifySignature(badSignature));
    }

    [Fact]
    public void VerifySignatureUsesMerchantCodeFromTheActiveEnvironment()
    {
        var options = new VnPayOptions
        {
            Profile = VnPayProfile.Production,
            ReturnUrl = "https://shop.example.test/payment/return",
            Sandbox = new VnPayEnvironmentOptions
            {
                GatewayUrl = "https://sandbox.vnpayment.vn/payment",
                TmnCode = "12345678",
                HashSecret = Secret
            },
            Production = new VnPayEnvironmentOptions
            {
                GatewayUrl = "https://payments.example.test/payment",
                ExpectedGatewayHost = "payments.example.test",
                TmnCode = "87654321",
                HashSecret = Secret
            }
        };
        var environment = new TestHostEnvironment { EnvironmentName = Environments.Production };
        var service = new VnPayService(Options.Create(options), environment, new VnPayOptionsValidator(environment));

        Assert.False(service.VerifySignature(SignedCallback(new Dictionary<string, string?>
        {
            ["vnp_TmnCode"] = "12345678",
            ["vnp_TxnRef"] = "123"
        })));
        Assert.True(service.VerifySignature(SignedCallback(new Dictionary<string, string?>
        {
            ["vnp_TmnCode"] = "87654321",
            ["vnp_TxnRef"] = "123"
        })));
    }

    [Fact]
    public void CreatePaymentUrl_NormalizesEmptyValuesAndRejectsInvalidOrDuplicateParameters()
    {
        var service = CreateService(ValidOptions());
        var url = service.CreatePaymentUrl(new Dictionary<string, string?>
        {
            ["vnp_Empty"] = "",
            ["vnp_Whitespace"] = " ",
        });
        Assert.DoesNotContain("vnp_Empty=", url);
        Assert.Contains("vnp_Whitespace=+", url);

        Assert.Throws<ArgumentException>(() => service.CreatePaymentUrl(new DuplicateParameters()));
        Assert.Throws<ArgumentException>(() => service.CreatePaymentUrl(new Dictionary<string, string?>
        {
            ["invalid"] = "value"
        }));
    }

    [Theory]
    [InlineData("space value")]
    [InlineData("plus+sign")]
    [InlineData("percent%value")]
    [InlineData("amp&ersand")]
    [InlineData("equal=value")]
    [InlineData("colon:value")]
    [InlineData("slash/value")]
    [InlineData("Tiếng Việt 東京")]
    [InlineData("already decoded + % & = unicode ✓")]
    public void VerifySignature_UsesDecodedCallbackValuesWithoutDecodingAgain(string decodedValue)
    {
        var service = CreateService(ValidOptions());
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_TmnCode"] = "12345678",
            ["vnp_OrderInfo"] = decodedValue,
            ["vnp_TxnRef"] = "ref 1"
        };

        var canonical = string.Join("&", values.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));

        var signature = Convert.ToHexString(
            HMACSHA512.HashData(
                Encoding.UTF8.GetBytes(Secret),
                Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();

        var callback = new Dictionary<string, string?>(
            values.ToDictionary(pair => pair.Key, pair => (string?)pair.Value))
        {
            ["vnp_SecureHash"] = signature
        };

        Assert.True(service.VerifySignature(callback));
    }

    [Fact]
    public void VerifySignature_RejectsSignatureBuiltFromUnencodedCanonicalData()
    {
        var service = CreateService(ValidOptions());

        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_TmnCode"] = "12345678",
            ["vnp_OrderInfo"] = "order: / + % & = value",
            ["vnp_TxnRef"] = "ref 1"
        };

        var incorrectCanonical = string.Join("&",
            values.Select(pair => $"{pair.Key}={pair.Value}"));

        var incorrectSignature = Convert.ToHexString(
            HMACSHA512.HashData(
                Encoding.UTF8.GetBytes(Secret),
                Encoding.UTF8.GetBytes(incorrectCanonical)))
            .ToLowerInvariant();

        var callback = new Dictionary<string, string?>(
            values.ToDictionary(pair => pair.Key, pair => (string?)pair.Value))
        {
            ["vnp_SecureHash"] = incorrectSignature
        };

        Assert.False(service.VerifySignature(callback));
    }

    [Fact]
    public void CreateCallbackParameters_RejectsDuplicateNamesIncludingCaseVariants()
    {
        Assert.Throws<ArgumentException>(() => VnPayService.CreateCallbackParameters(
        [
            new("vnp_TxnRef", "1"),
            new("vnp_txnref", "2")
        ]));
    }

    private static VnPayService CreateService(VnPayOptions options)
    {
        var environment = new TestHostEnvironment { EnvironmentName = Environments.Development };
        return new VnPayService(Options.Create(options), environment, new VnPayOptionsValidator(environment));
    }

    private static Dictionary<string, string?> SignedCallback(IReadOnlyDictionary<string, string?> values)
    {
        var canonicalValues = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            if (!string.IsNullOrEmpty(value)) canonicalValues.Add(key, value);
        }
        var canonical = string.Join("&", canonicalValues.Select(pair =>
            $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));
        var signature = Convert.ToHexString(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        var result = values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        result["vnp_SecureHash"] = signature;
        return result;
    }

    private static VnPayOptions ValidOptions() => new()
    {
        ReturnUrl = "https://example.test/payment/return",
        Sandbox = new VnPayEnvironmentOptions
        {
            GatewayUrl = "https://sandbox.vnpayment.vn/payment",
            TmnCode = "12345678",
            HashSecret = Secret
        }
    };

    private sealed class DuplicateParameters : IReadOnlyDictionary<string, string?>
    {
        private readonly KeyValuePair<string, string?>[] pairs =
        [
            new("vnp_TxnRef", "one"),
            new("vnp_TxnRef", "two")
        ];

        public string? this[string key] => pairs.First(pair => pair.Key == key).Value;
        public IEnumerable<string> Keys => pairs.Select(pair => pair.Key);
        public IEnumerable<string?> Values => pairs.Select(pair => pair.Value);
        public int Count => pairs.Length;
        public bool ContainsKey(string key) => pairs.Any(pair => pair.Key == key);
        public IEnumerator<KeyValuePair<string, string?>> GetEnumerator() => ((IEnumerable<KeyValuePair<string, string?>>)pairs).GetEnumerator();
        public bool TryGetValue(string key, out string? value)
        {
            var pair = pairs.FirstOrDefault(pair => pair.Key == key);
            value = pair.Value;
            return pair.Key is not null;
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => pairs.GetEnumerator();
    }

    private sealed class TestHostEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "ElectronicsStore.Api.Tests";
        public string WebRootPath { get; set; } = string.Empty;
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; } = string.Empty;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
