using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Jumbo.Api.Services.Click;

/// <summary>
/// The settings of the Click payment (environment variables Click__ServiceId, Click__SecretKey, ... on the server; never in the repository).
/// Without the service id and the secret key Prepare / Complete answer "sign check failed" (-1) to everybody and the site hides the button.
/// </summary>
public class ClickOptions
{
    /// <summary>The id of the service (<c>service_id</c>) in merchant.click.uz; goes in the pay link and in every signature.</summary>
    public string ServiceId { get; init; } = string.Empty;

    /// <summary>The id of the merchant (<c>merchant_id</c>); goes in the pay link.</summary>
    public string MerchantId { get; init; } = string.Empty;

    /// <summary>The user of the Merchant API (<c>merchant_user_id</c>); used for the status / reversal calls (not by the Shop API).</summary>
    public string MerchantUserId { get; init; } = string.Empty;

    /// <summary>The secret key of the service: the signature of every call of Click is made with it. Never leaves the server.</summary>
    public string SecretKey { get; init; } = string.Empty;

    /// <summary>The pay page of Click.</summary>
    public string PayUrl { get; init; } = "https://my.click.uz/services/pay";

    /// <summary>The site the learner returns to after the payment page.</summary>
    public string ReturnBaseUrl { get; init; } = "https://jumbo.uz";

    /// <summary>The Shop API is on: the service id and the secret key are set.</summary>
    public bool Enabled => ServiceId.Length > 0 && SecretKey.Length > 0;

    /// <summary>The merchant id is set too, so a pay link can be made. The button needs both.</summary>
    public bool MerchantConfigured => MerchantId.Length > 0;

    public bool CanTakePayments => Enabled && MerchantConfigured;

    public static ClickOptions From(IConfiguration c)
    {
        string S(string key) => (c["Click:" + key] ?? string.Empty).Trim();
        var pay = S("PayUrl");
        var back = S("ReturnBaseUrl");
        return new ClickOptions
        {
            ServiceId = S("ServiceId"),
            MerchantId = S("MerchantId"),
            MerchantUserId = S("MerchantUserId"),
            SecretKey = S("SecretKey"),
            PayUrl = pay.Length > 0 ? pay.TrimEnd('/') : "https://my.click.uz/services/pay",
            ReturnBaseUrl = back.Length > 0 ? back.TrimEnd('/') : "https://jumbo.uz",
        };
    }

    /// <summary>
    /// The Click page of an order: the service, the merchant, the amount (so'm with two decimals, as Click wants it), the order number as
    /// <c>transaction_param</c> (Click gives it back as <c>merchant_trans_id</c>) and the way back.
    /// </summary>
    public string PayLink(long orderId, long amountSum) =>
        $"{PayUrl}?service_id={Uri.EscapeDataString(ServiceId)}&merchant_id={Uri.EscapeDataString(MerchantId)}"
        + $"&amount={FormatAmount(amountSum)}&transaction_param={orderId}"
        + $"&return_url={Uri.EscapeDataString($"{ReturnBaseUrl}/plans/paid/{orderId}")}";

    public static string FormatAmount(long sum) => sum.ToString("0", CultureInfo.InvariantCulture) + ".00";

    /// <summary>
    /// The signature of a call of Click: md5 of the fields in the order of the protocol, glued as they were sent (Prepare has no prepare id: pass
    /// null for it), lower-case hex. <c>click_trans_id + service_id + SECRET_KEY + merchant_trans_id + [merchant_prepare_id] + amount + action + sign_time</c>.
    /// </summary>
    public string Sign(string clickTransId, string serviceId, string merchantTransId, string? merchantPrepareId, string amount, string action, string signTime)
    {
        var text = clickTransId + serviceId + SecretKey + merchantTransId + (merchantPrepareId ?? string.Empty) + amount + action + signTime;
        return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    /// <summary>Does the signature the caller sent equal ours (compared in constant time, case does not matter)?</summary>
    public static bool SignMatches(string given, string expected)
    {
        var a = Encoding.ASCII.GetBytes(given.Trim().ToLowerInvariant());
        var b = Encoding.ASCII.GetBytes(expected);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }
}

/// <summary>An error of the Shop API: Click gets its code and note in the JSON answer (with HTTP 200, as the protocol wants).</summary>
public class ClickException(int code, string note) : Exception($"{code}: {note}")
{
    public int Code { get; } = code;
    public string Note { get; } = note;

    public static ClickException SignFailed() => new(-1, "SIGN CHECK FAILED!");
    public static ClickException WrongAmount() => new(-2, "Incorrect parameter amount");
    public static ClickException ActionNotFound() => new(-3, "Action not found");
    public static ClickException AlreadyPaid() => new(-4, "Already paid");
    public static ClickException OrderNotFound() => new(-5, "User does not exist");
    public static ClickException TransactionNotFound() => new(-6, "Transaction does not exist");
    public static ClickException CannotUpdate() => new(-7, "Failed to update user");
    public static ClickException BadRequest(string? what = null) => new(-8, what is null ? "Error in request from click" : $"Error in request from click: {what}");
    public static ClickException Cancelled() => new(-9, "Transaction cancelled");
}
