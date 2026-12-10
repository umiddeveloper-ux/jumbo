namespace Jumbo.Shared.Entities;

/// <summary>
/// A promo code of a teacher: one code gives ONE pupil one month of Silver (a gift of the teacher, no payment). The teacher (or director) asks the
/// bot of Telegram for a code, tells it to the pupil, the pupil types it on the page of the versions. A code works once and for a limited time.
/// How many codes a teacher may make a month is decided by <see cref="PromoRules"/>.
/// </summary>
public class PromoCode
{
    public int PromoCodeId { get; set; }

    /// <summary>The text the pupil types, e.g. JUMBO-K7M2QX (capital letters and digits without the look-alikes 0/O and 1/I/L).</summary>
    public string Code { get; set; } = null!;

    /// <summary>The version the code gives: "silver".</summary>
    public string Plan { get; set; } = Plans.Silver;

    /// <summary>The length of what the code gives: "month".</summary>
    public string Period { get; set; } = Plans.Month;

    /// <summary>The teacher / director who made it. Null after that account was deleted (a code that was already used stays for the count).</summary>
    public int? CreatedById { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>The code cannot be used after this moment.</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>The pupil who used it; null while it is free. Null again after that account was deleted (see <see cref="RedeemedAt"/>).</summary>
    public int? RedeemedById { get; set; }

    public DateTime? RedeemedAt { get; set; }

    // What the pupil had before the code switched Silver on, and what the code made of it (to take it back if ever needed).
    public string? PlanBefore { get; set; }
    public DateTime? PlanUntilBefore { get; set; }
    public DateTime? PlanUntilAfter { get; set; }
}

/// <summary>The rules of the promo codes of teachers.</summary>
public static class PromoRules
{
    /// <summary>At most this many codes a calendar month, whatever the number of pupils.</summary>
    public const int MaxPerMonth = 30;

    /// <summary>A code that nobody used is dead after this many days.</summary>
    public const int ValidDays = 30;

    /// <summary>A code of a sales manager waits longer (it is sold or handed out first): this many days.</summary>
    public const int ManagerValidDays = 90;

    /// <summary>A sales manager asks for 1..this many codes at once.</summary>
    public const int ManagerMaxPerRequest = 20;

    /// <summary>A sales manager never holds more than this many codes that nobody used yet (so a code cannot be minted in bulk).</summary>
    public const int ManagerMaxFree = 200;

    /// <summary>How many codes a teacher may make in a month: as many as there are approved pupils in the teams, at most <see cref="MaxPerMonth"/>.</summary>
    public static int MonthlyQuota(int approvedPupils) => Math.Clamp(approvedPupils, 0, MaxPerMonth);
}
