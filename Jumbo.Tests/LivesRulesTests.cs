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
    public void A_mistake_never_takes_JO_points_whatever_the_lives()
    {
        var user = Learner(lives: 3, lp: 40);
        for (var i = 0; i < 3; i++) LivesRules.Mistake(user, livesOnly: false, Now);
        Assert.Equal(0, user.LifeCount);
        Assert.Equal(40, user.LpPoints);                                      // the JO are untouched
        Assert.Equal(Now.AddHours(24), user.LifeExpirationDate);             // and the learner waits: JO are not a second chance
        Assert.False(LivesRules.CanPlay(user, livesOnly: false));
        Assert.False(LivesRules.CanPlay(user, livesOnly: true));
    }

    [Fact]
    public void Without_lives_a_mistake_changes_nothing_and_a_shield_is_not_wasted()
    {
        var user = Learner(lives: 0, lp: 40, until: Now.AddHours(10));
        user.ShieldCount = 2;
        Assert.False(LivesRules.Mistake(user, livesOnly: false, Now));
        Assert.Equal(2, user.ShieldCount);
        Assert.Equal(40, user.LpPoints);
        Assert.Equal(Now.AddHours(10), user.LifeExpirationDate);              // the running block is not restarted
    }

    [Fact]
    public void A_shield_takes_a_mistake_while_there_are_lives()
    {
        var user = Learner(lives: 3);
        user.ShieldCount = 1;
        Assert.True(LivesRules.Mistake(user, livesOnly: false, Now));
        Assert.Equal(3, user.LifeCount);
        Assert.Equal(0, user.ShieldCount);
    }

    [Fact]
    public void A_learner_who_has_no_lives_and_no_timer_gets_the_block_of_24_hours_even_with_JO()
    {
        var user = Learner(lives: 0, lp: 500);                                // the state of the old rule: lives gone, JO being spent
        Assert.True(LivesRules.Regen(user, Now));
        Assert.Equal(Now.AddHours(24), user.LifeExpirationDate);
        Assert.Equal(500, user.LpPoints);
    }
}
