using System.Net.Http.Json;
using System.Text.Json;
using Jumbo.Api.Services.Click;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Tests;

/// <summary>The calls of Click to the Shop API, signed the way Click signs them (md5 with the secret key of the service).</summary>
public static class ClickRig
{
    public const string ServiceId = "12345";
    public const string MerchantId = "67890";
    public const string SecretKey = "click-secret-of-the-tests";

    private static readonly ClickOptions Opts = new() { ServiceId = ServiceId, MerchantId = MerchantId, SecretKey = SecretKey };

    private static long _transId = 5_000_000_000 + Random.Shared.NextInt64(1_000_000_000);
    public static long NewClickTransId() => Interlocked.Increment(ref _transId);

    public static async Task<JsonElement> PrepareAsync(PaymeRig rig, long clickTransId, long orderId, string amount, string? sign = null, string? serviceId = null, string path = "/api/click")
        => await CallAsync(rig, path, clickTransId, orderId, null, amount, 0, 0, sign, serviceId);

    public static async Task<JsonElement> CompleteAsync(PaymeRig rig, long clickTransId, long orderId, long prepareId, string amount, int error = 0, string? sign = null, string path = "/api/click")
        => await CallAsync(rig, path, clickTransId, orderId, prepareId, amount, 1, error, sign, null);

    public static async Task<JsonElement> CallAsync(PaymeRig rig, string path, long clickTransId, long orderId, long? prepareId, string amount, int action, int error, string? sign, string? serviceId)
    {
        const string signTime = "2026-12-02 15:00:00";
        var sid = serviceId ?? ServiceId;
        var signature = sign ?? Opts.Sign(clickTransId.ToString(), sid, orderId.ToString(), prepareId?.ToString(), amount, action.ToString(), signTime);
        var fields = new Dictionary<string, string>
        {
            ["click_trans_id"] = clickTransId.ToString(), ["service_id"] = sid, ["click_paydoc_id"] = "999", ["merchant_trans_id"] = orderId.ToString(),
            ["amount"] = amount, ["action"] = action.ToString(), ["error"] = error.ToString(), ["error_note"] = "", ["sign_time"] = signTime, ["sign_string"] = signature,
        };
        if (prepareId is { } p) fields["merchant_prepare_id"] = p.ToString();
        var response = await rig.Factory.CreateClient().PostAsync(path, new FormUrlEncodedContent(fields));
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    public static int Error(JsonElement answer) => answer.GetProperty("error").GetInt32();
    public static long Id(JsonElement answer, string name) => answer.GetProperty(name).GetInt64();
}

public class ClickTests : IClassFixture<ApiFactory>, IDisposable
{
    private readonly PaymeRig _rig;

    public ClickTests(ApiFactory api) => _rig = new PaymeRig(api);
    public void Dispose() => _rig.Dispose();

    private async Task<(HttpClient client, int userId, long orderId, string amount)> ReadyAsync(string plan = Plans.Silver, string period = Plans.Month)
    {
        var (client, userId, _, _) = await _rig.NewUserAsync();
        var (orderId, sum, _) = await _rig.NewOrderAsync(client, plan, period, provider: "click");
        return (client, userId, orderId, ClickOptions.FormatAmount(sum));
    }

    // ---- the pay link and the settings ----------------------------------------------------------------------------------------------------
    [Fact]
    public async Task The_config_says_that_click_is_on_and_the_order_has_a_pay_link_with_everything_Click_needs()
    {
        var config = await _rig.Factory.CreateClient().GetFromJsonAsync<PaymentsConfigDto>("/api/payments/config");
        Assert.True(config!.ClickEnabled);

        var (client, _, _, _) = await _rig.NewUserAsync();
        var (orderId, sum, url) = await _rig.NewOrderAsync(client, Plans.Gold, Plans.Month, provider: "click");
        var uri = new Uri(url);
        Assert.Equal("my.click.uz", uri.Host);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        Assert.Equal(ClickRig.ServiceId, query["service_id"]);
        Assert.Equal(ClickRig.MerchantId, query["merchant_id"]);
        Assert.Equal($"{sum}.00", query["amount"]);
        Assert.Equal(orderId.ToString(), query["transaction_param"]);
        Assert.Equal($"https://jumbo.uz/plans/paid/{orderId}", query["return_url"]);
        Assert.DoesNotContain(ClickRig.SecretKey, url);
    }

