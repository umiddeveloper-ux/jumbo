using Jumbo.Shared;
using Jumbo.Shared.Entities;

namespace Jumbo.Api.Services;

/// <summary>
/// What a paid order does to the learner, shared by every payment provider (Payme, Click): switching the version on and, for a refund, taking
/// the period back. The callers hold the locks of the order and of the learner and save the changes.
/// </summary>
public static class PaymentOrderActions
{
    /// <summary>
    /// Switches the version of the order on for the learner (the same rules as buying from the balance). False when a higher version is in force:
    /// nothing is changed then.
    /// </summary>
    public static bool TryActivate(User user, PaymentOrder order, DateTime now)
    {
        var inForce = Plans.Effective(user.Plan, user.PlanUntil, now);
        if (Plans.Rank(inForce) > Plans.Rank(order.Plan)) return false;
        var from = Plans.PeriodStart(inForce, order.Plan, user.PlanUntil, now);
        var until = DateTime.SpecifyKind(Plans.AddPeriod(from, order.Period), DateTimeKind.Utc);

        order.PlanBefore = user.Plan;
        order.PlanUntilBefore = user.PlanUntil;
        order.PlanUntilAfter = until;
        order.PaidAt = now;
        order.Status = PaymentOrderStatus.Paid;
        user.Plan = order.Plan;
        user.PlanUntil = until;
        return true;
    }

    /// <summary>
    /// Takes back what the payment gave. When the version still ends where the payment made it end, the learner gets exactly what he had before;
    /// when it was lengthened afterwards, one period is taken off the end.
    /// </summary>
    public static void RevokePeriod(User user, PaymentOrder order, DateTime now)
    {
        if (user.PlanUntil is not { } until) return;
        if (order.PlanUntilAfter is { } after && until == after)
        {
            user.Plan = order.PlanBefore ?? Plans.Bronze;
            user.PlanUntil = order.PlanUntilBefore;
            return;
        }
        var back = Plans.SubtractPeriod(until, order.Period);
        user.PlanUntil = back;
        if (back <= now) user.Plan = Plans.Bronze;
    }

    /// <summary>The name of the sale (on the receipt and in the cabinets of the providers; Uzbek: the buyer and the tax office read it here).</summary>
    public static string ItemTitle(string plan, string period) =>
        $"Jumbo {(plan == Plans.Gold ? "Gold" : "Silver")} — {(period == Plans.Year ? "1 yillik" : "1 oylik")} obuna";
}
