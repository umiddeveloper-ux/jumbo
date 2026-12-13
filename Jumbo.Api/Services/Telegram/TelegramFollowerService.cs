using System.Net;
using System.Text;
using System.Text.Json;
using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services.Telegram;

// The two roles of the bot that have no account on the site:
//  * a curator of a team: the teacher writes his Telegram id in the team (SchoolClass.CuratorTelegramId); he opens the bot, picks "Curator" and sees the
//    achievements and the latest exam data of the pupils of his teams (/class, /exams);
//  * a parent: shares his phone number with the contact button (Telegram vouches that it is his own); his children are the learners whose profile has
//    the same phone (PhoneKey: one parent may have several children). He sees them with /children and /awards and gets a message for every new
//    award and exam result of a child.
public class TelegramFollowerService(AppDbContext db, TelegramClient telegram, ClassStatsService stats, AwardService awards, ILogger<TelegramFollowerService> log)
{
    private const int MaxMessage = 3800;                 // Telegram allows 4096 characters

    // ── the choice of the role ───────────────────────────────────────────────
    public static string GuessLang(string? telegramLanguageCode) => telegramLanguageCode?.ToLowerInvariant() switch
    {
        { } c when c.StartsWith("uz") => "uz",
        { } c when c.StartsWith("en") => "en",
        _ => "ru"
    };

    public static object RoleButtons(string lang) => new
    {
        inline_keyboard = new[]
        {
            new[] { new { text = TelegramTexts.Get(lang, "btn_role_teacher"), callback_data = "role:teacher" }, new { text = TelegramTexts.Get(lang, "btn_role_director"), callback_data = "role:director" } },
            new[] { new { text = TelegramTexts.Get(lang, "btn_role_pupil"), callback_data = "role:pupil" }, new { text = TelegramTexts.Get(lang, "btn_role_curator"), callback_data = "role:curator" } },
            new[] { new { text = TelegramTexts.Get(lang, "btn_role_parent"), callback_data = "role:parent" } }
        }
    };

    public Task AskRoleAsync(long chatId, string lang) => telegram.SendAsync(chatId, TelegramTexts.Get(lang, "role_ask"), RoleButtons(lang));

