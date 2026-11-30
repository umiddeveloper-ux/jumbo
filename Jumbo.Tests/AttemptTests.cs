using System.Net;
using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.ApiClient;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The answer log: POST api/progress/attempts, and what the adviser makes of it.
[Collection("subjects")]
public class AttemptApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    // words of the study language (English) to answer about
    private async Task<int[]> MakeWordsAsync(int count = 2)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
        db.SvgImages.Add(picture);
        await db.SaveChangesAsync();
        var subject = new Subject { BookId = 1, SubjectName = $"attempt-{Guid.NewGuid():N}"[..20], SvgImageId = picture.SvgImageId, SequenceNumber = 1 };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        var words = Enumerable.Range(0, count).Select(i => new Word { SubjectId = subject.SubjectId, LanguageId = 1, SvgImageId = picture.SvgImageId, WordName = $"att{Guid.NewGuid():N}"[..10], FirstSymbol = "A", WordNumber = i + 1 }).ToList();
        db.Words.AddRange(words);
        await db.SaveChangesAsync();
        return words.Select(w => w.WordId).ToArray();
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, params AttemptItem[] items)
        => client.PostAsJsonAsync("/api/progress/attempts", new AttemptsRequest { Attempts = [.. items] });

    private async Task<List<WordAttempt>> RowsAsync(int userId)
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().WordAttempts.AsNoTracking().Where(a => a.UserId == userId).OrderBy(a => a.WordAttemptId).ToListAsync();
    }

    [Fact]
    public async Task Without_a_token_nothing_is_logged()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/progress/attempts", new AttemptsRequest { Attempts = [new AttemptItem { WordId = 1, Game = "FindMe", Correct = true }] });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_learners_answers_are_kept_with_the_time_of_the_server()
    {
        var words = await MakeWordsAsync();
        var (client, userId, _, _) = await api.NewUserAsync();
        var before = DateTime.UtcNow.AddSeconds(-5);

        var response = await PostAsync(client,
            new AttemptItem { WordId = words[0], Game = "FindMe", Correct = true },
            new AttemptItem { WordId = words[1], Game = "Sequence", Correct = false });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var rows = await RowsAsync(userId);
        Assert.Equal(2, rows.Count);
        Assert.True(rows[0].Correct);
        Assert.Equal("Sequence", rows[1].Game);
        Assert.False(rows[1].Correct);
        Assert.All(rows, r => Assert.InRange(r.At, before, DateTime.UtcNow.AddSeconds(5)));
    }

    [Fact]
    public async Task Nonsense_is_dropped_and_the_good_rows_stay()
    {
        var words = await MakeWordsAsync(1);
        var (client, userId, _, _) = await api.NewUserAsync();

        var response = await PostAsync(client,
            new AttemptItem { WordId = words[0], Game = "NoSuchGame", Correct = true },        // an unknown game
            new AttemptItem { WordId = 0, Game = "FindMe", Correct = true },                   // no word
            new AttemptItem { WordId = 2_000_000_000, Game = "FindMe", Correct = false },      // a word that does not exist
            new AttemptItem { WordId = words[0], Game = "Phrase", Correct = false });          // the one good row
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var rows = await RowsAsync(userId);
        Assert.Single(rows);
        Assert.Equal("Phrase", rows[0].Game);
    }

    [Fact]
    public async Task A_request_is_cut_at_the_limit_and_a_day_has_a_limit_too()
    {
        var words = await MakeWordsAsync(1);
        var (client, userId, _, _) = await api.NewUserAsync();

        var tooMany = Enumerable.Range(0, AttemptRules.MaxPerRequest + 30).Select(_ => new AttemptItem { WordId = words[0], Game = "Steps", Correct = false }).ToArray();
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(client, tooMany)).StatusCode);
        Assert.Equal(AttemptRules.MaxPerRequest, (await RowsAsync(userId)).Count);

        // the day is full: more answers are dropped silently
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var fill = AttemptRules.MaxPerDay - AttemptRules.MaxPerRequest;
            db.WordAttempts.AddRange(Enumerable.Range(0, fill).Select(_ => new WordAttempt { UserId = userId, WordId = words[0], Game = "Steps", Correct = true, At = DateTime.UtcNow }));
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(client, new AttemptItem { WordId = words[0], Game = "Steps", Correct = true })).StatusCode);
        Assert.Equal(AttemptRules.MaxPerDay, (await RowsAsync(userId)).Count);
    }

    [Fact]
    public async Task Old_rows_of_the_learner_are_forgotten()
    {
        var words = await MakeWordsAsync(1);
        var (client, userId, _, _) = await api.NewUserAsync();
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.WordAttempts.Add(new WordAttempt { UserId = userId, WordId = words[0], Game = "FindMe", Correct = false, At = DateTime.UtcNow.AddDays(-(AttemptRules.KeepDays + 2)) });
            db.WordAttempts.Add(new WordAttempt { UserId = userId, WordId = words[0], Game = "FindMe", Correct = false, At = DateTime.UtcNow.AddDays(-5) });
            await db.SaveChangesAsync();
        }
        await PostAsync(client, new AttemptItem { WordId = words[0], Game = "Phrase", Correct = true });

        var rows = await RowsAsync(userId);
        Assert.Equal(2, rows.Count);
        Assert.DoesNotContain(rows, r => r.At < DateTime.UtcNow.AddDays(-AttemptRules.KeepDays));
    }

    [Fact]
    public async Task A_teacher_keeps_no_log()
    {
        var words = await MakeWordsAsync(1);
        var (client, userId, _, _) = await api.NewUserAsync(UserRole.Teacher);
        var response = await PostAsync(client, new AttemptItem { WordId = words[0], Game = "FindMe", Correct = false });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await RowsAsync(userId));
    }

    [Fact]
    public async Task Deleting_the_account_deletes_the_log()
    {
        var words = await MakeWordsAsync(1);
        var (client, userId, _, _) = await api.NewUserAsync();
        await PostAsync(client, new AttemptItem { WordId = words[0], Game = "FindMe", Correct = false });
        Assert.Single(await RowsAsync(userId));

        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.Where(u => u.UserId == userId).ExecuteDeleteAsync();
        }
        Assert.Empty(await RowsAsync(userId));
    }

    [Fact]
    public async Task The_adviser_names_the_words_the_learner_got_wrong()
    {
        var words = await MakeWordsAsync(4);
        var (client, userId, _, _) = await api.NewUserAsync();
        string[] names;
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserId == userId);
            user.Plan = Plans.Gold;
            user.PlanUntil = DateTime.UtcNow.AddDays(30);
            db.UsersWords.AddRange(words.Select(id => new UsersWord { UserId = userId, WordId = id, RepeatingCount = 9 }));
            await db.SaveChangesAsync();
            names = await db.Words.Where(w => words.Contains(w.WordId)).OrderBy(w => w.WordId).Select(w => w.WordName).ToArrayAsync();
        }
        // word 0: three mistakes, word 1: one mistake, words 2 and 3: only right answers
        await PostAsync(client,
            new AttemptItem { WordId = words[0], Game = "FindMe", Correct = false }, new AttemptItem { WordId = words[0], Game = "Phrase", Correct = false },
            new AttemptItem { WordId = words[0], Game = "Steps", Correct = false }, new AttemptItem { WordId = words[1], Game = "FindMe", Correct = false },
            new AttemptItem { WordId = words[2], Game = "FindMe", Correct = true }, new AttemptItem { WordId = words[3], Game = "FindMe", Correct = true });

        var reply = await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = AdvisorIntents.Repeat });
        var answer = (await reply.Content.ReadFromJsonAsync<AdvisorAnswerDto>())!;
        var item = answer.Items.Single();
        Assert.Equal(AdvisorCodes.MistakeWords, item.Code);
        Assert.Equal([names[0], names[1]], item.Words);               // the worst first; words answered right are not in the list
    }
}

