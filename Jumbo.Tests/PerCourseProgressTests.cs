using System.Net;
using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

public class CourseLanguageRulesTests
{
    [Theory]
    [InlineData(Languages.English, Languages.English)]
    [InlineData(Languages.Russian, Languages.Russian)]
    [InlineData(Languages.Uzbek, Languages.Uzbek)]
    [InlineData(Languages.UzbekNew, Languages.Uzbek)]          // both Uzbek alphabets are one course
    [InlineData(Languages.Turkish, Languages.Turkish)]
    public void The_course_of_a_language(int language, int course) => Assert.Equal(course, Languages.Course(language));
}

// Every study language is a course of its own: the topics won, the books opened, the games left half way and the check that opens a book are counted
// per language (a learner of English who starts Russian starts from book 1). Passing the check over a book counts as having passed the books before it.
[Collection("subjects")]
public class PerCourseProgressTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private record Made(int[] Book1, int Book2);

    // Two topics in book 1 and one in book 2 (the test database has no books of its own; other tests add topics to book 1 too, so every check is about these ids).
    private async Task<Made> MakeTopicsAsync()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
        db.SvgImages.Add(picture);
        await db.SaveChangesAsync();
        Subject Topic(int book, int n) => new() { BookId = book, SubjectName = $"course-{Guid.NewGuid():N}"[..20], SvgImageId = picture.SvgImageId, SequenceNumber = n };
        var one = new[] { Topic(1, 901), Topic(1, 902) };
        var two = Topic(2, 901);
        db.Subjects.AddRange(one);
        db.Subjects.Add(two);
        await db.SaveChangesAsync();
        return new Made(one.Select(s => s.SubjectId).ToArray(), two.SubjectId);
    }

    private async Task StudyAsync(int userId, int languageId)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Users.Where(u => u.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.StudyLanguageId, languageId));
    }

    private static async Task WinAsync(HttpClient client, int subjectId, string game)
        => (await client.PostAsJsonAsync($"/api/progress/subjects/{subjectId}/win", new MarkGameWonRequest { GameType = game })).EnsureSuccessStatusCode();

    private static Task<List<UserSubjectProgress>> SubjectsAsync(HttpClient client) => client.GetFromJsonAsync<List<UserSubjectProgress>>("/api/progress/subjects")!;

    private static Task<List<int>> UnlockedAsync(HttpClient client) => client.GetFromJsonAsync<List<int>>("/api/progress/books/unlocked")!;

    [Fact]
    public async Task A_topic_won_in_one_language_does_not_show_in_another()
    {
        var made = await MakeTopicsAsync();
        var (client, userId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.English);
        await WinAsync(client, made.Book1[0], "FindMe");
        Assert.True((await SubjectsAsync(client)).Single(p => p.SubjectId == made.Book1[0]).FindMeWon);

        await StudyAsync(userId, Languages.Russian);
        Assert.Empty(await SubjectsAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/progress/subjects/{made.Book1[0]}")).StatusCode);

        // a win in Russian is a row of its own; English is as it was
        await WinAsync(client, made.Book1[0], "ListenAndFind");
        var russian = (await SubjectsAsync(client)).Single(p => p.SubjectId == made.Book1[0]);
        Assert.True(russian.ListenWon);
        Assert.False(russian.FindMeWon);
        Assert.Equal(Languages.Russian, russian.StudyLanguageId);

        await StudyAsync(userId, Languages.English);
        var english = (await SubjectsAsync(client)).Single(p => p.SubjectId == made.Book1[0]);
        Assert.True(english.FindMeWon);
        Assert.False(english.ListenWon);
    }

    [Fact]
    public async Task Playing_in_a_far_book_does_not_open_the_books_before_it()
    {
        var made = await MakeTopicsAsync();
        var (client, _, _, _) = await api.NewUserAsync(studyLanguageId: Languages.English);
        // a game won in a topic of book 2 (the way old accounts got there) opens nothing: only the check opens a book
        await WinAsync(client, made.Book2, "FindMe");
        Assert.Equal([1], await UnlockedAsync(client));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/progress/books/3/unlock", null)).StatusCode);
        Assert.Equal(1, await client.GetFromJsonAsync<int>("/api/progress/current-book"));
    }

    [Fact]
    public async Task A_book_opened_in_English_stays_closed_in_Russian()
    {
        var (client, userId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.English);
        Assert.Equal(204, (int)(await client.PostAsync("/api/progress/books/2/unlock", null)).StatusCode);
        Assert.Contains(2, await UnlockedAsync(client));

        await StudyAsync(userId, Languages.Russian);
        Assert.Equal([1], await UnlockedAsync(client));
        // book 3 cannot be opened in Russian: book 2 is closed there
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync("/api/progress/books/3/unlock", null)).StatusCode);
        Assert.Equal(204, (int)(await client.PostAsync("/api/progress/books/2/unlock", null)).StatusCode);

        using var scope = api.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserBookUnlocks.AsNoTracking().Where(u => u.UserId == userId).ToListAsync();
        Assert.Equal([Languages.English, Languages.Russian], rows.Select(r => r.StudyLanguageId).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Passing_the_check_marks_every_topic_of_the_books_before_as_passed_and_moves_the_learner_on()
    {
        var made = await MakeTopicsAsync();
        var (client, userId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.English);
        await WinAsync(client, made.Book1[0], "FindMe");          // one game of one topic: the book is far from finished

        Assert.Equal(204, (int)(await client.PostAsync("/api/progress/books/2/unlock", null)).StatusCode);

        var rows = await SubjectsAsync(client);
        foreach (var id in made.Book1)
        {
            var row = rows.Single(p => p.SubjectId == id);
            Assert.True(row.AllWon, "the topic is passed");
            Assert.True(row.FindMeWon && row.ListenWon && row.PhraseWon);
        }

        // the number at the top: the learner is in book 2 now (the first topic that is not won in an open book), not stuck in book 1
        Assert.Equal(2, await client.GetFromJsonAsync<int>("/api/progress/current-book"));

        // nothing of it in another language
        await StudyAsync(userId, Languages.Russian);
        Assert.Empty(await SubjectsAsync(client));
        Assert.Equal(1, await client.GetFromJsonAsync<int>("/api/progress/current-book"));
    }

    [Fact]
    public async Task A_game_left_half_way_is_not_offered_in_another_language()
    {
        var made = await MakeTopicsAsync();
        var (client, userId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.English);
        var save = await client.PutAsJsonAsync("/api/games/progress", new SaveGameProgressRequest { Game = "findme", SubjectId = made.Book1[0], State = "{\"v\":1}", Done = 3, Total = 15 });
        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);
        Assert.Contains(made.Book1[0], (await client.GetFromJsonAsync<List<GameProgressSummaryDto>>("/api/games/progress/unfinished"))!.Select(g => g.SubjectId));

        await StudyAsync(userId, Languages.Russian);
        Assert.Empty(await client.GetFromJsonAsync<List<GameProgressSummaryDto>>("/api/games/progress/unfinished"));
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync($"/api/games/progress?game=findme&subjectId={made.Book1[0]}")).StatusCode);

        // Russian can have its own saved game of the same topic
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/games/progress", new SaveGameProgressRequest { Game = "findme", SubjectId = made.Book1[0], State = "{\"v\":1}", Done = 7, Total = 15 })).StatusCode);

        await StudyAsync(userId, Languages.English);
        var english = await client.GetFromJsonAsync<GameProgressDto>($"/api/games/progress?game=findme&subjectId={made.Book1[0]}");
        Assert.Equal(3, english!.Done);
    }

    [Fact]
    public async Task The_two_Uzbek_alphabets_are_one_course()
    {
        var made = await MakeTopicsAsync();
        var (client, userId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.Uzbek);
        await WinAsync(client, made.Book1[0], "FindMe");

        await StudyAsync(userId, Languages.UzbekNew);
        Assert.True((await SubjectsAsync(client)).Single(p => p.SubjectId == made.Book1[0]).FindMeWon);
    }

    [Fact]
    public async Task What_a_learner_does_not_leak_into_the_book_of_a_neighbour_who_studies_another_language()
    {
        // the leaderboard and the reports read the book of many learners at once: each by the language they study
        var made = await MakeTopicsAsync();
        var (english, englishId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.English);
        var (russian, russianId, _, _) = await api.NewUserAsync(studyLanguageId: Languages.Russian);
        Assert.Equal(204, (int)(await english.PostAsync("/api/progress/books/2/unlock", null)).StatusCode);

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var books = await Jumbo.Api.Services.BookProgress.CurrentBooksAsync(db, [englishId, russianId]);
        Assert.Equal(2, books[englishId]);
        Assert.Equal(1, books[russianId]);
    }
}
