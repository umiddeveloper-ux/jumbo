using System.Security.Cryptography;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Jumbo.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

public enum PromoIssueStatus { Ok, NoPupils, LimitReached }

public enum PromoRedeemStatus { Ok, Invalid, Used, Expired, HigherActive, NotLearner, Blocked }

/// <summary>How many codes a teacher may still make this month.</summary>
public record PromoQuota(int Total, int Used, int ApprovedPupils)
{
    public int Remaining => Math.Max(0, Total - Used);
}

public record PromoIssueResult(PromoIssueStatus Status, PromoCode? Code, PromoQuota Quota);

public record PromoRedeemResult(PromoRedeemStatus Status, string? Plan = null, DateTime? PlanUntil = null, int BlockedMinutes = 0);

/// <summary>
/// Promo codes of teachers (see <see cref="PromoCode"/>): a teacher or director makes a code in the bot of Telegram, a pupil types it on the page of
/// the versions and gets a month of Silver. The count of codes a teacher may make is checked here, under a lock of that teacher, so that two taps
/// at the same moment cannot go over it; a code is used under a lock of the code row and of the learner (the same learner lock as the payments),
/// so one code never serves two pupils and a code never lowers a higher version that is in force.
/// </summary>
public class PromoCodeService(AppDbContext db, TimeProvider time, LoginThrottle throttle)
{
    // capital letters and digits without the look-alikes (no 0 O 1 I L): the code is read from a phone and typed by a child
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const string Prefix = "JUMBO-";
    private const int RandomLength = 6;

    /// <summary>The first moment of the current calendar month in the time of Uzbekistan (UTC+5), as UTC.</summary>
    public static DateTime MonthStartUtc(DateTime nowUtc)
    {
        var local = nowUtc.AddHours(5);
        return DateTime.SpecifyKind(new DateTime(local.Year, local.Month, 1).AddHours(-5), DateTimeKind.Utc);
    }

    private IQueryable<int> ClassIdsOf(User teacher) =>
        teacher.Role == UserRole.Director
            ? db.SchoolClasses.Where(c => c.SchoolId == teacher.SchoolId && !c.IsArchived).Select(c => c.ClassId)
            : db.SchoolClasses.Where(c => c.TeacherId == teacher.UserId && !c.IsArchived).Select(c => c.ClassId);

    public async Task<PromoQuota> QuotaAsync(User teacher)
    {
        var pupils = await db.Users.AsNoTracking().CountAsync(u =>
            u.Role == UserRole.Learner && u.ClassApproved && u.ClassId != null && ClassIdsOf(teacher).Contains(u.ClassId.Value));
        var since = MonthStartUtc(time.GetUtcNow().UtcDateTime);
        var used = await db.PromoCodes.AsNoTracking().CountAsync(c => c.CreatedById == teacher.UserId && c.CreatedAt >= since);
        return new PromoQuota(PromoRules.MonthlyQuota(pupils), used, pupils);
    }

    /// <summary>Makes a new code for a teacher / director, if the monthly count allows it.</summary>
    public async Task<PromoIssueResult> IssueAsync(int teacherId)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        // one teacher at a time: two taps together must not both pass the count
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({(4L << 40) | (uint)teacherId})");

        var teacher = await db.Users.AsNoTracking().SingleAsync(u => u.UserId == teacherId);
        var quota = await QuotaAsync(teacher);
        if (quota.ApprovedPupils == 0) return new PromoIssueResult(PromoIssueStatus.NoPupils, null, quota);
        if (quota.Remaining == 0) return new PromoIssueResult(PromoIssueStatus.LimitReached, null, quota);

        var now = time.GetUtcNow().UtcDateTime;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var code = Prefix + NewRandom();
            if (await db.PromoCodes.AnyAsync(c => c.Code == code)) continue;
            var row = new PromoCode
            {
                Code = code, Plan = Plans.Silver, Period = Plans.Month, CreatedById = teacherId,
                CreatedAt = now, ExpiresAt = now.AddDays(PromoRules.ValidDays)
            };
            db.PromoCodes.Add(row);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return new PromoIssueResult(PromoIssueStatus.Ok, row, quota with { Used = quota.Used + 1 });
        }
        throw new InvalidOperationException("No free promo code found after 8 tries.");
    }

    private static string NewRandom()
    {
        Span<char> chars = stackalloc char[RandomLength];
        for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    /// <summary>The text a pupil typed turned into the stored form (JUMBO-XXXXXX), or null when it cannot be a code.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var letters = new string(input.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
        if (letters.StartsWith("JUMBO", StringComparison.Ordinal)) letters = letters[5..];
        return letters.Length == RandomLength && letters.All(Alphabet.Contains) ? Prefix + letters : null;
    }

    /// <summary>A pupil uses a code: a month of Silver (added to Silver that is already in force; refused while Gold is in force).</summary>
    public async Task<PromoRedeemResult> RedeemAsync(int userId, string? input)
    {
        var key = "promo:" + userId;       // wrong codes are counted per learner: nobody guesses a code by trying
        if (throttle.Blocked(key) is { } left) return new PromoRedeemResult(PromoRedeemStatus.Blocked, BlockedMinutes: LoginThrottle.Minutes(left));

        PromoRedeemResult Failed(PromoRedeemStatus status)
        {
            var locked = throttle.Fail(key);
            return locked is { } l ? new PromoRedeemResult(PromoRedeemStatus.Blocked, BlockedMinutes: LoginThrottle.Minutes(l)) : new PromoRedeemResult(status);
        }

        var code = Normalize(input);
        if (code is null) return Failed(PromoRedeemStatus.Invalid);

        await using var tx = await db.Database.BeginTransactionAsync();
        // the lock of the learner is the one the payments take (PaymentOrderActions): a code and a payment never change the version together
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({-(long)userId})");
        var user = await db.Users.SingleOrDefaultAsync(u => u.UserId == userId);
        if (user is null || user.Role != UserRole.Learner) return new PromoRedeemResult(PromoRedeemStatus.NotLearner);

        // the row of the code is locked until the end: two pupils with the same code cannot both get it
        var row = await db.PromoCodes.FromSqlInterpolated($"SELECT * FROM promo_codes WHERE code = {code} FOR UPDATE").SingleOrDefaultAsync();
        if (row is null) return Failed(PromoRedeemStatus.Invalid);
        if (row.RedeemedAt is not null) return Failed(PromoRedeemStatus.Used);

        var now = time.GetUtcNow().UtcDateTime;
        if (row.ExpiresAt <= now) return Failed(PromoRedeemStatus.Expired);

        var inForce = Plans.Effective(user.Plan, user.PlanUntil, now);
        if (Plans.Rank(inForce) > Plans.Rank(row.Plan)) return new PromoRedeemResult(PromoRedeemStatus.HigherActive);

        var from = Plans.PeriodStart(inForce, row.Plan, user.PlanUntil, now);
        var until = DateTime.SpecifyKind(Plans.AddPeriod(from, row.Period), DateTimeKind.Utc);

        row.PlanBefore = user.Plan;
        row.PlanUntilBefore = user.PlanUntil;
        row.PlanUntilAfter = until;
        row.RedeemedById = userId;
        row.RedeemedAt = now;
        user.Plan = row.Plan;
        user.PlanUntil = until;
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        throttle.Success(key);
        return new PromoRedeemResult(PromoRedeemStatus.Ok, row.Plan, until);
    }
}
