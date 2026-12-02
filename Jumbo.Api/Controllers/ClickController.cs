using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Jumbo.Api.Services.Click;
using Microsoft.AspNetCore.Mvc;

namespace Jumbo.Api.Controllers;

/// <summary>
/// The Shop API that Click calls: Prepare (action 0) and Complete (action 1), form-urlencoded POST, every call signed with the secret key of the
/// service (md5). The answer is always JSON with HTTP 200, errors included (the code is in "error"). Click is told this address in merchant.click.uz;
/// one address serves both calls (the action tells which), and /prepare and /complete are the same thing with the action checked.
/// The signature is checked before anything else is read; without the service id and the secret key nobody gets past it.
/// </summary>
[ApiController]
public class ClickController(ClickService click, IConfiguration config, ILogger<ClickController> log) : ControllerBase
{
    private static readonly JsonSerializerOptions Out = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [HttpPost("api/click")]
    public Task<IActionResult> Any() => HandleAsync(null);

    [HttpPost("api/click/prepare")]
    public Task<IActionResult> Prepare() => HandleAsync(0);

    [HttpPost("api/click/complete")]
    public Task<IActionResult> Complete() => HandleAsync(1);

    private async Task<IActionResult> HandleAsync(int? onlyAction)
    {
        string? clickTransId = null, merchantTransId = null;
        try
        {
            var opts = ClickOptions.From(config);
            if (!opts.Enabled) throw ClickException.SignFailed();           // not switched on: nobody gets in
            if (!Request.HasFormContentType) throw ClickException.BadRequest();

            var form = await Request.ReadFormAsync();
            string F(string name) => form[name].ToString().Trim();
            clickTransId = F("click_trans_id");
            merchantTransId = F("merchant_trans_id");
            var serviceId = F("service_id");
            var prepareText = F("merchant_prepare_id");
            var amountText = F("amount");
            var actionText = F("action");
            var signTime = F("sign_time");
            var signString = F("sign_string");

            // the signature: with the fields as Click sent them (a missing one is a bad request, a wrong signature is -1)
            if (clickTransId.Length == 0 || serviceId.Length == 0 || merchantTransId.Length == 0 || amountText.Length == 0 || actionText.Length == 0
                || signTime.Length == 0 || signString.Length == 0)
                throw ClickException.BadRequest();
            if (!int.TryParse(actionText, NumberStyles.None, CultureInfo.InvariantCulture, out var action) || action is not (0 or 1))
                throw ClickException.ActionNotFound();
            var expected = opts.Sign(clickTransId, serviceId, merchantTransId, action == 1 ? prepareText : null, amountText, actionText, signTime);
            if (!ClickOptions.SignMatches(signString, expected)) throw ClickException.SignFailed();
            if (serviceId != opts.ServiceId) throw ClickException.BadRequest("service_id");
            if (onlyAction is { } only && only != action) throw ClickException.ActionNotFound();

            var call = Parse(form, action, clickTransId, merchantTransId, prepareText, amountText);
            if (action == 0)
            {
                var id = await click.PrepareAsync(call);
                log.LogInformation("Click prepare: ok, order {Order}", call.OrderId);
                return Answer(clickTransId, merchantTransId, "merchant_prepare_id", id);
            }
            else
            {
                var id = await click.CompleteAsync(call);
                log.LogInformation("Click complete: ok, order {Order}", call.OrderId);
                return Answer(clickTransId, merchantTransId, "merchant_confirm_id", id);
            }
        }
        catch (ClickException ex)
        {
            log.LogInformation("Click: error {Code}", ex.Code);
            return Error(clickTransId, merchantTransId, ex);
        }
        catch (Exception ex)
        {
            // never leaks details to the caller; the log has them (and never the signature or the key)
            log.LogError(ex, "Click: the call failed");
            return Error(clickTransId, merchantTransId, new ClickException(-7, "Failed to update user"));
        }
    }

    private static ClickCall Parse(IFormCollection form, int action, string clickTransId, string merchantTransId, string prepareText, string amountText)
    {
        if (!long.TryParse(clickTransId, NumberStyles.None, CultureInfo.InvariantCulture, out var transId)) throw ClickException.BadRequest("click_trans_id");
        if (!long.TryParse(merchantTransId, NumberStyles.None, CultureInfo.InvariantCulture, out var orderId) || orderId <= 0) throw ClickException.OrderNotFound();
        if (!decimal.TryParse(amountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0) throw ClickException.WrongAmount();

        long.TryParse(form["click_paydoc_id"].ToString().Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var paydocId);
        int.TryParse(form["error"].ToString().Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var error);

        long? prepareId = null;
        if (action == 1)
        {
            if (!long.TryParse(prepareText, NumberStyles.None, CultureInfo.InvariantCulture, out var p)) throw ClickException.TransactionNotFound();
            prepareId = p;
        }
        return new ClickCall(transId, paydocId, orderId, amount, prepareId, error);
    }

    // ---- the answers --------------------------------------------------------------------------------------------------------------------

    private ContentResult Answer(string clickTransId, string merchantTransId, string idName, long id) => Json(new Dictionary<string, object?>
    {
        ["click_trans_id"] = NumberOrText(clickTransId),
        ["merchant_trans_id"] = merchantTransId,
        [idName] = id,
        ["error"] = 0,
        ["error_note"] = "Success",
    });

    private ContentResult Error(string? clickTransId, string? merchantTransId, ClickException ex) => Json(new Dictionary<string, object?>
    {
        ["click_trans_id"] = NumberOrText(clickTransId),
        ["merchant_trans_id"] = merchantTransId ?? string.Empty,
        ["error"] = ex.Code,
        ["error_note"] = ex.Note,
    });

    private static object NumberOrText(string? s) => long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : (object)(s ?? string.Empty);

    private ContentResult Json(object body) => new()
    {
        Content = JsonSerializer.Serialize(body, Out), ContentType = "application/json; charset=utf-8", StatusCode = StatusCodes.Status200OK,
    };
}