    [Fact]
    public async Task An_unknown_provider_is_refused_and_payme_is_still_the_default()
    {
        var (client, _, _, _) = await _rig.NewUserAsync();
        var bad = await client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest { Plan = "silver", Period = "month", Provider = "paynet" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);
        var (_, _, url) = await _rig.NewOrderAsync(client);
        Assert.StartsWith("https://checkout.paycom.uz/", url);
    }

    [Fact]
    public async Task Without_the_keys_click_gets_nothing_and_the_site_has_no_button()
    {
        using var off = new PaymeRig(_rig.Factory, new() { ["Click:SecretKey"] = " ", ["Click:ServiceId"] = " " });
        Assert.False((await off.Factory.CreateClient().GetFromJsonAsync<PaymentsConfigDto>("/api/payments/config"))!.ClickEnabled);
        var (client, _, _, _) = await off.NewUserAsync();
        var r = await client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest { Plan = "silver", Period = "month", Provider = "click" });
        Assert.Equal(System.Net.HttpStatusCode.Conflict, r.StatusCode);
        var answer = await ClickRig.PrepareAsync(off, 1, 1, "50000.00");
        Assert.Equal(-1, ClickRig.Error(answer));
    }

    // ---- the signature --------------------------------------------------------------------------------------------------------------------
    [Fact]
    public async Task A_wrong_signature_is_refused_and_nothing_is_created()
    {
        var (_, _, orderId, amount) = await ReadyAsync();
        var answer = await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, amount, sign: new string('a', 32));
        Assert.Equal(-1, ClickRig.Error(answer));
        Assert.Equal("new", _rig.OrderStatus(orderId));
        Assert.Equal(0, _rig.WithDb(db => db.ClickTransactions.Count(t => t.PaymentOrderId == orderId)));
    }

    [Fact]
    public async Task A_signature_made_with_another_amount_is_refused()
    {
        var (_, _, orderId, _) = await ReadyAsync();
        var id = ClickRig.NewClickTransId();
        // the signature is for 50000.00, the call says 1.00
        var good = new ClickOptions { ServiceId = ClickRig.ServiceId, SecretKey = ClickRig.SecretKey }
            .Sign(id.ToString(), ClickRig.ServiceId, orderId.ToString(), null, "50000.00", "0", "2026-12-02 15:00:00");
        var answer = await ClickRig.PrepareAsync(_rig, id, orderId, "1.00", sign: good);
        Assert.Equal(-1, ClickRig.Error(answer));
    }

    [Fact]
    public async Task Another_service_id_is_refused()
    {
        var (_, _, orderId, amount) = await ReadyAsync();
        var answer = await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, amount, serviceId: "99999");
        Assert.NotEqual(0, ClickRig.Error(answer));
    }

    [Fact]
    public async Task The_action_must_fit_the_address()
    {
        var (_, _, orderId, amount) = await ReadyAsync();
        var answer = await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, amount, path: "/api/click/complete");
        Assert.Equal(-3, ClickRig.Error(answer));
    }

    // ---- the payment ----------------------------------------------------------------------------------------------------------------------
    [Fact]
    public async Task A_payment_switches_the_version_on_and_the_order_follows()
    {
        var (client, userId, orderId, amount) = await ReadyAsync();
        var transId = ClickRig.NewClickTransId();

        var prepare = await ClickRig.PrepareAsync(_rig, transId, orderId, amount);
        Assert.Equal(0, ClickRig.Error(prepare));
        Assert.Equal(transId, ClickRig.Id(prepare, "click_trans_id"));
        var prepareId = ClickRig.Id(prepare, "merchant_prepare_id");
        Assert.Equal("waiting", _rig.OrderStatus(orderId));
        Assert.NotEqual(Plans.Silver, _rig.PlanOf(userId).plan);          // not yet on

        var complete = await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, amount);
        Assert.Equal(0, ClickRig.Error(complete));
        Assert.Equal(prepareId, ClickRig.Id(complete, "merchant_confirm_id"));

        var (plan, until) = _rig.PlanOf(userId);
        Assert.Equal(Plans.Silver, plan);
        Assert.True(until > DateTime.UtcNow.AddDays(28));
        var seen = await client.GetFromJsonAsync<PaymentOrderDto>($"/api/payments/orders/{orderId}");
        Assert.Equal("paid", seen!.Status);
        Assert.NotNull(seen.PaidAt);
    }

    [Fact]
    public async Task A_repeated_prepare_gets_the_same_answer_and_a_repeated_complete_pays_once()
    {
        var (_, userId, orderId, amount) = await ReadyAsync();
        var transId = ClickRig.NewClickTransId();

        var first = await ClickRig.PrepareAsync(_rig, transId, orderId, amount);
        var again = await ClickRig.PrepareAsync(_rig, transId, orderId, amount);
        Assert.Equal(ClickRig.Id(first, "merchant_prepare_id"), ClickRig.Id(again, "merchant_prepare_id"));

        var prepareId = ClickRig.Id(first, "merchant_prepare_id");
        Assert.Equal(0, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, amount)));
        var until = _rig.PlanOf(userId).until;
        Assert.Equal(-4, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, amount)));       // already paid
        Assert.Equal(until, _rig.PlanOf(userId).until);                                                                   // not lengthened twice
        Assert.Equal(-4, ClickRig.Error(await ClickRig.PrepareAsync(_rig, transId, orderId, amount)));
    }

    [Fact]
    public async Task A_wrong_amount_or_order_is_refused()
    {
        var (_, _, orderId, amount) = await ReadyAsync();
        Assert.Equal(-2, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, "49999.00")));
        Assert.Equal(-2, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, "50000.50")));
        Assert.Equal(-5, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), 9_000_000_000, amount)));
        Assert.Equal("new", _rig.OrderStatus(orderId));

        // Complete with another amount does not pay
        var transId = ClickRig.NewClickTransId();
        var prepareId = ClickRig.Id(await ClickRig.PrepareAsync(_rig, transId, orderId, amount), "merchant_prepare_id");
        Assert.Equal(-2, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, "1.00")));
        Assert.Equal("waiting", _rig.OrderStatus(orderId));
    }

    [Fact]
    public async Task Complete_needs_the_prepared_payment_of_that_very_order()
    {
        var (_, _, orderId, amount) = await ReadyAsync();
        Assert.Equal(-6, ClickRig.Error(await ClickRig.CompleteAsync(_rig, ClickRig.NewClickTransId(), orderId, 8_000_000_000, amount)));

        var transId = ClickRig.NewClickTransId();
        var prepareId = ClickRig.Id(await ClickRig.PrepareAsync(_rig, transId, orderId, amount), "merchant_prepare_id");
        Assert.Equal(-6, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId + 1, orderId, prepareId, amount)));      // another Click payment
        var (_, _, otherOrder, _) = await ReadyAsync();
        Assert.Equal(-5, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId, otherOrder, prepareId, amount)));       // another order
        Assert.Equal("waiting", _rig.OrderStatus(orderId));
    }

    [Fact]
    public async Task A_payment_that_failed_at_Click_frees_the_order_to_be_paid_again()
    {
        var (_, userId, orderId, amount) = await ReadyAsync();
        var transId = ClickRig.NewClickTransId();
        var prepareId = ClickRig.Id(await ClickRig.PrepareAsync(_rig, transId, orderId, amount), "merchant_prepare_id");

        var failed = await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, amount, error: -5017);
        Assert.Equal(-9, ClickRig.Error(failed));
        Assert.Equal("new", _rig.OrderStatus(orderId));
        Assert.NotEqual(Plans.Silver, _rig.PlanOf(userId).plan);
        var cancelled = _rig.WithDb(db => db.ClickTransactions.AsNoTracking().Single(t => t.ClickTransactionId == prepareId));
        Assert.Equal(ClickStates.Cancelled, cancelled.State);
        Assert.Equal(-5017, cancelled.ClickError);

        // the cancelled payment cannot be completed later
        Assert.Equal(-9, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, amount)));

        // a new payment of the same order works
        var next = ClickRig.NewClickTransId();
        var nextPrepare = ClickRig.Id(await ClickRig.PrepareAsync(_rig, next, orderId, amount), "merchant_prepare_id");
        Assert.Equal(0, ClickRig.Error(await ClickRig.CompleteAsync(_rig, next, orderId, nextPrepare, amount)));
        Assert.Equal(Plans.Silver, _rig.PlanOf(userId).plan);
    }

    [Fact]
    public async Task A_paid_order_cannot_be_paid_again_by_another_payment()
    {
        var (_, _, orderId, amount) = await ReadyAsync();
        var transId = ClickRig.NewClickTransId();
        var prepareId = ClickRig.Id(await ClickRig.PrepareAsync(_rig, transId, orderId, amount), "merchant_prepare_id");
        await ClickRig.CompleteAsync(_rig, transId, orderId, prepareId, amount);
        Assert.Equal(-4, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, amount)));
    }

    // ---- two payments of one order ----------------------------------------------------------------------------------------------------------
    [Fact]
    public async Task A_second_payment_is_not_prepared_while_the_first_is_young_and_replaces_it_when_it_is_old()
    {
        using var rig = new PaymeRig(_rig.Factory);
        var (client, _, _, _) = await rig.NewUserAsync();
        var (orderId, sum, _) = await rig.NewOrderAsync(client, provider: "click");
        var amount = ClickOptions.FormatAmount(sum);

        var first = ClickRig.NewClickTransId();
        var firstPrepare = ClickRig.Id(await ClickRig.PrepareAsync(rig, first, orderId, amount), "merchant_prepare_id");
        var second = ClickRig.NewClickTransId();
        Assert.Equal(-8, ClickRig.Error(await ClickRig.PrepareAsync(rig, second, orderId, amount)));

        rig.Clock.Advance(TimeSpan.FromHours(2));          // the first payment is old now
        var secondPrepare = ClickRig.Id(await ClickRig.PrepareAsync(rig, second, orderId, amount), "merchant_prepare_id");
        Assert.NotEqual(firstPrepare, secondPrepare);
        // the replaced payment cannot be completed any more
        Assert.Equal(-9, ClickRig.Error(await ClickRig.CompleteAsync(rig, first, orderId, firstPrepare, amount)));
        Assert.Equal(0, ClickRig.Error(await ClickRig.CompleteAsync(rig, second, orderId, secondPrepare, amount)));
    }

    [Fact]
    public async Task An_order_with_a_payme_payment_on_its_way_is_not_prepared_by_Click_and_the_other_way_round()
    {
        var (client, _, _, _) = await _rig.NewUserAsync();
        var (orderId, sum, _) = await _rig.NewOrderAsync(client, provider: "click");
        var amount = ClickOptions.FormatAmount(sum);

        // Payme took the order
        var paymeId = PaymeRig.NewPaymeId();
        Assert.False((await _rig.CreateAsync(paymeId, orderId, sum * 100)).IsError);
        Assert.Equal(-8, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, amount)));

        // Click took another order: Payme cannot create a transaction for it
        var (orderB, sumB, _) = await _rig.NewOrderAsync(client, Plans.Gold, Plans.Month, provider: "click");
        var amountB = ClickOptions.FormatAmount(sumB);
        Assert.Equal(0, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderB, amountB)));
        var blocked = await _rig.CreateAsync(PaymeRig.NewPaymeId(), orderB, sumB * 100);
        Assert.True(blocked.IsError);
    }

    [Fact]
    public async Task A_higher_version_in_force_makes_a_lower_one_impossible()
    {
        var (_, userId, orderId, amount) = await ReadyAsync(Plans.Silver, Plans.Month);
        _rig.WithDb(db => { var u = db.Users.Find(userId)!; u.Plan = Plans.Gold; u.PlanUntil = DateTime.UtcNow.AddDays(20); db.SaveChanges(); return 0; });
        Assert.Equal(-7, ClickRig.Error(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, amount)));

        // ... and one that becomes impossible between Prepare and Complete is refused at Complete (Click returns the money), the order is freed
        var (_, userId2, order2, amount2) = await ReadyAsync(Plans.Silver, Plans.Month);
        var transId = ClickRig.NewClickTransId();
        var prepareId = ClickRig.Id(await ClickRig.PrepareAsync(_rig, transId, order2, amount2), "merchant_prepare_id");
        _rig.WithDb(db => { var u = db.Users.Find(userId2)!; u.Plan = Plans.Gold; u.PlanUntil = DateTime.UtcNow.AddDays(20); db.SaveChanges(); return 0; });
        Assert.Equal(-7, ClickRig.Error(await ClickRig.CompleteAsync(_rig, transId, order2, prepareId, amount2)));
        Assert.Equal("new", _rig.OrderStatus(order2));
        Assert.Equal(Plans.Gold, _rig.PlanOf(userId2).plan);
    }

    [Fact]
    public async Task The_admin_sees_the_click_payment_of_an_order()
    {
        var (learner, _, _, _) = await _rig.NewUserAsync();
        var (orderId, sum, _) = await _rig.NewOrderAsync(learner, provider: "click");
        var prepareId = ClickRig.Id(await ClickRig.PrepareAsync(_rig, ClickRig.NewClickTransId(), orderId, ClickOptions.FormatAmount(sum)), "merchant_prepare_id");

        var (admin, _, _, _) = await _rig.NewUserAsync(UserRole.Admin);
        var row = (await admin.GetFromJsonAsync<List<AdminPaymentDto>>("/api/admin/payments?take=500"))!.Single(r => r.OrderId == orderId);
        Assert.Equal(prepareId, row.ClickId);
        Assert.Equal(1, row.ClickState);
        Assert.Equal("waiting", row.Status);
    }
}

