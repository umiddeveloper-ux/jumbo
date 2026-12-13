using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Jumbo.Api.Data;
using Jumbo.Api.Services.Telegram;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The bot's curator (the Telegram id in a team) and parent (the phone of the profile of the children) roles.
[Collection("subjects")]
public class TelegramFollowerTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    // ── the key of a phone number ────────────────────────────────────────────
    [Theory]
    [InlineData("+998 90 123-45-67", "901234567")]
    [InlineData("998901234567", "901234567")]
    [InlineData("(90) 1234567", "901234567")]
    [InlineData("90 123 45 67", "901234567")]
    public void Every_writing_of_a_number_has_the_same_key(string phone, string key) => Assert.Equal(key, PhoneKey.Of(phone));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    [InlineData("abc")]
    public void A_number_that_is_too_short_has_no_key(string? phone) => Assert.Null(PhoneKey.Of(phone));

    // ── the menus and texts ──────────────────────────────────────────────────
    [Theory]
    [InlineData("ru")]
    [InlineData("uz")]
    [InlineData("en")]
    public void The_curator_and_the_parent_have_their_own_commands(string lang)
    {
        var curator = TelegramProfile.MenuFor("curator", lang).Select(c => c.Command).ToList();
        var parent = TelegramProfile.MenuFor("parent", lang).Select(c => c.Command).ToList();
        Assert.Contains("class", curator);
        Assert.Contains("exams", curator);
        Assert.Contains("children", parent);
        Assert.Contains("awards", parent);
        foreach (var kind in new[] { "teacher", "director", "pupil", "recipient" })
        {
            var commands = TelegramProfile.MenuFor(kind, lang).Select(c => c.Command).ToList();
            Assert.DoesNotContain("class", commands);
            Assert.DoesNotContain("children", commands);
            Assert.DoesNotContain("awards", commands);
        }
        foreach (var (_, text) in TelegramProfile.MenuFor(new[] { "curator", "parent" }, lang)) Assert.InRange(text.Length, 3, 256);
    }

    [Fact]
    public void A_chat_with_two_roles_gets_the_commands_of_both_once_with_lang_and_stop_last()
    {
        var menu = TelegramProfile.MenuFor(new[] { "teacher", "parent", "curator" }, "en").Select(c => c.Command).ToList();
        Assert.Equal(menu.Count, menu.Distinct().Count());
        Assert.Contains("team", menu);
        Assert.Contains("children", menu);
        Assert.Contains("class", menu);
        Assert.Equal(["lang", "stop"], menu.TakeLast(2));
    }

    [Fact]
    public void Every_text_of_the_new_roles_exists_in_all_languages()
    {
        var keys = new[]
        {
            "role_ask", "btn_role_teacher", "btn_role_director", "btn_role_pupil", "btn_role_curator", "btn_role_parent", "howto_teacher", "howto_director", "howto_pupil",
            "curator_none", "curator_ok", "curator_only", "curator_lost", "curator_legend", "curator_class_title", "curator_pupil_line", "curator_no_pupils",
            "curator_exam_title", "curator_exam_line", "curator_exam_without", "curator_exam_none", "btn_share_phone", "parent_ask", "parent_wrong_contact",
            "parent_none", "parent_ok", "parent_only", "parent_nochildren_now", "child_card", "child_awards_title", "child_awards_none", "parent_award", "parent_exam"
        };
        foreach (var lang in new[] { "ru", "uz", "en", "uzn" })
            foreach (var key in keys)
                Assert.False(string.IsNullOrWhiteSpace(TelegramTexts.Get(lang, key)), $"{lang}/{key}");
        // the card takes its numbers
        var card = TelegramTexts.Get("en", "child_card", "Ann", "", 3, 2, 5, 40, "80%");
        Assert.Contains("40", card);
        Assert.Contains("80%", card);
    }

    [Theory]
    [InlineData("uz-UZ", "uz")]
    [InlineData("en", "en")]
    [InlineData("ru", "ru")]
    [InlineData("de", "ru")]
    [InlineData(null, "ru")]
    public void The_language_of_a_stranger_follows_the_app_of_telegram(string? code, string expected) => Assert.Equal(expected, TelegramFollowerService.GuessLang(code));

    // ── the curator's id in the team ────────────────────────────────────────
    private async Task<(HttpClient teacher, int classId, int pupilId, int teacherId)> TeamAsync()
    {
        var (teacher, teacherId, _, _) = await api.NewUserAsync(UserRole.Teacher);
        var (_, pupilId, _, _) = await api.NewUserAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var school = new School { Region = "Test", Name = "School " + Guid.NewGuid().ToString("N")[..6] };
        db.Schools.Add(school);
        await db.SaveChangesAsync();
        var cls = new SchoolClass { SchoolId = school.SchoolId, TeacherId = teacherId, Name = "Team " + Guid.NewGuid().ToString("N")[..6] };
        db.SchoolClasses.Add(cls);
        await db.SaveChangesAsync();
        (await db.Users.FindAsync(teacherId))!.SchoolId = school.SchoolId;
        var p = (await db.Users.FindAsync(pupilId))!;
        p.SchoolId = school.SchoolId; p.ClassId = cls.ClassId; p.ClassApproved = true;
        await db.SaveChangesAsync();
        return (teacher, cls.ClassId, pupilId, teacherId);
    }

    private static long NewTelegramId() => 7_000_000_000L + Random.Shared.NextInt64(1, 900_000_000);

    [Fact]
    public async Task The_teacher_sets_and_clears_the_curator_of_a_team()
    {
        var (teacher, classId, _, _) = await TeamAsync();
        var id = NewTelegramId();

        var set = await teacher.PutAsJsonAsync($"/api/teacher/classes/{classId}/curator", new SetCuratorRequest { TelegramId = id });
        set.EnsureSuccessStatusCode();
        Assert.Equal(id, (await set.Content.ReadFromJsonAsync<ClassDto>())!.CuratorTelegramId);
        Assert.Equal(id, (await teacher.GetFromJsonAsync<ClassDetailDto>($"/api/teacher/classes/{classId}"))!.Class.CuratorTelegramId);

        var clear = await teacher.PutAsJsonAsync($"/api/teacher/classes/{classId}/curator", new SetCuratorRequest { TelegramId = null });
        clear.EnsureSuccessStatusCode();
        Assert.Null((await clear.Content.ReadFromJsonAsync<ClassDto>())!.CuratorTelegramId);
    }

    [Fact]
    public async Task A_negative_or_zero_id_is_refused_and_another_teacher_cannot_set_it()
    {
        var (teacher, classId, _, _) = await TeamAsync();
        foreach (var bad in new long[] { 0, -100123 })
            Assert.Equal(HttpStatusCode.BadRequest, (await teacher.PutAsJsonAsync($"/api/teacher/classes/{classId}/curator", new SetCuratorRequest { TelegramId = bad })).StatusCode);

        var (stranger, _, _, _) = await api.NewUserAsync(UserRole.Teacher);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/teacher/classes/{classId}/curator", new SetCuratorRequest { TelegramId = NewTelegramId() })).StatusCode);
    }

    [Fact]
    public async Task The_curator_is_known_by_the_id_in_the_team_and_only_for_active_teams()
    {
        var (teacher, classId, _, _) = await TeamAsync();
        var id = NewTelegramId();
        using var scope = api.Services.CreateScope();
        var bot = scope.ServiceProvider.GetRequiredService<TelegramFollowerService>();

        Assert.Empty(await bot.CuratorClassesAsync(id));
        (await teacher.PutAsJsonAsync($"/api/teacher/classes/{classId}/curator", new SetCuratorRequest { TelegramId = id })).EnsureSuccessStatusCode();
        Assert.Equal(classId, (await bot.CuratorClassesAsync(id)).Single().ClassId);

        (await teacher.PutAsJsonAsync($"/api/teacher/classes/{classId}/archived", new SetArchivedRequest { IsArchived = true })).EnsureSuccessStatusCode();
        Assert.Empty(await bot.CuratorClassesAsync(id));
    }

    [Fact]
    public async Task Choosing_the_role_curator_connects_the_chat_only_when_its_id_is_in_a_team()
    {
        var (teacher, classId, _, _) = await TeamAsync();
        var id = NewTelegramId();
        using var scope = api.Services.CreateScope();
        var bot = scope.ServiceProvider.GetRequiredService<TelegramFollowerService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.False(await bot.RoleChosenAsync(id, "curator", "Cur", "ru"));
        Assert.False(await db.TelegramFollowers.AnyAsync(f => f.ChatId == id));

        (await teacher.PutAsJsonAsync($"/api/teacher/classes/{classId}/curator", new SetCuratorRequest { TelegramId = id })).EnsureSuccessStatusCode();
        Assert.True(await bot.RoleChosenAsync(id, "curator", "Cur", "ru"));
        Assert.True(await bot.RoleChosenAsync(id, "curator", "Cur", "uz"));          // again: one row
        var row = await db.TelegramFollowers.SingleAsync(f => f.ChatId == id);
        Assert.Equal((FollowerKinds.Curator, "uz"), (row.Kind, row.Lang));
        Assert.True(await bot.ClassAsync(id));
        Assert.True(await bot.CuratorExamsAsync(id));
        Assert.False(await bot.ChildrenAsync(id));                                   // a curator is not a parent
    }

    [Fact]
    public async Task The_other_roles_are_told_where_to_connect_and_nothing_is_stored()
    {
        var id = NewTelegramId();
        using var scope = api.Services.CreateScope();
        var bot = scope.ServiceProvider.GetRequiredService<TelegramFollowerService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var role in new[] { "teacher", "director", "pupil", "parent", "unknown" })
            Assert.False(await bot.RoleChosenAsync(id, role, "X", "en"));
        Assert.False(await db.TelegramFollowers.AnyAsync(f => f.ChatId == id));
    }

    // ── the parent: the children by phone ────────────────────────────────────
    private async Task<(int pupilId, string phone)> PupilWithPhoneAsync(string phone, UserRole role = UserRole.Learner)
    {
        var (_, id, _, _) = await api.NewUserAsync(role);
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Users.FindAsync(id))!.Phone = phone;
        await db.SaveChangesAsync();
        return (id, phone);
    }

    private static string Digits9() => Random.Shared.NextInt64(100_000_000, 999_999_999).ToString();

    private static JsonElement Contact(long? userId, string phone)
    {
        var json = userId is null ? $$"""{"phone_number":"{{phone}}","first_name":"P"}""" : $$"""{"phone_number":"{{phone}}","first_name":"P","user_id":{{userId}}}""";
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    [Fact]
    public async Task The_children_of_a_parent_are_the_learners_with_the_same_phone_written_in_any_way()
    {
        var number = Digits9();
        var (a, _) = await PupilWithPhoneAsync($"+998 {number[..2]} {number[2..5]}-{number[5..7]}-{number[7..]}");
        var (b, _) = await PupilWithPhoneAsync("998" + number);
        var (other, _) = await PupilWithPhoneAsync("+998" + Digits9());
        var (teacherSame, _) = await PupilWithPhoneAsync("+998" + number, UserRole.Teacher);          // only learners are children

        using var scope = api.Services.CreateScope();
        var bot = scope.ServiceProvider.GetRequiredService<TelegramFollowerService>();
        var kids = (await bot.ChildrenOfAsync(PhoneKey.Of(number)!)).Select(u => u.UserId).ToList();
        Assert.Contains(a, kids);
        Assert.Contains(b, kids);
        Assert.DoesNotContain(other, kids);
        Assert.DoesNotContain(teacherSame, kids);
    }

    [Fact]
    public async Task A_parent_who_shares_his_own_number_is_connected_with_all_his_children()
    {
        var number = Digits9();
        await PupilWithPhoneAsync("+998" + number);
        await PupilWithPhoneAsync("+998 " + number[..2] + " " + number[2..]);
        var chat = NewTelegramId();

        using var scope = api.Services.CreateScope();
        var bot = scope.ServiceProvider.GetRequiredService<TelegramFollowerService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await bot.ContactAsync(chat, chat, Contact(chat, "+998" + number), "Dad", "ru"));
        var row = await db.TelegramFollowers.SingleAsync(f => f.ChatId == chat);
        Assert.Equal((FollowerKinds.Parent, number), (row.Kind, row.Phone));
        Assert.NotNull(row.LastAwardAt);                    // the awards before the connection are not sent
        Assert.True(await bot.ChildrenAsync(chat));
        Assert.True(await bot.AwardsAsync(chat));
        Assert.False(await bot.ClassAsync(chat));            // a parent is not a curator
        Assert.True(await bot.ContactAsync(chat, chat, Contact(chat, "+998" + number), "Dad", "en"));
        Assert.Equal(1, await db.TelegramFollowers.CountAsync(f => f.ChatId == chat));          // again: still one row
    }

    [Fact]
    public async Task A_contact_of_somebody_else_or_a_number_without_children_connects_nobody()
    {
        var number = Digits9();
        await PupilWithPhoneAsync("+998" + number);
        var chat = NewTelegramId();
        using var scope = api.Services.CreateScope();
        var bot = scope.ServiceProvider.GetRequiredService<TelegramFollowerService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.False(await bot.ContactAsync(chat, chat, Contact(chat + 1, "+998" + number), "Thief", "ru"));        // a forwarded contact of another person
        Assert.False(await bot.ContactAsync(chat, chat, Contact(null, "+998" + number), "Thief", "ru"));            // a typed number has no user id
        Assert.False(await bot.ContactAsync(chat, chat, Contact(chat, "+998" + Digits9()), "Nobody", "ru"));        // nobody has this number
        Assert.False(await bot.ContactAsync(chat, chat, Contact(chat, "12345"), "Short", "ru"));
        Assert.False(await db.TelegramFollowers.AnyAsync(f => f.ChatId == chat));
    }
}
