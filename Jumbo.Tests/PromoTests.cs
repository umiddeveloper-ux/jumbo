using System.Net;
using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The promo codes of teachers: how many a teacher may make, what a pupil gets, and the cases where a code must not work.
public class PromoTests : IClassFixture<ApiFactory>, IDisposable
{
    private readonly ApiFactory _api;
    private readonly PaymeRig _rig;

    public PromoTests(ApiFactory api)
    {
        _api = api;
        _rig = new PaymeRig(api);
    }

    public void Dispose() => _rig.Dispose();

    private sealed record ErrorBody(string? Error);

    // ---- helpers ------------------------------------------------------------------------------------------------------------------------

    private async Task<T> InServiceAsync<T>(Func<PromoCodeService, AppDbContext, Task<T>> run)
    {
        using var scope = _rig.Factory.Services.CreateScope();
        return await run(scope.ServiceProvider.GetRequiredService<PromoCodeService>(), scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>A teacher with a team of the given number of approved pupils (and one more pupil who waits for the approval).</summary>
    private async Task<int> TeacherWithPupilsAsync(int approvedPupils, UserRole role = UserRole.Teacher)
    {
        var (_, teacherId, _, _) = await _api.NewUserAsync(role);
        var pupils = new List<int>();
        for (var i = 0; i < approvedPupils + 1; i++) pupils.Add((await _api.NewUserAsync()).userId);

        _rig.WithDb(db =>
        {
            var school = new School { Region = "samarkand", Name = "School " + Guid.NewGuid().ToString("N")[..8] };
            db.Schools.Add(school);
            db.SaveChanges();
            var team = new SchoolClass { SchoolId = school.SchoolId, TeacherId = teacherId, Name = "Team " + Guid.NewGuid().ToString("N")[..8] };
            db.SchoolClasses.Add(team);
            db.SaveChanges();
            db.Users.Where(u => u.UserId == teacherId).ExecuteUpdate(s => s.SetProperty(u => u.SchoolId, school.SchoolId));
            for (var i = 0; i < pupils.Count; i++)
            {
                var id = pupils[i];
                var approved = i < approvedPupils;          // the last one is not approved
                db.Users.Where(u => u.UserId == id).ExecuteUpdate(s => s
                    .SetProperty(u => u.ClassId, team.ClassId).SetProperty(u => u.ClassApproved, approved).SetProperty(u => u.SchoolId, school.SchoolId));
            }
            return 0;
        });
        return teacherId;
    }

    private async Task<string> NewCodeAsync()
    {
        var teacher = await TeacherWithPupilsAsync(1);
        var issued = await InServiceAsync((s, _) => s.IssueAsync(teacher));
        Assert.Equal(PromoIssueStatus.Ok, issued.Status);
        return issued.Code!.Code;
    }

    private Task<PromoRedeemResult> RedeemAsync(int userId, string? code) => InServiceAsync((s, _) => s.RedeemAsync(userId, code));

    // ---- making codes -------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_monthly_count_is_the_number_of_pupils_at_most_thirty()
    {
        Assert.Equal(0, PromoRules.MonthlyQuota(0));
        Assert.Equal(7, PromoRules.MonthlyQuota(7));
        Assert.Equal(30, PromoRules.MonthlyQuota(30));
        Assert.Equal(30, PromoRules.MonthlyQuota(250));
    }

    [Fact]
    public void The_month_is_the_month_of_Uzbekistan()
    {
        // 2026-12-31 20:00 UTC is already January 1st in Tashkent (UTC+5)
        Assert.Equal(new DateTime(2026, 12, 31, 19, 0, 0, DateTimeKind.Utc), PromoCodeService.MonthStartUtc(new DateTime(2026, 12, 31, 20, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 12, 31, 19, 0, 0, DateTimeKind.Utc), PromoCodeService.MonthStartUtc(new DateTime(2026, 12, 31, 19, 30, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 11, 30, 19, 0, 0, DateTimeKind.Utc), PromoCodeService.MonthStartUtc(new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task A_teacher_without_approved_pupils_gets_no_code()
    {
        var teacher = await TeacherWithPupilsAsync(0);
        var result = await InServiceAsync((s, _) => s.IssueAsync(teacher));
        Assert.Equal(PromoIssueStatus.NoPupils, result.Status);
        Assert.Null(result.Code);
    }

    [Fact]
    public async Task A_teacher_gets_as_many_codes_as_approved_pupils_and_not_one_more()
    {
        var teacher = await TeacherWithPupilsAsync(2);          // a third pupil waits for approval and does not count
        var codes = new HashSet<string>();
        for (var i = 0; i < 2; i++)
        {
            var ok = await InServiceAsync((s, _) => s.IssueAsync(teacher));
            Assert.Equal(PromoIssueStatus.Ok, ok.Status);
            Assert.Matches("^JUMBO-[A-Z2-9]{6}$", ok.Code!.Code);
            Assert.Equal(Plans.Silver, ok.Code.Plan);
            Assert.Equal(Plans.Month, ok.Code.Period);
            codes.Add(ok.Code.Code);
        }
        Assert.Equal(2, codes.Count);

        var third = await InServiceAsync((s, _) => s.IssueAsync(teacher));
        Assert.Equal(PromoIssueStatus.LimitReached, third.Status);
        Assert.Equal(0, third.Quota.Remaining);
    }

    [Fact]
    public async Task A_director_counts_the_pupils_of_the_whole_school_class_list_the_same_way()
    {
        var director = await TeacherWithPupilsAsync(1, UserRole.Director);
        var result = await InServiceAsync((s, _) => s.IssueAsync(director));
        Assert.Equal(PromoIssueStatus.Ok, result.Status);
    }

    [Fact]
    public async Task The_count_starts_again_in_the_next_month()
    {
        var teacher = await TeacherWithPupilsAsync(1);
        Assert.Equal(PromoIssueStatus.Ok, (await InServiceAsync((s, _) => s.IssueAsync(teacher))).Status);
        Assert.Equal(PromoIssueStatus.LimitReached, (await InServiceAsync((s, _) => s.IssueAsync(teacher))).Status);

        // the code was made in the previous month: it does not count any more
        _rig.WithDb(db => db.PromoCodes.Where(c => c.CreatedById == teacher).ExecuteUpdate(s => s.SetProperty(c => c.CreatedAt, DateTime.UtcNow.AddDays(-40))));
        Assert.Equal(PromoIssueStatus.Ok, (await InServiceAsync((s, _) => s.IssueAsync(teacher))).Status);
    }

    [Fact]
    public async Task Two_taps_at_the_same_moment_do_not_pass_the_count()
    {
        var teacher = await TeacherWithPupilsAsync(1);
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => InServiceAsync((s, _) => s.IssueAsync(teacher))));
        Assert.Equal(1, results.Count(r => r.Status == PromoIssueStatus.Ok));
        Assert.Equal(1, _rig.WithDb(db => db.PromoCodes.Count(c => c.CreatedById == teacher)));
    }

    // ---- using a code -------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("jumbo-abc234", "JUMBO-ABC234")]
    [InlineData("  Jumbo ABC 234 ", "JUMBO-ABC234")]
    [InlineData("ABC234", "JUMBO-ABC234")]
    [InlineData("JUMBO-ABC23", null)]          // too short
    [InlineData("JUMBO-ABC230", null)]         // 0 is not in the alphabet
    [InlineData("", null)]
    [InlineData(null, null)]
    public void What_the_pupil_types_is_turned_into_the_code(string? typed, string? expected)
        => Assert.Equal(expected, PromoCodeService.Normalize(typed));

    [Fact]
    public async Task A_code_gives_a_month_of_silver_once()
    {
        var code = await NewCodeAsync();
        var (_, pupil, _, _) = await _api.NewUserAsync();

        var before = DateTime.UtcNow;
        var result = await RedeemAsync(pupil, code.ToLowerInvariant());
        Assert.Equal(PromoRedeemStatus.Ok, result.Status);
        Assert.Equal(Plans.Silver, result.Plan);
        Assert.InRange(result.PlanUntil!.Value, before.AddDays(27), DateTime.UtcNow.AddDays(32));

        var user = _rig.WithDb(db => db.Users.AsNoTracking().Single(u => u.UserId == pupil));
        Assert.Equal(Plans.Silver, user.Plan);
        Assert.True(Math.Abs((result.PlanUntil!.Value - user.PlanUntil!.Value).TotalMilliseconds) < 1);          // the database keeps microseconds
        var row = _rig.WithDb(db => db.PromoCodes.AsNoTracking().Single(c => c.Code == code));
        Assert.Equal(pupil, row.RedeemedById);
        Assert.NotNull(row.RedeemedAt);

        // the same code for another pupil
        var (_, other, _, _) = await _api.NewUserAsync();
        Assert.Equal(PromoRedeemStatus.Used, (await RedeemAsync(other, code)).Status);
        Assert.Equal(Plans.Bronze, _rig.WithDb(db => Plans.Effective(db.Users.Single(u => u.UserId == other).Plan, db.Users.Single(u => u.UserId == other).PlanUntil, DateTime.UtcNow)));
    }

    [Fact]
    public async Task A_second_code_adds_a_month_to_the_silver_that_is_in_force()
    {
        var (_, pupil, _, _) = await _api.NewUserAsync();
        var first = await RedeemAsync(pupil, await NewCodeAsync());
        var second = await RedeemAsync(pupil, await NewCodeAsync());
        Assert.Equal(PromoRedeemStatus.Ok, second.Status);
        Assert.InRange((second.PlanUntil!.Value - first.PlanUntil!.Value).TotalDays, 27, 32);
    }

    [Fact]
    public async Task Gold_in_force_refuses_the_code_and_the_code_stays_free()
    {
        var code = await NewCodeAsync();
        var (_, golden, _, _) = await _api.NewUserAsync();
        _rig.WithDb(db => db.Users.Where(u => u.UserId == golden).ExecuteUpdate(s => s
            .SetProperty(u => u.Plan, Plans.Gold).SetProperty(u => u.PlanUntil, DateTime.UtcNow.AddDays(10))));

        Assert.Equal(PromoRedeemStatus.HigherActive, (await RedeemAsync(golden, code)).Status);
        Assert.Null(_rig.WithDb(db => db.PromoCodes.AsNoTracking().Single(c => c.Code == code).RedeemedAt));

        // a friend can still use it
        var (_, friend, _, _) = await _api.NewUserAsync();
        Assert.Equal(PromoRedeemStatus.Ok, (await RedeemAsync(friend, code)).Status);
    }

    [Fact]
    public async Task An_expired_code_does_not_work()
    {
        var code = await NewCodeAsync();
        _rig.WithDb(db => db.PromoCodes.Where(c => c.Code == code).ExecuteUpdate(s => s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddMinutes(-1))));
        var (_, pupil, _, _) = await _api.NewUserAsync();
        Assert.Equal(PromoRedeemStatus.Expired, (await RedeemAsync(pupil, code)).Status);
    }

    [Fact]
    public async Task A_teacher_cannot_use_a_code()
    {
        var code = await NewCodeAsync();
        var (_, teacher, _, _) = await _api.NewUserAsync(UserRole.Teacher);
        Assert.Equal(PromoRedeemStatus.NotLearner, (await RedeemAsync(teacher, code)).Status);
        Assert.Null(_rig.WithDb(db => db.PromoCodes.AsNoTracking().Single(c => c.Code == code).RedeemedAt));
    }

    [Fact]
    public async Task Two_pupils_with_the_same_code_at_the_same_moment_one_wins()
    {
        var code = await NewCodeAsync();
        var pupils = new List<int>();
        for (var i = 0; i < 5; i++) pupils.Add((await _api.NewUserAsync()).userId);

        var results = await Task.WhenAll(pupils.Select(p => RedeemAsync(p, code)));
        Assert.Equal(1, results.Count(r => r.Status == PromoRedeemStatus.Ok));
        Assert.Equal(4, results.Count(r => r.Status == PromoRedeemStatus.Used));
        Assert.Equal(1, _rig.WithDb(db => db.Users.Count(u => pupils.Contains(u.UserId) && u.Plan == Plans.Silver)));
    }

    [Fact]
    public async Task Wrong_codes_lock_the_pupil_for_a_while()
    {
        var (_, pupil, _, _) = await _api.NewUserAsync();
        var statuses = new List<PromoRedeemStatus>();
        for (var i = 0; i < LoginThrottle.MaxFailures + 1; i++) statuses.Add((await RedeemAsync(pupil, "JUMBO-ZZZZZZ")).Status);

        Assert.All(statuses.Take(LoginThrottle.MaxFailures - 1), s => Assert.Equal(PromoRedeemStatus.Invalid, s));
        Assert.Equal(PromoRedeemStatus.Blocked, statuses[LoginThrottle.MaxFailures - 1]);
        // even a right code waits while the lock lasts
        Assert.Equal(PromoRedeemStatus.Blocked, (await RedeemAsync(pupil, await NewCodeAsync())).Status);
    }

    // ---- the page of the site calls this ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_site_can_use_a_code_through_the_api_and_gets_the_errors_by_their_names()
    {
        var code = await NewCodeAsync();
        var (client, _, _, _) = await _api.NewUserAsync();

        var wrong = await client.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = "JUMBO-QQQQQQ" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("INVALID", (await wrong.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        var ok = await client.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code });
        ok.EnsureSuccessStatusCode();
        var body = (await ok.Content.ReadFromJsonAsync<RedeemPromoResponse>())!;
        Assert.Equal(Plans.Silver, body.Plan);

        var again = await client.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code });
        Assert.Equal("USED", (await again.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        var anonymous = await _api.CreateClient().PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