public class ClickUnitTests
{
    [Fact]
    public void The_signature_is_the_md5_of_the_fields_in_the_order_of_the_protocol()
    {
        // md5("1" + "2" + "key" + "3" + "4" + "5.00" + "1" + "t") in lower-case hex
        var opts = new ClickOptions { SecretKey = "key" };
        var expected = Convert.ToHexString(System.Security.Cryptography.MD5.HashData("12key345.001t"u8.ToArray())).ToLowerInvariant();
        Assert.Equal(expected, opts.Sign("1", "2", "3", "4", "5.00", "1", "t"));
        // Prepare has no prepare id
        var prepare = Convert.ToHexString(System.Security.Cryptography.MD5.HashData("12key35.000t"u8.ToArray())).ToLowerInvariant();
        Assert.Equal(prepare, opts.Sign("1", "2", "3", null, "5.00", "0", "t"));
    }

    [Theory]
    [InlineData("ABCDEF0123456789abcdef0123456789", "abcdef0123456789abcdef0123456789", true)]
    [InlineData("abcdef0123456789abcdef0123456788", "abcdef0123456789abcdef0123456789", false)]
    [InlineData("short", "abcdef0123456789abcdef0123456789", false)]
    [InlineData("", "abcdef0123456789abcdef0123456789", false)]
    public void Signatures_are_compared_without_regard_to_case_and_length(string given, string expected, bool same)
        => Assert.Equal(same, ClickOptions.SignMatches(given, expected));

    [Theory]
    [InlineData(50000, "50000.00")]
    [InlineData(1, "1.00")]
    [InlineData(1234567, "1234567.00")]
    public void The_amount_has_two_decimals(long sum, string text) => Assert.Equal(text, ClickOptions.FormatAmount(sum));

    [Fact]
    public void Click_is_on_only_with_the_service_id_and_the_secret_key_and_sells_only_with_the_merchant_id_too()
    {
        Assert.False(new ClickOptions().Enabled);
        Assert.False(new ClickOptions { ServiceId = "1" }.Enabled);
        Assert.True(new ClickOptions { ServiceId = "1", SecretKey = "k" }.Enabled);
        Assert.False(new ClickOptions { ServiceId = "1", SecretKey = "k" }.CanTakePayments);
        Assert.True(new ClickOptions { ServiceId = "1", SecretKey = "k", MerchantId = "2" }.CanTakePayments);
    }
}