    // A button of the role choice. Teacher, director and pupil connect through a link of the site (the bot says where it is); a curator is
    // recognised by his Telegram id; a parent shares the phone.
    public async Task<bool> RoleChosenAsync(long chatId, string role, string? firstName, string lang)
    {
        switch (role)
        {
            case "teacher": case "director": case "pupil":
                await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "howto_" + role));
                return false;
            case "curator":
                return await ConnectCuratorAsync(chatId, firstName, lang);
            case "parent":
                await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "parent_ask"), new
                {
                    keyboard = new[] { new[] { new { text = TelegramTexts.Get(lang, "btn_share_phone"), request_contact = true } } },
                    resize_keyboard = true,
                    one_time_keyboard = true
                });
                return false;
            default:
                return false;
        }
    }

    // ── curator ──────────────────────────────────────────────────────────────
    public Task<List<SchoolClass>> CuratorClassesAsync(long chatId) =>
        db.SchoolClasses.AsNoTracking().Where(c => c.CuratorTelegramId == chatId && !c.IsArchived).OrderBy(c => c.Name).ToListAsync();

    /// <summary>True when the chat was connected (its id is in at least one team).</summary>
    private async Task<bool> ConnectCuratorAsync(long chatId, string? firstName, string lang)
    {
        var classes = await CuratorClassesAsync(chatId);
        if (classes.Count == 0)
        {
            await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "curator_none", chatId));
            return false;
        }

        var row = await db.TelegramFollowers.SingleOrDefaultAsync(f => f.ChatId == chatId && f.Kind == FollowerKinds.Curator);
        if (row is null) db.TelegramFollowers.Add(row = new TelegramFollower { ChatId = chatId, Kind = FollowerKinds.Curator });
        row.Lang = lang;
        row.TelegramName = Cut(firstName);
        await db.SaveChangesAsync();

        await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "curator_ok", string.Join(", ", classes.Select(c => Esc(c.Name)))));
        return true;
    }

    private async Task<(string Lang, List<SchoolClass> Classes)?> CuratorOfAsync(long chatId)
    {
        var row = await db.TelegramFollowers.AsNoTracking().SingleOrDefaultAsync(f => f.ChatId == chatId && f.Kind == FollowerKinds.Curator);
        if (row is null) return null;
        return (row.Lang, await CuratorClassesAsync(chatId));
    }

    // /class: the achievements of the pupils of each team.
    public async Task<bool> ClassAsync(long chatId)
    {
        if (await CuratorOfAsync(chatId) is not { } cur) return false;
        var lang = cur.Lang;
        if (cur.Classes.Count == 0) { await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "curator_lost")); return true; }

        foreach (var cls in cur.Classes)
        {
            var pupils = await stats.GetStudentsAsync(cls.ClassId);
            if (pupils.Count == 0) { await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "curator_no_pupils", Esc(cls.Name))); continue; }

            var done = await awards.BookAwardsAsync(pupils.Select(p => p.UserId).ToList());
            var sb = new StringBuilder(TelegramTexts.Get(lang, "curator_class_title", Esc(cls.Name), pupils.Count)).Append('\n')
                .Append(TelegramTexts.Get(lang, "curator_legend")).Append("\n\n");
            foreach (var p in pupils)
                sb.Append(TelegramTexts.Get(lang, "curator_pupil_line", Esc(p.Name), p.CurrentBook?.ToString() ?? "—",
                    done.TryGetValue(p.UserId, out var list) ? list.Count : 0, p.Streak, p.LpPoints)).Append('\n');
            await SendLongAsync(chatId, sb.ToString().TrimEnd());
        }
        return true;
    }

    // /exams of a curator: the latest exam of each pupil of the teams.
    public async Task<bool> CuratorExamsAsync(long chatId)
    {
        if (await CuratorOfAsync(chatId) is not { } cur) return false;
        var lang = cur.Lang;
        if (cur.Classes.Count == 0) { await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "curator_lost")); return true; }

        foreach (var cls in cur.Classes)
        {
            var pupils = await stats.GetStudentsAsync(cls.ClassId);
            var taken = pupils.Where(p => p.LastExamPercent is not null && p.LastExamAt is not null).OrderByDescending(p => p.LastExamAt).ToList();
            if (taken.Count == 0) { await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "curator_exam_none", Esc(cls.Name))); continue; }

            var sb = new StringBuilder(TelegramTexts.Get(lang, "curator_exam_title", Esc(cls.Name))).Append("\n\n");
            foreach (var p in taken)
                sb.Append(TelegramTexts.Get(lang, "curator_exam_line", Esc(p.Name), p.LastExamPercent!, Day(p.LastExamAt!.Value))).Append('\n');
            var without = pupils.Count - taken.Count;
            if (without > 0) sb.Append('\n').Append(TelegramTexts.Get(lang, "curator_exam_without", without));
            await SendLongAsync(chatId, sb.ToString().TrimEnd());
        }
        return true;
    }

    // ── parent ───────────────────────────────────────────────────────────────
    /// <summary>The learners whose profile has this phone (the key of PhoneKey): the children of the parent.</summary>
    public async Task<List<User>> ChildrenOfAsync(string phoneKey)
    {
        // the phone is free text in the profile ("+998 90 123-45-67"): compare the last 9 digits
        var rows = await db.Users.FromSqlInterpolated(
                $"select * from users where phone is not null and right(regexp_replace(phone, '\\D', '', 'g'), 9) = {phoneKey}")
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Learner)
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .ToListAsync();
        return rows;
    }

    // The contact the parent shared. Telegram sends the user id of the contact: it must be his own (a forwarded contact of somebody else is refused).
    public async Task<bool> ContactAsync(long chatId, long? fromId, JsonElement contact, string? firstName, string lang)
    {
        var contactUser = contact.TryGetProperty("user_id", out var u) && u.ValueKind == JsonValueKind.Number ? u.GetInt64() : (long?)null;
        if (fromId is null || contactUser != fromId)
        {
            await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "parent_wrong_contact"), new { remove_keyboard = true });
            return false;
        }

        var phone = contact.TryGetProperty("phone_number", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
        var key = PhoneKey.Of(phone);
        var children = key is null ? [] : await ChildrenOfAsync(key);
        if (key is null || children.Count == 0)
        {
            await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "parent_none"), new { remove_keyboard = true });
            return false;
        }

        var row = await db.TelegramFollowers.SingleOrDefaultAsync(f => f.ChatId == chatId && f.Kind == FollowerKinds.Parent);
        var now = DateTime.UtcNow;
        if (row is null) db.TelegramFollowers.Add(row = new TelegramFollower { ChatId = chatId, Kind = FollowerKinds.Parent, LastExamAt = now, LastAwardAt = now });
        row.Phone = key;
        row.Lang = lang;
        row.TelegramName = Cut(firstName);
        await db.SaveChangesAsync();

        await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "parent_ok", children.Count), new { remove_keyboard = true });
        await SendChildrenAsync(chatId, lang, children);
        return true;
    }

    private async Task<TelegramFollower?> ParentAsync(long chatId) =>
        await db.TelegramFollowers.AsNoTracking().SingleOrDefaultAsync(f => f.ChatId == chatId && f.Kind == FollowerKinds.Parent);

    // /children: how each child is doing.
    public async Task<bool> ChildrenAsync(long chatId)
    {
        if (await ParentAsync(chatId) is not { } parent) return false;
        var children = parent.Phone is null ? [] : await ChildrenOfAsync(parent.Phone);
        if (children.Count == 0) { await telegram.SendAsync(chatId, TelegramTexts.Get(parent.Lang, "parent_nochildren_now")); return true; }
        await SendChildrenAsync(chatId, parent.Lang, children);
        return true;
    }

    private async Task SendChildrenAsync(long chatId, string lang, List<User> children)
    {
        var ids = children.Select(c => c.UserId).ToList();
        var today = DailyProgressService.Today;
        var weekFrom = today.AddDays(-6);
        var week = (await db.UserDailyProgresses.AsNoTracking()
                .Where(d => ids.Contains(d.UserId) && d.Date >= weekFrom && d.Date <= today)
                .Select(d => new { d.UserId, d.WordsCount }).ToListAsync())
            .GroupBy(d => d.UserId).ToDictionary(g => g.Key, g => g.Sum(d => d.WordsCount));
        var books = await BookProgress.CurrentBooksAsync(db, ids);
        var done = await awards.BookAwardsAsync(ids);
        var exams = (await db.ExamResults.AsNoTracking().Where(e => ids.Contains(e.UserId) && e.TotalCount > 0)
                .Select(e => new { e.UserId, e.CorrectCount, e.TotalCount, e.TakenAt }).ToListAsync())
            .GroupBy(e => e.UserId).ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.TakenAt).First());
        var classIds = children.Where(c => c.ClassId != null).Select(c => c.ClassId!.Value).Distinct().ToList();
        var teams = await db.SchoolClasses.AsNoTracking().Where(c => classIds.Contains(c.ClassId)).ToDictionaryAsync(c => c.ClassId, c => c.Name);

        var sb = new StringBuilder();
        foreach (var c in children)
        {
            var streak = c.LastGoalDate is { } last && last >= today.AddDays(-1) ? c.Streak : 0;
            var exam = exams.TryGetValue(c.UserId, out var e) ? $"{(int)Math.Round(e.CorrectCount * 100.0 / e.TotalCount)}% ({Day(e.TakenAt)})" : "—";
            var team = c.ClassId is { } cid && c.ClassApproved && teams.TryGetValue(cid, out var tn) ? $" · {Esc(tn)}" : "";
            sb.Append(TelegramTexts.Get(lang, "child_card", Esc($"{c.FirstName} {c.LastName}".Trim()), team, books.GetValueOrDefault(c.UserId, 1),
                done.TryGetValue(c.UserId, out var d) ? d.Count : 0, streak, week.GetValueOrDefault(c.UserId), exam)).Append("\n\n");
        }
        await SendLongAsync(chatId, sb.ToString().TrimEnd());
    }

    // /awards: the awards each child has.
    public async Task<bool> AwardsAsync(long chatId)
    {
        if (await ParentAsync(chatId) is not { } parent) return false;
        var lang = parent.Lang;
        var children = parent.Phone is null ? [] : await ChildrenOfAsync(parent.Phone);
        if (children.Count == 0) { await telegram.SendAsync(chatId, TelegramTexts.Get(lang, "parent_nochildren_now")); return true; }

        var ids = children.Select(c => c.UserId).ToList();
        var rows = await db.UserAwards.AsNoTracking().Where(a => ids.Contains(a.UserId)).OrderBy(a => a.AwardedAt).ToListAsync();
        var withdrawn = await awards.WithdrawnSvgIdAsync();
        var names = await AwardNamesAsync(rows.Select(r => r.AwardsId).Distinct().ToList(), lang, withdrawn);

        var sb = new StringBuilder();
        foreach (var c in children)
        {
            sb.Append(TelegramTexts.Get(lang, "child_awards_title", Esc($"{c.FirstName} {c.LastName}".Trim()))).Append('\n');
            var mine = rows.Where(r => r.UserId == c.UserId && names.ContainsKey(r.AwardsId)).ToList();
            if (mine.Count == 0) sb.Append(TelegramTexts.Get(lang, "child_awards_none")).Append('\n');
            foreach (var a in mine) sb.Append("• ").Append(Esc(names[a.AwardsId])).Append(" · ").Append(Day(a.AwardedAt)).Append('\n');
            sb.Append('\n');
        }
        await SendLongAsync(chatId, sb.ToString().TrimEnd());
        return true;
    }

    // The name of each award in the language of the chat (the other languages are found by the picture); the withdrawn star is left out.
    private async Task<Dictionary<int, string>> AwardNamesAsync(List<int> awardIds, string lang, int? withdrawnSvgId)
    {
        var result = new Dictionary<int, string>();
        if (awardIds.Count == 0) return result;
        var langId = lang switch { "ru" => 2, "uz" => 3, "uzn" => 5, _ => 1 };
        var english = await db.Awards.AsNoTracking().Where(a => awardIds.Contains(a.AwardId)).Select(a => new { a.AwardId, a.SvgImageId, a.AwardName }).ToListAsync();
        var svgIds = english.Select(a => a.SvgImageId).Distinct().ToList();
        var local = (await db.Awards.AsNoTracking().Where(a => a.LanguageId == langId && svgIds.Contains(a.SvgImageId)).Select(a => new { a.SvgImageId, a.AwardName }).ToListAsync())
            .GroupBy(a => a.SvgImageId).ToDictionary(g => g.Key, g => g.First().AwardName);
        foreach (var a in english)
        {
            if (a.SvgImageId == withdrawnSvgId) continue;
            result[a.AwardId] = local.TryGetValue(a.SvgImageId, out var n) ? n : a.AwardName;
        }
        return result;
    }

    // ── what the parents are told (called every few minutes by the background service) ───────────
    public async Task SendParentNotificationsAsync(CancellationToken ct)
    {
        var parents = await db.TelegramFollowers.Where(f => f.Kind == FollowerKinds.Parent && !f.NotifyOff && f.Phone != null).ToListAsync(ct);
        if (parents.Count == 0) return;
        var withdrawn = await awards.WithdrawnSvgIdAsync();

        foreach (var parent in parents)
        {
            if (ct.IsCancellationRequested) break;
            var children = await ChildrenOfAsync(parent.Phone!);
            if (children.Count == 0) continue;
            var ids = children.Select(c => c.UserId).ToList();
            var nameOf = children.ToDictionary(c => c.UserId, c => Esc($"{c.FirstName} {c.LastName}".Trim()));
            var blocked = false;

            var awardSince = parent.LastAwardAt ?? parent.CreatedAt;
            var newAwards = await db.UserAwards.AsNoTracking().Where(a => ids.Contains(a.UserId) && a.AwardedAt > awardSince).OrderBy(a => a.AwardedAt).ToListAsync(ct);
            if (newAwards.Count > 0)
            {
                var names = await AwardNamesAsync(newAwards.Select(a => a.AwardsId).Distinct().ToList(), parent.Lang, withdrawn);
                foreach (var a in newAwards)
                {
                    if (names.TryGetValue(a.AwardsId, out var award))
                    {
                        var result = await telegram.SendAsync(parent.ChatId, TelegramTexts.Get(parent.Lang, "parent_award", nameOf[a.UserId], Esc(award)));
                        if (result == SendResult.Blocked) { blocked = true; break; }
                        if (result == SendResult.Failed) break;               // try again on the next run
                    }
                    parent.LastAwardAt = a.AwardedAt;
                }
            }

            if (!blocked)
            {
                var examSince = parent.LastExamAt ?? parent.CreatedAt;
                var newExams = await db.ExamResults.AsNoTracking().Where(e => ids.Contains(e.UserId) && e.TakenAt > examSince && e.TotalCount > 0).OrderBy(e => e.TakenAt).ToListAsync(ct);
                foreach (var e in newExams)
                {
                    var result = await telegram.SendAsync(parent.ChatId, TelegramTexts.Get(parent.Lang, "parent_exam", nameOf[e.UserId], e.Percent, e.CorrectCount, e.TotalCount, e.BookNumber));
                    if (result == SendResult.Blocked) { blocked = true; break; }
                    if (result == SendResult.Failed) break;
                    parent.LastExamAt = e.TakenAt;
                }
            }

            if (blocked)
            {
                log.LogInformation("Telegram parent chat blocked the bot: follower {Id} removed", parent.TelegramFollowerId);
                db.TelegramFollowers.Remove(parent);
            }
            await db.SaveChangesAsync(ct);
            await Task.Delay(100, ct);          // Telegram allows ~30 messages a second; stay far below
        }
    }

    // ── helpers ──────────────────────────────────────────────────────────────
    public async Task<string?> LangOfAsync(long chatId) =>
        await db.TelegramFollowers.AsNoTracking().Where(f => f.ChatId == chatId).Select(f => f.Lang).FirstOrDefaultAsync();

    /// <summary>The menus a chat has as a follower ("curator", "parent").</summary>
    public async Task<List<string>> KindsOfAsync(long chatId) =>
        await db.TelegramFollowers.AsNoTracking().Where(f => f.ChatId == chatId).OrderBy(f => f.Kind).Select(f => f.Kind).ToListAsync();

    private async Task SendLongAsync(long chatId, string text)
    {
        // cut at the end of a line so that no tag or line is broken
        while (text.Length > MaxMessage)
        {
            var cut = text.LastIndexOf('\n', MaxMessage);
            if (cut <= 0) cut = MaxMessage;
            await telegram.SendAsync(chatId, text[..cut]);
            text = text[cut..].TrimStart('\n');
        }
        if (text.Length > 0) await telegram.SendAsync(chatId, text);
    }

    private static string Day(DateTime utc) => utc.AddHours(5).ToString("dd.MM");
    private static string Esc(string s) => WebUtility.HtmlEncode(s);
    private static string? Cut(string? s) => s is { Length: > 100 } ? s[..100] : s;
}
