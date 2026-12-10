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

// The role "sales manager": the Admin registers one, the manager makes promo codes for Silver / Gold (month / year), a pupil uses them.
public class SalesManagerTests : IClassFixture<ApiFactory>, IDisposable
{
    private readonly ApiFactory _api;
    private readonly PaymeRig _rig;

    public SalesManagerTests(ApiFactory api)
    {
        _api = api;
        _rig = new PaymeRig(api);
    }

    public void Dispose() => _rig.Dispose();

    private sealed record ErrorBody(string? Error);

    private static CreateSalesManagerRequest NewManager(string? login = null, string password = "manager-pass-1") => new()
    {
        FirstName = "Ali", LastName = "Sales", Username = login ?? "m" + Guid.NewGuid().ToString("N")[..12], Password = password, Phone = "+998 90 123 45 67"
    };

    /// <summary>The Admin registers a manager through the API; returns the client that speaks as the manager (after a real login).</summary>
    private async Task<(HttpClient client, int userId, string login)> ManagerAsync()
    {
        var (admin, _, _, _) = await _api.NewUserAsync(UserRole.Admin);
        var request = NewManager();
        var created = await admin.PostAsJsonAsync("/api/admin/sales-managers", request);
        created.EnsureSuccessStatusCode();
        var dto = (await created.Content.ReadFromJsonAsync<SalesManagerDto>())!;

        var login = await _api.CreateClient().PostAsJsonAsync("/api/users/login", new LoginRequest { Username = request.Username, Password = request.Password });
        login.EnsureSuccessStatusCode();
        var session = (await login.Content.ReadFromJsonAsync<RegisterUserResponse>())!;
        var client = _api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Access-Token", session.AccessToken);
        return (client, dto.UserId, request.Username);
    }

    private Task<HttpResponseMessage> MakeAsync(HttpClient client, string plan, string period, int count) =>
        client.PostAsJsonAsync("/api/promo/manager", new CreateManagerPromoRequest { Plan = plan, Period = period, Count = count });

    // ---- the Admin registers a manager --------------------------------------------------------------------------------------------------

    [Fact]
    public async Task The_admin_registers_a_manager_who_can_sign_in_and_has_the_sales_role()
    {
        var (client, userId, _) = await ManagerAsync();
        Assert.Equal(UserRole.SalesManager, _rig.WithDb(db => db.Users.Single(u => u.UserId == userId).Role));
        Assert.Equal("+998 90 123 45 67", _rig.WithDb(db => db.Users.Single(u => u.UserId == userId).Phone));

        // the password is stored hashed, never as typed
        Assert.NotEqual("manager-pass-1", _rig.WithDb(db => db.Users.Single(u => u.UserId == userId).PasswordHash));

        // the manager reaches their own page
        (await client.GetAsync("/api/promo/manager")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task The_list_of_managers_is_for_the_admin_and_shows_the_new_one()
    {
        var (admin, _, _, _) = await _api.NewUserAsync(UserRole.Admin);
        var request = NewManager();
        (await admin.PostAsJsonAsync("/api/admin/sales-managers", request)).EnsureSuccessStatusCode();

        var list = (await admin.GetFromJsonAsync<List<SalesManagerDto>>("/api/admin/sales-managers"))!;
        Assert.Contains(list, m => m.Username == request.Username && m.CodesMade == 0);

        var (learner, _, _, _) = await _api.NewUserAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await learner.GetAsync("/api/admin/sales-managers")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await learner.PostAsJsonAsync("/api/admin/sales-managers", NewManager())).StatusCode);
        var (teacher, _, _, _) = await _api.NewUserAsync(UserRole.Teacher);
        Assert.Equal(HttpStatusCode.Forbidden, (await teacher.PostAsJsonAsync("/api/admin/sales-managers", NewManager())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync("/api/admin/sales-managers")).StatusCode);
    }