// The client side of the log: answers gather and go in batches; nonsense is not even collected.
public class AttemptLogTests
{
    private class CountingHandler : HttpMessageHandler
    {
        public List<AttemptsRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                var body = (await request.Content.ReadFromJsonAsync<AttemptsRequest>(cancellationToken))!;
                lock (Requests) Requests.Add(body);
            }
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }

    private class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw new HttpRequestException("no network");
    }

    private static (AttemptLog Log, CountingHandler Handler) Make()
    {
        var handler = new CountingHandler();
        return (new AttemptLog(new LpApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") })), handler);
    }

    [Fact]
    public async Task A_few_answers_wait_for_the_flush_and_go_together()
    {
        var (log, handler) = Make();
        log.Record(1, "FindMe", true);
        log.Record(2, "FindMe", false);
        log.Record(3, "Steps", false);
        Assert.Empty(handler.Requests);                    // nothing yet: the game does not wait for the network

        await log.FlushAsync();
        var request = Assert.Single(handler.Requests);
        Assert.Equal(3, request.Attempts.Count);
        Assert.False(request.Attempts[1].Correct);

        await log.FlushAsync();                             // nothing left: no second request
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task A_full_batch_goes_at_once()
    {
        var (log, handler) = Make();
        for (var i = 1; i <= 15; i++) log.Record(i, "Sequence", i % 2 == 0);
        for (var i = 0; i < 100 && handler.Requests.Count == 0; i++) await Task.Delay(20);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(15, request.Attempts.Count);
    }

    [Fact]
    public async Task Nonsense_is_not_collected_and_an_unreachable_server_is_silent()
    {
        var (log, handler) = Make();
        log.Record(0, "FindMe", true);
        log.Record(5, "Chess", true);
        await log.FlushAsync();
        Assert.Empty(handler.Requests);

        var broken = new AttemptLog(new LpApiClient(new HttpClient(new ThrowingHandler()) { BaseAddress = new Uri("http://localhost/") }));
        broken.Record(1, "FindMe", true);
        await broken.FlushAsync();                          // must not throw
    }
}

public class AdvisorMistakeRulesTests
{
    private static AdvisorFacts Facts(string[] mistakes, string[]? weak = null, int learned = 120) => new()
    {
        LearnedWords = learned, GoalWords = 10, TodayWords = 10, GoalMetToday = true, Streak = 3, DaysAway = 0, WeekWords = 40, PrevWeekWords = 40,
        CurrentBook = 1, BookPercent = 10, NextSubjectNumber = 0, PlacementBook = 1, WeakWords = weak ?? [], MistakeWords = mistakes,
    };

    [Fact]
    public void Words_the_learner_got_wrong_come_before_the_words_practised_least()
    {
        var advice = AdvisorRules.Advise(Facts(["cat", "dog", "milk"], weak: ["a", "b", "c", "d"]));
        var item = Assert.Single(advice, a => a.Code is AdvisorCodes.MistakeWords or AdvisorCodes.RepeatWords);
        Assert.Equal(AdvisorCodes.MistakeWords, item.Code);
        Assert.Equal(["cat", "dog", "milk"], item.Words);
    }

    [Fact]
    public void One_mistake_is_not_enough_for_a_card_and_the_old_rule_takes_over()
    {
        var advice = AdvisorRules.Advise(Facts(["cat"], weak: ["a", "b", "c", "d"]));
        Assert.Contains(AdvisorCodes.RepeatWords, advice.Select(a => a.Code));
        Assert.DoesNotContain(AdvisorCodes.MistakeWords, advice.Select(a => a.Code));
    }

    [Fact]
    public void The_repeat_question_answers_with_the_mistakes_first()
    {
        var answer = AdvisorRules.Answer(AdvisorIntents.Repeat, Facts(["cat", "dog"]), 1);
        Assert.Equal(AdvisorCodes.MistakeWords, answer.Items.Single().Code);
    }
}
