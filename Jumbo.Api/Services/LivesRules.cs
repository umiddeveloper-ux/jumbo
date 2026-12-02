using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;

namespace Jumbo.Api.Services;

/// <summary>
/// The rules of lives and LP, in one place and on the server: the apps and the site used to count them themselves and send the result
/// (so anybody could write any number). Pure functions over a <see cref="User"/>; <see cref="LivesService"/> saves what they change.
/// </summary>
public static class LivesRules
{
    public const int MaxLives = Jumbo.Shared.LifeLimits.MaxLives;

    /// <summary>When the lives are gone and the LP too (or only the lives, in a check), they come back after this many hours.</summary>
    public const int BlockHours = Jumbo.Shared.LifeLimits.BlockHours;

    /// <summary>The LP for a won game, by the game: the shared table (Jumbo.Shared.GameRewards), the same numbers the website and the app show.</summary>
    public static IReadOnlyDictionary<string, int> GameRewards => Jumbo.Shared.GameRewards.ByGameType;

    public static bool Unlimited(User user, DateTime now) => Plans.NoLimits(Plans.Effective(user.Plan, user.PlanUntil, now));

    /// <summary>Brings the lives up to date: a paid version has them full; the block that is over gives them back. Returns true when something changed.</summary>
    public static bool Regen(User user, DateTime now)
    {
        if (Unlimited(user, now))
        {
            if (user.LifeCount == MaxLives && user.LifeExpirationDate == default) return false;
            user.LifeCount = MaxLives;
            user.LifeExpirationDate = default;
            return true;
        }

        // the limit was lowered (5 → 3): a learner who has more lives than the limit is brought down to it
        var clamped = user.LifeCount > MaxLives;
        if (clamped) user.LifeCount = MaxLives;

        // no lives and no timer (old data): the block starts now, otherwise the lives would never come back
        if (user.LifeCount <= 0 && user.LifeExpirationDate == default)
        {
            user.LifeExpirationDate = now.AddHours(BlockHours);
            return true;
        }

        if (user.LifeCount < MaxLives && user.LifeExpirationDate != default && now >= user.LifeExpirationDate)
        {
            user.LifeCount = MaxLives;               // the block is over: the lives are full again (the LP stay as they are)
            user.LifeExpirationDate = default;
            return true;
        }
        return clamped;
    }

    /// <summary>
    /// A wrong answer. A shield takes it; otherwise a life goes, and when the last one is gone the block starts (LifeLimits.BlockHours hours; silver and gold
    /// are never blocked). The JO points are NOT touched by a mistake: they are earned for won games and spent in the market only. Returns whether the
    /// learner can go on.
    /// </summary>
    public static bool Mistake(User user, bool livesOnly, DateTime now)
    {
        if (Unlimited(user, now)) { Regen(user, now); return true; }

        Regen(user, now);
        if (user.LifeCount <= 0) return false;                  // blocked already: nothing more to take (a shield is not used up for nothing)

        if (user.ShieldCount > 0)
        {
            user.ShieldCount--;
            return true;
        }

        user.LifeCount--;
        if (user.LifeCount <= 0) user.LifeExpirationDate = now.AddHours(BlockHours);      // the last life is gone: the block starts now
        return user.LifeCount > 0;
    }

    /// <summary>A learner can play while there is a life (the JO points are not a second chance any more). livesOnly is kept for the callers that still send it.</summary>
    public static bool CanPlay(User user, bool livesOnly) => user.LifeCount > 0;

    public static LivesStateDto State(User user, DateTime now, bool canPlay, int lpAwarded = 0) => new()
    {
        Lives = user.LifeCount,
        LpPoints = user.LpPoints,
        LifeRegenAt = user.LifeExpirationDate == default ? null : DateTime.SpecifyKind(user.LifeExpirationDate, DateTimeKind.Utc),
        ShieldCount = user.ShieldCount,
        Unlimited = Unlimited(user, now),
        CanPlay = canPlay,
        LpAwarded = lpAwarded
    };
}