    [Fact]
    public async Task A_login_is_unique_whatever_its_case_and_bad_data_is_refused()
    {
        var (admin, _, _, _) = await _api.NewUserAsync(UserRole.Admin);
        var request = NewManager();
        (await admin.PostAsJsonAsync("/api/admin/sales-managers", request)).EnsureSuccessStatusCode();

        request.Username = request.Username.ToUpperInvariant();
        var taken = await admin.PostAsJsonAsync("/api/admin/sales-managers", request);
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("LOGIN_TAKEN", (await taken.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        // a login of a learner is taken too
        var (_, _, learnerLogin, _) = await _api.NewUserAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/admin/sales-managers", NewManager(learnerLogin))).StatusCode);

        var shortPassword = await admin.PostAsJsonAsync("/api/admin/sales-managers", NewManager(password: "12345"));
        Assert.Equal(HttpStatusCode.BadRequest, shortPassword.StatusCode);
        Assert.Equal("PASSWORD_SHORT", (await shortPassword.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        var noName = NewManager();
        noName.FirstName = "  ";
        Assert.Equal("NAME_REQUIRED", (await (await admin.PostAsJsonAsync("/api/admin/sales-managers", noName)).Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        var spaced = NewManager("two words");
        Assert.Equal("LOGIN_REQUIRED", (await (await admin.PostAsJsonAsync("/api/admin/sales-managers", spaced)).Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    // ---- the manager makes codes ---------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_manager_makes_codes_of_every_plan_and_period_and_sees_them_in_the_list()
    {
        var (client, managerId, _) = await ManagerAsync();
        foreach (var (plan, period) in new[] { (Plans.Silver, Plans.Month), (Plans.Silver, Plans.Year), (Plans.Gold, Plans.Month), (Plans.Gold, Plans.Year) })
        {
            var made = await MakeAsync(client, plan, period, 2);
            made.EnsureSuccessStatusCode();
            var codes = (await made.Content.ReadFromJsonAsync<List<ManagerPromoDto>>())!;
            Assert.Equal(2, codes.Count);
            Assert.All(codes, c => { Assert.Equal(plan, c.Plan); Assert.Equal(period, c.Period); Assert.Equal("free", c.Status); Assert.StartsWith("JUMBO-", c.Code); });
        }

        var list = (await client.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!;
        Assert.Equal(8, list.Count);
        Assert.Equal(8, list.Select(c => c.Code).Distinct().Count());
        // a manager code waits 90 days, a teacher's 30
        Assert.All(list, c => Assert.InRange((c.ExpiresAt - c.CreatedAt).TotalDays, 89.9, 90.1));
        Assert.Equal(8, _rig.WithDb(db => db.PromoCodes.Count(c => c.CreatedById == managerId)));
    }

    [Fact]
    public async Task Bad_plan_period_or_count_and_too_many_free_codes_are_refused()
    {
        var (client, _, _) = await ManagerAsync();

        async Task<string?> ErrorOf(string plan, string period, int count)
        {
            var r = await MakeAsync(client, plan, period, count);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            return (await r.Content.ReadFromJsonAsync<ErrorBody>())!.Error;
        }

        Assert.Equal("BAD_PLAN", await ErrorOf(Plans.Bronze, Plans.Month, 1));
        Assert.Equal("BAD_PLAN", await ErrorOf("platinum", Plans.Month, 1));
        Assert.Equal("BAD_PERIOD", await ErrorOf(Plans.Gold, "week", 1));
        Assert.Equal("BAD_COUNT", await ErrorOf(Plans.Gold, Plans.Month, 0));
        Assert.Equal("BAD_COUNT", await ErrorOf(Plans.Gold, Plans.Month, PromoRules.ManagerMaxPerRequest + 1));

        // up to the limit of free codes, then no more
        for (var i = 0; i < PromoRules.ManagerMaxFree / PromoRules.ManagerMaxPerRequest; i++)
            (await MakeAsync(client, Plans.Silver, Plans.Month, PromoRules.ManagerMaxPerRequest)).EnsureSuccessStatusCode();
        Assert.Equal("TOO_MANY_FREE", await ErrorOf(Plans.Silver, Plans.Month, 1));
        Assert.Equal(PromoRules.ManagerMaxFree, (await client.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!.Count);
    }

    [Fact]
    public async Task Only_a_manager_or_the_admin_makes_codes_and_a_manager_sees_only_their_own()
    {
        var (learner, _, _, _) = await _api.NewUserAsync();
        var (teacher, _, _, _) = await _api.NewUserAsync(UserRole.Teacher);
        foreach (var client in new[] { learner, teacher })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await MakeAsync(client, Plans.Gold, Plans.Month, 1)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/promo/manager")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await MakeAsync(_api.CreateClient(), Plans.Gold, Plans.Month, 1)).StatusCode);

        var (first, _, _) = await ManagerAsync();
        var (second, _, _) = await ManagerAsync();
        (await MakeAsync(first, Plans.Gold, Plans.Year, 3)).EnsureSuccessStatusCode();
        Assert.Empty((await second.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!);
        Assert.Equal(3, (await first.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!.Count);
    }

    // ---- a pupil uses a code --------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_pupil_uses_a_gold_year_code_and_the_list_shows_who_used_it()
    {
        var (manager, managerId, _) = await ManagerAsync();
        var code = (await (await MakeAsync(manager, Plans.Gold, Plans.Year, 1)).Content.ReadFromJsonAsync<List<ManagerPromoDto>>())![0].Code;

        var (pupil, pupilId, pupilLogin, _) = await _api.NewUserAsync();
        var redeemed = await pupil.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code });
        redeemed.EnsureSuccessStatusCode();
        var result = (await redeemed.Content.ReadFromJsonAsync<RedeemPromoResponse>())!;
        Assert.Equal(Plans.Gold, result.Plan);
        Assert.InRange(result.PlanUntil, DateTime.UtcNow.AddDays(364), DateTime.UtcNow.AddDays(367));
        Assert.Equal(Plans.Gold, _rig.WithDb(db => Plans.Effective(db.Users.Single(u => u.UserId == pupilId).Plan, db.Users.Single(u => u.UserId == pupilId).PlanUntil, DateTime.UtcNow)));

        var row = (await manager.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!.Single(c => c.Code == code);
        Assert.Equal("used", row.Status);
        Assert.Equal(pupilLogin, row.UsedBy);
        Assert.NotNull(row.RedeemedAt);

        // one code never serves two pupils
        var (other, _, _, _) = await _api.NewUserAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code })).StatusCode);
        Assert.Equal(1, _rig.WithDb(db => db.PromoCodes.Count(c => c.CreatedById == managerId && c.RedeemedById == pupilId)));
    }

    [Fact]
    public async Task A_silver_month_code_gives_a_month_and_a_gold_code_replaces_silver_in_force()
    {
        var (manager, _, _) = await ManagerAsync();
        var silver = (await (await MakeAsync(manager, Plans.Silver, Plans.Month, 1)).Content.ReadFromJsonAsync<List<ManagerPromoDto>>())![0].Code;
        var gold = (await (await MakeAsync(manager, Plans.Gold, Plans.Month, 1)).Content.ReadFromJsonAsync<List<ManagerPromoDto>>())![0].Code;

        var (pupil, pupilId, _, _) = await _api.NewUserAsync();
        var first = (await (await pupil.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = silver })).Content.ReadFromJsonAsync<RedeemPromoResponse>())!;
        Assert.Equal(Plans.Silver, first.Plan);
        Assert.InRange(first.PlanUntil, DateTime.UtcNow.AddDays(27), DateTime.UtcNow.AddDays(32));

        // Gold is higher than the Silver in force: it starts now
        var second = (await (await pupil.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = gold })).Content.ReadFromJsonAsync<RedeemPromoResponse>())!;
        Assert.Equal(Plans.Gold, second.Plan);
        Assert.InRange(second.PlanUntil, DateTime.UtcNow.AddDays(27), DateTime.UtcNow.AddDays(32));
        Assert.Equal(Plans.Gold, _rig.WithDb(db => db.Users.Single(u => u.UserId == pupilId).Plan));
    }

    [Fact]
    public async Task A_silver_code_is_refused_while_gold_is_in_force_and_stays_free()
    {
        var (manager, _, _) = await ManagerAsync();
        var silver = (await (await MakeAsync(manager, Plans.Silver, Plans.Year, 1)).Content.ReadFromJsonAsync<List<ManagerPromoDto>>())![0].Code;

        var (pupil, pupilId, _, _) = await _api.NewUserAsync();
        _rig.WithDb(db => db.Users.Where(u => u.UserId == pupilId).ExecuteUpdate(s => s
            .SetProperty(u => u.Plan, Plans.Gold).SetProperty(u => u.PlanUntil, DateTime.UtcNow.AddDays(10))));

        var refused = await pupil.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = silver });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal("HIGHER_ACTIVE", (await refused.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal("free", (await manager.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!.Single(c => c.Code == silver).Status);
    }

    [Fact]
    public async Task A_manager_is_not_a_learner_and_cannot_use_a_code_and_an_old_code_shows_as_expired()
    {
        var (manager, _, _) = await ManagerAsync();
        var code = (await (await MakeAsync(manager, Plans.Gold, Plans.Month, 1)).Content.ReadFromJsonAsync<List<ManagerPromoDto>>())![0].Code;

        var own = await manager.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code });
        Assert.Equal("NOT_LEARNER", (await own.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        _rig.WithDb(db => db.PromoCodes.Where(c => c.Code == code).ExecuteUpdate(s => s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddDays(-1))));
        Assert.Equal("expired", (await manager.GetFromJsonAsync<List<ManagerPromoDto>>("/api/promo/manager"))!.Single(c => c.Code == code).Status);
        var (pupil, _, _, _) = await _api.NewUserAsync();
        Assert.Equal("EXPIRED", (await (await pupil.PostAsJsonAsync("/api/promo/redeem", new RedeemPromoRequest { Code = code })).Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        // the manager is not a player: no place in the rating
        var rating = (await manager.GetFromJsonAsync<RatingDto>("/api/rating?scope=all&period=all"))!;
        Assert.Null(rating.Me);
    }

    [Fact]
    public async Task The_teacher_codes_are_unchanged_one_silver_month_for_thirty_days()
    {
        var (_, teacherId, _, _) = await _api.NewUserAsync(UserRole.Teacher);
        var pupil = (await _api.NewUserAsync()).userId;
        _rig.WithDb(db =>
        {
            var school = new School { Region = "samarkand", Name = "School " + Guid.NewGuid().ToString("N")[..8] };
            db.Schools.Add(school);
            db.SaveChanges();
            var team = new SchoolClass { SchoolId = school.SchoolId, TeacherId = teacherId, Name = "Team " + Guid.NewGuid().ToString("N")[..8] };
            db.SchoolClasses.Add(team);
            db.SaveChanges();
            db.Users.Where(u => u.UserId == pupil).ExecuteUpdate(s => s.SetProperty(u => u.ClassId, team.ClassId).SetProperty(u => u.ClassApproved, true));
            return 0;
        });

        using var scope = _rig.Factory.Services.CreateScope();
        var issued = await scope.ServiceProvider.GetRequiredService<PromoCodeService>().IssueAsync(teacherId);
        Assert.Equal(PromoIssueStatus.Ok, issued.Status);
        Assert.Equal(Plans.Silver, issued.Code!.Plan);
        Assert.Equal(Plans.Month, issued.Code.Period);
        Assert.InRange((issued.Code.ExpiresAt - issued.Code.CreatedAt).TotalDays, PromoRules.ValidDays - 0.1, PromoRules.ValidDays + 0.1);
    }
}
