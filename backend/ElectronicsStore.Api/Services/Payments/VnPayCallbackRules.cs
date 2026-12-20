using System.Globalization;
using ElectronicsStore.Api.Entities;

namespace ElectronicsStore.Api.Services.Payments;

public sealed record VnPayCallbackData(
    string TxnRef,
    long Amount,
    string ResponseCode,
    string TransactionStatus,
    string TransactionNo);

public static class VnPayCallbackRules
{
    public static bool HasMatchingPaymentIdentity(Payment? payment, string txnRef) =>
        payment is not null
        && string.Equals(payment.TxnRef, txnRef, StringComparison.Ordinal)
        && string.Equals(payment.Provider, "vnpay", StringComparison.OrdinalIgnoreCase)
        && payment.Order is not null
        && payment.Order.PaymentMethod == PaymentMethod.VnPay;

    public static bool HasMatchingAmount(Payment? payment, long callbackAmount)
    {
        if (payment?.Order is null || payment.Amount < 0 || payment.Amount != payment.Order.TotalAmount)
            return false;

        try
        {
            return callbackAmount == checked(payment.Amount * 100);
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    public static bool TryReadRequiredData(
        IReadOnlyDictionary<string, string?> parameters,
        out VnPayCallbackData? callback)
    {
        callback = null;
        if (!TryGet(parameters, "vnp_TxnRef", out var txnRef)
            || txnRef.Length > 100
            || !TryGet(parameters, "vnp_Amount", out var amountText)
            || amountText.Length > 12
            || !TryGet(parameters, "vnp_ResponseCode", out var responseCode)
            || !TryGet(parameters, "vnp_TransactionStatus", out var transactionStatus)
            || !TryGet(parameters, "vnp_TransactionNo", out var transactionNo)
            || !IsTwoDigitCode(responseCode)
            || !IsTwoDigitCode(transactionStatus)
            || transactionNo.Length > 15
            || transactionNo.Any(character => character is < '0' or > '9')
            || !long.TryParse(amountText, NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
            || amount <= 0)
        {
            return false;
        }

        callback = new VnPayCallbackData(txnRef, amount, responseCode, transactionStatus, transactionNo);
        return true;
    }

    public static bool IsSuccess(VnPayCallbackData callback) =>
        callback.ResponseCode == "00" && callback.TransactionStatus == "00";

    public static PaymentAttemptStatus? GetCertainNonSuccessStatus(VnPayCallbackData callback)
    {
        if (callback.TransactionStatus != "02")
            return null;

        return callback.ResponseCode switch
        {
            // VNPay error table: waiting time expired; customer cancelled.
            "11" => PaymentAttemptStatus.Expired,
            "24" => PaymentAttemptStatus.Failed,
            _ => null
        };
    }

    private static bool TryGet(
        IReadOnlyDictionary<string, string?> parameters,
        string key,
        out string value)
    {
        if (parameters.TryGetValue(key, out var found) && !string.IsNullOrWhiteSpace(found))
        {
            value = found;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static bool IsTwoDigitCode(string value) =>
        value.Length == 2 && value.All(character => character is >= '0' and <= '9');
}
