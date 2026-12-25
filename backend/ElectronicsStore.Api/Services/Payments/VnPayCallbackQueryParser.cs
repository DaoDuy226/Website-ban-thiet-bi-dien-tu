using Microsoft.AspNetCore.Http;

namespace ElectronicsStore.Api.Services.Payments;

public static class VnPayCallbackQueryParser
{
    public static bool TryCreate(
        IQueryCollection query,
        out IReadOnlyDictionary<string, string?> parameters)
    {
        ArgumentNullException.ThrowIfNull(query);

        var pairs = new List<KeyValuePair<string, string?>>();
        foreach (var (key, values) in query)
        {
            // Request.Query already URL-decodes keys and values once. Never decode here.
            if (values.Count != 1)
            {
                parameters = new Dictionary<string, string?>();
                return false;
            }

            pairs.Add(new KeyValuePair<string, string?>(key, values[0]));
        }

        try
        {
            parameters = VnPayService.CreateCallbackParameters(pairs);
            return true;
        }
        catch (ArgumentException)
        {
            parameters = new Dictionary<string, string?>();
            return false;
        }
    }
}
