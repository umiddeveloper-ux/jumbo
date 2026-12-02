using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Entities;

namespace Jumbo.Tests;

// The lives of the free version: 3 lives, and when the lives and the JO are gone the game waits 24 hours (Jumbo.Shared.LifeLimits).
public class LivesRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    private static User Learner(int lives = LifeLimits.MaxLives, int lp = 0, DateTime? until = null) => new()
    {
        LifeCount = lives, LpPoints = lp, LifeExpirationDate = until ?? default, ShieldCount = 0, Plan = Plans.Bronze,
    };

    [Fact]
    public void The_numbers_are_three_lives_and_twenty_four_hours_everywhere()
    {
        Assert.Equal(3, LifeLimits.MaxLives);
        Assert.Equal(24, LifeLimits.BlockHours);
        Assert.Equal(LifeLimits.MaxLives, LivesRules.MaxLives);
        Assert.Equal(LifeLimits.BlockHours, LivesRules.BlockHours);
        Assert.Equal(LifeLimits.MaxLives, Jumbo.Api.Controllers.MarketController.MaxLives);      // the shop fills up to the same number
        Assert.Equal(LifeLimits.MaxLives, new User().LifeCount);                                  // a new learner starts with them
    }

    [Fact]
    public void Three_mistakes_without_JO_use_the_lives_and_start_the_block_of_24_hours()
    {
        var user = Learner(lp: 0);
        Assert.True(LivesRules.Mistake(user, livesOnly: false, Now));       // 2 left
        Assert.True(LivesRules.Mistake(user, livesOnly: false, Now));       // 1 left
        Assert.Equal(1, user.LifeCount);
        Assert.False(LivesRules.Mistake(user, livesOnly: false, Now));      // none, no JO: the block starts
        Assert.Equal(0, user.LifeCount);
        Assert.Equal(Now.AddHours(24), user.LifeExpirationDate);
    }

    [Fact]
    public void The_block_is_over_after_24_hours_and_not_before()
    {
        var user = Learner(lives: 0, lp: 0, until: Now.AddHours(24));
        Assert.False(LivesRules.Regen(user, Now.AddHours(23).AddMinutes(59)));
        Assert.Equal(0, user.LifeCount);

        Assert.True(LivesRules.Regen(user, Now.AddHours(24)));
        Assert.Equal(3, user.LifeCount);
        Assert.Equal(default, user.LifeExpirationDate);
    }

    [Fact]
    public void A_learner_who_had_five_lives_is_brought_down_to_three()
    {
        var user = Learner(lives: 5);
        Assert.True(LivesRules.Regen(user, Now));
        Assert.Equal(3, user.LifeCount);
        Assert.False(LivesRules.Regen(user, Now));                           // nothing more to change
    }

    [Fact]
    public void Four_lives_become_three_too_and_two_stay_two()
    {
        var four = Learner(lives: 4);
        LivesRules.Regen(four, Now);
        Assert.Equal(3, four.LifeCount);

        var two = Learner(lives: 2);
        Assert.False(LivesRules.Regen(two, Now));
        Assert.Equal(2, two.LifeCount);
    }

    [Fact]
    public void Silver_and_gold_have_the_lives_full_and_lose_none()
    {
        var gold = Learner(lives: 1);
        gold.Plan = Plans.Gold;
        gold.PlanUntil = Now.AddDays(30);
        Assert.True(LivesRules.Mistake(gold, livesOnly: false, Now));
        Assert.Equal(LifeLimits.MaxLives, gold.LifeCount);
    }

    [Fact]
    public void Without_lives_the_JO_are_spent_and_the_block_starts_only_when_both_are_gone()
    {
        var user = Learner(lives: 0, lp: 3, until: Now.AddHours(24));
        Assert.True(LivesRules.Mistake(user, livesOnly: false, Now));        // JO 3 -> 1
        Assert.Equal(1, user.LpPoints);
        Assert.False(LivesRules.Mistake(user, livesOnly: false, Now));       // JO 1 -> 0: both gone, the block of 24 hours starts again
        Assert.Equal(Now.AddHours(24), user.LifeExpirationDate);
    }
}
