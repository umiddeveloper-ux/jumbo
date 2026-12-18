using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// Every study language has a leaderboard of its own: only the words of that language count, only the players who practised them are in it,
// and the frame of an avatar needs the book to be finished in that language.
[Collection("subjects")]
public class RatingPerCourseTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private record Player(HttpClient Client, int UserId, string Name);

    private static int _seq;
    private static int NewBase() => (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 1_790_000_000) * 50 + Interlocked.Add(ref _seq, 10);

    // A player studying `studyLanguage` with `words` words this week in the course `course`.
    private async Task<Player> SeedAsync(int studyLanguage, int course, int words)
    {
        var (client, userId, _, _) = await api.NewUserAsync(UserRole.Learner, studyLanguage);
        var first = "Q" + Guid.NewGuid().ToString("N")[..8];
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        user.FirstName = first;
        user.LastName = "User";
        user.HideName = false;
        db.UserDailyProgresses.Add(new UserDailyProgress { UserId = userId, Date = DailyProgressService.Today, WordsCount = words });
        db.UserCourseDays.Add(new UserCourseDay { UserId = userId, Date = DailyProgressService.Today, StudyLanguageId = course, WordsCount = words });
        await db.SaveChangesAsync();
        return new Player(client, userId, first + " U.");
    }

    private static async Task<RatingDto> ListAsync(HttpClient client, string query = "")
        => (await client.GetFromJsonAsync<RatingDto>("/api/rating?scope=all&period=week&take=100" + query))!;

    [Fact]
    public async Task Each_language_has_its_own_leaderboard_of_the_players_who_practised_it()
    {
        var w = NewBase();
        var english = await SeedAsync(Languages.English, Languages.English, w + 1);
        var russian = await SeedAsync(Languages.Russian, Languages.Russian, w);

        var inEnglish = await ListAsync(english.Client);
        Assert.Equal(Languages.English, inEnglish.StudyLanguageId);
        Assert.Contains(inEnglish.Entries, e => e.Name == english.Name);
        Assert.DoesNotContain(inEnglish.Entries, e => e.Name == russian.Name);
        Assert.Equal(w + 1, inEnglish.Me!.Words);

        var inRussian = await ListAsync(russian.Client);
        Assert.Equal(Languages.Russian, inRussian.StudyLanguageId);
        Assert.Contains(inRussian.Entries, e => e.Name == russian.Name);
        Assert.DoesNotContain(inRussian.Entries, e => e.Name == english.Name);
        Assert.Equal(w, inRussian.Me!.Words);
    }

    [Fact]
    public async Task A_language_can_be_asked_for_and_a_player_with_words_in_two_courses_is_in_both()
    {
        var w = NewBase();
        var both = await SeedAsync(Languages.English, Languages.English, w + 5);
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.UserCourseDays.Add(new UserCourseDay { UserId = both.UserId, Date = DailyProgressService.Today, StudyLanguageId = Languages.Turkish, WordsCount = 3 });
            await db.SaveChangesAsync();
        }

        var turkish = await ListAsync(both.Client, "&language=" + Languages.Turkish);
        Assert.Equal(Languages.Turkish, turkish.StudyLanguageId);
        Assert.Equal(3, turkish.Entries.Single(e => e.Name == both.Name).Words);       // only the Turkish words of the week, not the 8
        Assert.Equal(w + 5, (await ListAsync(both.Client)).Entries.Single(e => e.Name == both.Name).Words);
    }

    [Fact]
    public async Task The_new_uzbek_alphabet_is_the_leaderboard_of_the_old_one()
    {
        var uzn = await SeedAsync(Languages.UzbekNew, Languages.Uzbek, NewBase());
        var list = await ListAsync(uzn.Client);
        Assert.Equal(Languages.Uzbek, list.StudyLanguageId);
        Assert.Contains(list.Entries, e => e.Name == uzn.Name);
    }

    [Fact]
    public async Task An_unknown_language_is_english_and_the_public_top_takes_a_language()
    {
        var english = await SeedAsync(Languages.English, Languages.English, NewBase());
        Assert.Equal(Languages.English, (await ListAsync(english.Client, "&language=99")).StudyLanguageId);

        var anon = api.CreateClient();
        Assert.Equal(Languages.English, (await anon.GetFromJsonAsync<RatingDto>("/api/rating/top?period=week&take=5"))!.StudyLanguageId);
        Assert.Equal(Languages.Russian, (await anon.GetFromJsonAsync<RatingDto>("/api/rating/top?period=week&take=5&language=2"))!.StudyLanguageId);
    }

    [Fact]
    public async Task The_frame_needs_the_award_and_the_book_finished_in_that_language()
    {
        int award1;
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            while (await db.Awards.CountAsync(a => a.LanguageId == 1) < 3)
            {
                var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
                db.SvgImages.Add(picture);
                await db.SaveChangesAsync();
                db.Awards.Add(new Award { LanguageId = 1, SvgImageId = picture.SvgImageId, AwardName = "frame-test" });
                await db.SaveChangesAsync();
            }
            award1 = (await db.Awards.AsNoTracking().Where(a => a.LanguageId == 1).OrderBy(a => a.AwardId).Select(a => a.AwardId).ToListAsync())[1];
        }

        var w = NewBase();
        // book 1 finished and awarded in RUSSIAN only; he has words in both courses
        var player = await SeedAsync(Languages.Russian, Languages.Russian, w);
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.UserCourseDays.Add(new UserCourseDay { UserId = player.UserId, Date = DailyProgressService.Today, StudyLanguageId = Languages.English, WordsCount = w });
            db.UserAwards.Add(new UserAwards { UserId = player.UserId, AwardsId = award1, AwardedAt = DateTime.UtcNow });
            foreach (var subjectId in await db.Subjects.AsNoTracking().Where(s => s.BookId == 1).Select(s => s.SubjectId).ToListAsync())
                db.UserSubjectProgresses.Add(new UserSubjectProgress { UserId = player.UserId, SubjectId = subjectId, StudyLanguageId = Languages.Russian, FindMeWon = true, ListenWon = true, PhraseWon = true });
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, (await ListAsync(player.Client, "&language=2")).Entries.Single(e => e.Name == player.Name).FrameBook);
        Assert.Equal(0, (await ListAsync(player.Client, "&language=1")).Entries.Single(e => e.Name == player.Name).FrameBook);   // the award is his, the book is not finished in English
    }

    [Fact]
    public async Task Words_practised_are_written_per_course_by_the_language_of_the_word()
    {
        var (_, userId, _, _) = await api.NewUserAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var english = await db.Words.AsNoTracking().Where(x => x.LanguageId == Languages.English).Select(x => x.WordId).Take(2).ToListAsync();
        if (english.Count < 2) return;        // the test database has no words of its own: nothing to practise

        await new DailyProgressService(db).RecordWordsAsync(userId, english);
        await new DailyProgressService(db).RecordWordsAsync(userId, english);       // the same words again: not counted twice

        var day = await db.UserCourseDays.AsNoTracking().SingleAsync(d => d.UserId == userId);
        Assert.Equal((Languages.English, 2), (day.StudyLanguageId, day.WordsCount));
        Assert.Equal(2, (await db.UserDailyProgresses.AsNoTracking().SingleAsync(p => p.UserId == userId)).WordsCount);
    }
}
