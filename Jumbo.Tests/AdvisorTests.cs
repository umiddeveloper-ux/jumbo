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

// The rules of the adviser (no database: plain facts in, advice out).
public class AdvisorRulesTests
{
    private static AdvisorFacts Learner(
        int learned = 120, int goal = 10, int today = 0, bool met = false, int streak = 0, bool risk = false, int? away = 0,
        int week = 40, int prev = 40, int goalDays = 3, int book = 1, int bookPercent = 30, int nextNumber = 5, int nextId = 50,
        string[]? weak = null, int? placement = 1) => new()
    {
        LearnedWords = learned, TotalWords = 3000, CoursePercent = 4, GoalWords = goal, TodayWords = today, GoalMetToday = met, Streak = streak,
        StreakAtRisk = risk, DaysAway = away, WeekWords = week, PrevWeekWords = prev, GoalDaysOfWeek = goalDays, CurrentBook = book,
        BookPercent = bookPercent, NextSubjectNumber = nextNumber, NextSubjectId = nextId, WeakWords = weak ?? [], PlacementBook = placement,
    };

    private static string[] Codes(IEnumerable<AdviceDto> items) => items.Select(i => i.Code).ToArray();

    [Fact]
    public void Somebody_who_has_not_started_is_sent_to_the_first_topic_and_to_the_level_test()
    {
        var advice = AdvisorRules.Advise(Learner(learned: 0, away: null, placement: null, nextNumber: 1, nextId: 7, week: 0, prev: 0));
        Assert.Equal([AdvisorCodes.Welcome, AdvisorCodes.LevelTest], Codes(advice));
        Assert.Equal(1, advice[0].SubjectNumber);
        Assert.Equal(7, advice[0].SubjectId);
    }

    [Fact]
    public void Days_away_speak_first()
    {
        var advice = AdvisorRules.Advise(Learner(away: 5, streak: 0));
        Assert.Equal(AdvisorCodes.Comeback, advice[0].Code);
        Assert.Equal(5, advice[0].N);
    }

    [Fact]
    public void A_streak_that_ends_today_is_called_out()
    {
        var advice = AdvisorRules.Advise(Learner(streak: 6, risk: true, away: 1));
        Assert.Equal(AdvisorCodes.StreakRisk, advice[0].Code);
        Assert.Equal(6, advice[0].N);
        Assert.DoesNotContain(AdvisorCodes.GoalStart, Codes(advice));      // one voice about today, not two
    }

    [Fact]
    public void The_goal_of_today_is_told_in_its_three_states()
    {
        var start = AdvisorRules.Advise(Learner(goal: 10, today: 0, away: 0));
        Assert.Equal(AdvisorCodes.GoalStart, start[0].Code);
        Assert.Equal(10, start[0].N);

        var close = AdvisorRules.Advise(Learner(goal: 10, today: 7));
        Assert.Equal(AdvisorCodes.GoalClose, close[0].Code);
        Assert.Equal(3, close[0].N);

        var done = AdvisorRules.Advise(Learner(goal: 10, today: 10, met: true, streak: 4));
        Assert.Contains(AdvisorCodes.GoalDone, Codes(done));
        Assert.Equal(4, done.Single(a => a.Code == AdvisorCodes.GoalDone).N);
    }

    [Fact]
    public void Repeat_needs_enough_learned_words_and_enough_weak_ones()
    {
        string[] weak = ["apple", "cat", "dog", "milk", "house", "tree"];
        var many = AdvisorRules.Advise(Learner(weak: weak, today: 10, met: true));
        var repeat = many.Single(a => a.Code == AdvisorCodes.RepeatWords);
        Assert.Equal(AdvisorRules.WeakWordsToShow, repeat.Words.Count);
        Assert.Equal("apple", repeat.Words[0]);                             // the weakest first

        Assert.DoesNotContain(AdvisorCodes.RepeatWords, Codes(AdvisorRules.Advise(Learner(weak: ["a", "b"], today: 10, met: true))));       // two is not worth a card
        Assert.DoesNotContain(AdvisorCodes.RepeatWords, Codes(AdvisorRules.Advise(Learner(learned: 8, weak: weak))));                       // a beginner has nothing to repeat yet
    }

    [Theory]
    [InlineData(60, 40, AdvisorCodes.WeekUp)]        // 50 % more
    [InlineData(48, 40, AdvisorCodes.WeekUp)]        // exactly a fifth more
    [InlineData(47, 40, null)]                       // a small change is not news
    [InlineData(40, 40, null)]
    [InlineData(24, 40, AdvisorCodes.WeekDown)]      // two fifths less
    [InlineData(25, 40, null)]
    [InlineData(0, 4, null)]                         // a quiet week before does not make a fall
    [InlineData(10, 0, null)]                        // nothing to compare with
    public void The_week_is_mentioned_only_when_it_changed_a_lot(int week, int previous, string? expected)
    {
        var codes = Codes(AdvisorRules.Advise(Learner(week: week, prev: previous, today: 10, met: true, bookPercent: 10, placement: 1)));
        if (expected is null) Assert.DoesNotContain(codes, c => c is AdvisorCodes.WeekUp or AdvisorCodes.WeekDown);
        else Assert.Contains(expected, codes);
    }

    [Theory]
    [InlineData(5, 10, true)]
    [InlineData(10, 20, true)]
    [InlineData(20, 0, false)]                       // nothing bigger than 20
    public void A_bigger_goal_is_offered_after_a_week_of_met_goals(int goal, int bigger, bool offered)
    {
        var item = AdvisorRules.Advise(Learner(goal: goal, goalDays: 7, today: goal, met: true, bookPercent: 10, nextNumber: 0, week: 40, prev: 40, placement: 1))
            .SingleOrDefault(a => a.Code == AdvisorCodes.RaiseGoal);
        Assert.Equal(offered, item is not null);
        if (offered) Assert.Equal(bigger, item!.N2);
    }

    [Fact]
    public void Never_more_than_three_and_never_nothing()
    {
        // everything at once
        var busy = AdvisorRules.Advise(Learner(streak: 6, risk: true, away: 1, week: 100, prev: 40, goalDays: 7, bookPercent: 90, weak: ["a", "b", "c", "d"], placement: 3));
        Assert.Equal(AdvisorRules.MaxItems, busy.Count);

        // nothing to say: the book is done, the week is as the one before, the test was taken
        var quiet = AdvisorRules.Advise(Learner(today: 10, met: true, nextNumber: 0, bookPercent: 100, goalDays: 2, placement: 1));
        Assert.NotEmpty(quiet);
    }

    [Fact]
    public void A_book_that_is_nearly_done_is_cheered_and_the_level_test_can_send_the_learner_ahead()
    {
        var codes = Codes(AdvisorRules.Advise(Learner(today: 10, met: true, bookPercent: 85, placement: 3, book: 1, week: 40, prev: 40, nextNumber: 0)));
        Assert.Contains(AdvisorCodes.BookAlmost, codes);
        Assert.Contains(AdvisorCodes.PlacementBook, codes);
    }

    [Fact]
    public void The_level_test_is_suggested_once_the_learner_has_enough_words_and_never_took_it()
    {
        Assert.Contains(AdvisorCodes.LevelTest, Codes(AdvisorRules.Advise(Learner(learned: 60, placement: null, today: 10, met: true, nextNumber: 0, bookPercent: 10))));
        Assert.DoesNotContain(AdvisorCodes.LevelTest, Codes(AdvisorRules.Advise(Learner(learned: 20, placement: null, today: 10, met: true, nextNumber: 0, bookPercent: 10))));
    }

    [Theory]
    [InlineData(AdvisorIntents.Plan)]
    [InlineData(AdvisorIntents.Repeat)]
    [InlineData(AdvisorIntents.Progress)]
    [InlineData(AdvisorIntents.Streak)]
    [InlineData(AdvisorIntents.Next)]
    [InlineData(AdvisorIntents.Tips)]
    [InlineData(AdvisorIntents.Greeting)]
    public void Every_intent_gets_an_answer_with_something_in_it(string intent)
    {
        foreach (var facts in new[] { Learner(), Learner(learned: 0, away: null, placement: null), Learner(weak: ["a", "b", "c"], streak: 3) })
        {
            var answer = AdvisorRules.Answer(intent, facts, dayOfYear: 100);
            Assert.Equal(intent, answer.Intent);
            Assert.NotEmpty(answer.Items);
            Assert.NotEmpty(answer.Suggestions);
        }
    }

    [Fact]
    public void Thanks_gets_no_advice_and_an_unknown_question_gets_the_buttons()
    {
        Assert.Empty(AdvisorRules.Answer(AdvisorIntents.Thanks, Learner(), 1).Items);
        var unknown = AdvisorRules.Answer("something else", Learner(), 1);
        Assert.Equal(AdvisorIntents.Unknown, unknown.Intent);
        Assert.Empty(unknown.Items);
        Assert.Equal(AdvisorIntents.Buttons, unknown.Suggestions);
    }

    [Fact]
    public void The_tip_changes_with_the_day_and_stays_in_the_four_there_are()
    {
        var tips = Enumerable.Range(1, 8).Select(d => AdvisorRules.Answer(AdvisorIntents.Tips, Learner(), d).Items.Single().N).ToList();
        Assert.All(tips, n => Assert.InRange(n, 1, AdvisorRules.TipCount));
        Assert.Equal(AdvisorRules.TipCount, tips.Distinct().Count());
    }
}

// What a learner types: the ML.NET model. The questions here were never in the training data (AdvisorTrainingData).
public class AdvisorIntentModelTests
{
    private static readonly AdvisorIntentModel Model = new();

    [Theory]
    // Russian
    [InlineData("Привет, Джумбо!", AdvisorIntents.Greeting)]
    [InlineData("Огромное спасибо тебе", AdvisorIntents.Thanks)]
    [InlineData("Чем мне заняться сегодня?", AdvisorIntents.Plan)]
    [InlineData("Какие слова мне стоит повторить?", AdvisorIntents.Repeat)]
    [InlineData("Как мои успехи?", AdvisorIntents.Progress)]
    [InlineData("Сколько дней у меня серия?", AdvisorIntents.Streak)]
    [InlineData("Какая тема следующая?", AdvisorIntents.Next)]
    [InlineData("Подскажи, как лучше запоминать слова", AdvisorIntents.Tips)]
    // English
    [InlineData("Hello Jumbo, how are you", AdvisorIntents.Greeting)]
    [InlineData("Thank you very much", AdvisorIntents.Thanks)]
    [InlineData("What should I do today?", AdvisorIntents.Plan)]
    [InlineData("Which words should I repeat?", AdvisorIntents.Repeat)]
    [InlineData("How is my progress going?", AdvisorIntents.Progress)]
    [InlineData("How long is my streak?", AdvisorIntents.Streak)]
    [InlineData("Which topic is next?", AdvisorIntents.Next)]
    [InlineData("Any advice on learning faster?", AdvisorIntents.Tips)]
    // Uzbek (the endings change, the stems stay)
    [InlineData("Salom, Jumbo", AdvisorIntents.Greeting)]
    [InlineData("Katta rahmat sizga", AdvisorIntents.Thanks)]
    [InlineData("Bugun nima qilishim kerak?", AdvisorIntents.Plan)]
    [InlineData("Qaysi so'zlarni takrorlashim kerak?", AdvisorIntents.Repeat)]
    [InlineData("Mening natijalarim qanday?", AdvisorIntents.Progress)]
    [InlineData("Seriyam necha kun bo'ldi?", AdvisorIntents.Streak)]
    [InlineData("Keyingi mavzu nima?", AdvisorIntents.Next)]
    [InlineData("So'zlarni yaxshiroq eslab qolish uchun maslahat bering", AdvisorIntents.Tips)]
    // Turkish
    [InlineData("Merhaba Jumbo", AdvisorIntents.Greeting)]
    [InlineData("Çok teşekkür ederim", AdvisorIntents.Thanks)]
    [InlineData("Bugün ne yapmam gerekiyor?", AdvisorIntents.Plan)]
    [InlineData("Hangi kelimeleri tekrar etmeliyim?", AdvisorIntents.Repeat)]
    [InlineData("İlerlemem nasıl gidiyor?", AdvisorIntents.Progress)]
    [InlineData("Serim kaç gün oldu?", AdvisorIntents.Streak)]
    [InlineData("Sıradaki konu hangisi?", AdvisorIntents.Next)]
    [InlineData("Kelimeleri hatırlamak için bir tavsiye ver", AdvisorIntents.Tips)]
    public void A_question_is_understood_in_all_four_languages(string question, string expected)
        => Assert.Equal(expected, Model.Classify(question).Intent);

    [Theory]
    [InlineData("Какой курс доллара сегодня")]
    [InlineData("Who won the football match yesterday")]
    [InlineData("Qayerda eng yaxshi restoran bor")]
    [InlineData("Kedim neden miyavlıyor")]
    [InlineData("asdkjh qwe")]
    [InlineData("")]
    [InlineData("   ")]
    public void Something_else_is_not_understood(string question) => Assert.Equal(AdvisorIntents.Unknown, Model.Classify(question).Intent);

    [Fact]
    public void The_text_is_normalized_the_same_way_for_training_and_questions()
    {
        Assert.Equal("qaysi so'zlarni takrorlay", AdvisorIntentModel.Normalize("  Qaysi SO’ZLARNI takrorlay?!  "));
        Assert.Equal("", AdvisorIntentModel.Normalize(null));
        Assert.Equal("привет мир", AdvisorIntentModel.Normalize("Привет,   мир!!!"));
    }

    [Fact]
    public void Every_training_phrase_is_understood_as_its_own_intent()
    {
        var wrong = AdvisorTrainingData.Rows.Where(r => Model.Classify(r.Text).Intent != r.Intent).Select(r => r.Text).ToList();
        Assert.True(wrong.Count <= AdvisorTrainingData.Rows.Count / 50, "not understood: " + string.Join(" | ", wrong));
    }
}

// The endpoints: Gold only, learners only, the numbers come from the real data of the learner.
[Collection("subjects")]
public class AdvisorApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task MakeGoldAsync(int userId, bool inForce = true)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(u => u.UserId == userId);
        user.Plan = Plans.Gold;
        user.PlanUntil = DateTime.UtcNow.AddDays(inForce ? 30 : -1);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Without_a_token_there_is_no_adviser()
    {
        var response = await api.CreateClient().GetAsync("/api/advisor/advice");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_free_version_and_silver_are_told_that_gold_is_needed()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        var free = await client.GetAsync("/api/advisor/advice");
        Assert.Equal(HttpStatusCode.Forbidden, free.StatusCode);
        Assert.Contains("PLAN_REQUIRED", await free.Content.ReadAsStringAsync());

        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserId == userId);
            user.Plan = Plans.Silver;
            user.PlanUntil = DateTime.UtcNow.AddDays(30);
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/advisor/advice")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = "hi" })).StatusCode);
    }

    [Fact]
    public async Task Gold_that_has_run_out_is_not_gold()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        await MakeGoldAsync(userId, inForce: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/advisor/advice")).StatusCode);
    }

    [Fact]
    public async Task A_teacher_has_no_course_so_there_is_nothing_to_advise()
    {
        var (client, userId, _, _) = await api.NewUserAsync(UserRole.Teacher);
        await MakeGoldAsync(userId);
        Assert.Equal(HttpStatusCode.NoContent, (await client.GetAsync("/api/advisor/advice")).StatusCode);
    }

    [Fact]
    public async Task A_gold_learner_who_has_not_started_is_welcomed()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        await MakeGoldAsync(userId);

        var advice = (await client.GetFromJsonAsync<AdvisorAdviceDto>("/api/advisor/advice"))!;
        Assert.NotEmpty(advice.Items);
        Assert.InRange(advice.Items.Count, 1, AdvisorRules.MaxItems);
        Assert.Equal(AdvisorCodes.Welcome, advice.Items[0].Code);
    }

    [Fact]
    public async Task The_advice_follows_what_the_learner_did()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        await MakeGoldAsync(userId);

        // 12 words learned, three of them practised once, nothing today, the last day with words was 5 days ago
        List<int> wordIds;
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
            db.SvgImages.Add(picture);
            await db.SaveChangesAsync();
            var subject = new Subject { BookId = 1, SubjectName = $"advisor-{Guid.NewGuid():N}"[..20], SvgImageId = picture.SvgImageId, SequenceNumber = 1 };
            db.Subjects.Add(subject);
            await db.SaveChangesAsync();
            var words = Enumerable.Range(0, 12).Select(i => new Word { SubjectId = subject.SubjectId, LanguageId = 1, SvgImageId = picture.SvgImageId, WordName = $"adv{i}", FirstSymbol = "A", WordNumber = i + 1 }).ToList();
            db.Words.AddRange(words);
            await db.SaveChangesAsync();
            wordIds = words.Select(w => w.WordId).ToList();
            db.UsersWords.AddRange(wordIds.Select((id, i) => new UsersWord { UserId = userId, WordId = id, RepeatingCount = i < 3 ? 1 : 9 }));
            db.UserDailyProgresses.Add(new UserDailyProgress { UserId = userId, Date = DailyProgressService.Today.AddDays(-5), WordsCount = 12 });
            await db.SaveChangesAsync();
        }

        var advice = (await client.GetFromJsonAsync<AdvisorAdviceDto>("/api/advisor/advice"))!;
        Assert.Equal(AdvisorCodes.Comeback, advice.Items[0].Code);
        Assert.Equal(5, advice.Items[0].N);

        var repeat = (await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = "Какие слова мне повторить?" })).Content;
        var answer = (await repeat.ReadFromJsonAsync<AdvisorAnswerDto>())!;
        Assert.Equal(AdvisorIntents.Repeat, answer.Intent);
        var item = answer.Items.Single();
        Assert.Equal(AdvisorCodes.RepeatWords, item.Code);
        Assert.Equal(3, item.N);
        Assert.All(item.Words, w => Assert.StartsWith("adv", w));
    }

    [Fact]
    public async Task The_chat_takes_a_typed_question_or_the_name_of_a_button()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        await MakeGoldAsync(userId);

        var typed = (await (await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = "Bugun nima qilaman?" })).Content.ReadFromJsonAsync<AdvisorAnswerDto>())!;
        Assert.Equal(AdvisorIntents.Plan, typed.Intent);

        var button = (await (await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = AdvisorIntents.Tips })).Content.ReadFromJsonAsync<AdvisorAnswerDto>())!;
        Assert.Equal(AdvisorIntents.Tips, button.Intent);
        Assert.Equal(AdvisorCodes.Tip, button.Items.Single().Code);

        var nonsense = (await (await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = "qwerty zxcv" })).Content.ReadFromJsonAsync<AdvisorAnswerDto>())!;
        Assert.Equal(AdvisorIntents.Unknown, nonsense.Intent);
        Assert.Equal(AdvisorIntents.Buttons, nonsense.Suggestions);
    }

    [Fact]
    public async Task A_question_that_is_too_long_is_refused()
    {
        var (client, userId, _, _) = await api.NewUserAsync();
        await MakeGoldAsync(userId);
        var response = await client.PostAsJsonAsync("/api/advisor/ask", new AdvisorAskRequest { Text = new string('a', AdvisorCodes.MaxQuestionLength + 1) });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

// The words of the adviser: every advice code and every chat button has a text in all four languages of the site, and the numbers fit in.
public class AdvisorTextsTests
{
    private static string ResourcesDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JumboWeb", "JumboWeb", "Resources", "AppResources.resx"))) dir = dir.Parent;
        return dir is null ? throw new FileNotFoundException("AppResources.resx") : Path.Combine(dir.FullName, "JumboWeb", "JumboWeb", "Resources");
    }

    private static Dictionary<string, string> Load(string file) =>
        System.Xml.Linq.XDocument.Load(Path.Combine(ResourcesDir(), file)).Root!.Elements("data")
            .ToDictionary(e => (string)e.Attribute("name")!, e => (string)e.Element("value")!);

    public static IEnumerable<object[]> Languages() => [["AppResources.resx"], ["AppResources.ru.resx"], ["AppResources.uz.resx"], ["AppResources.tr.resx"]];

    private static IEnumerable<AdviceDto> EveryAdvice()
    {
        var codes = typeof(AdvisorCodes).GetFields().Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!);
        foreach (var code in codes)
        {
            yield return new AdviceDto { Code = code, N = 7, N2 = 3, Words = ["apple", "cat", "dog"], SubjectNumber = 4, SubjectId = 40 };
            yield return new AdviceDto { Code = code, N = 0, N2 = 0 };      // the shapes with no number (welcome, goal_done)
        }
        for (var tip = 1; tip <= AdvisorRules.TipCount; tip++) yield return new AdviceDto { Code = AdvisorCodes.Tip, N = tip };
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_advice_has_a_sentence_in_every_language(string file)
    {
        var texts = Load(file);
        foreach (var advice in EveryAdvice())
        {
            var sentence = AdvisorTexts.Format(advice, key => texts.TryGetValue(key, out var t) ? t : throw new Xunit.Sdk.XunitException($"{file}: no text for {key}"));
            if (advice.Code == AdvisorCodes.Tip && advice.N == 0) continue;
            Assert.False(string.IsNullOrWhiteSpace(sentence), $"{file}: {advice.Code}");
            Assert.DoesNotContain("{", sentence);
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void The_chat_has_all_its_labels_in_every_language(string file)
    {
        var texts = Load(file);
        var keys = AdvisorIntents.Buttons.Select(AdvisorTexts.IntentKey)
            .Concat(AdvisorIntents.All.Select(AdvisorTexts.Lead).OfType<string>())
            .Concat(["Advisor_Title", "Advisor_Ask", "Advisor_Placeholder", "Advisor_Send", "Advisor_Close", "Advisor_Error", "Advisor_Teaser", "Advisor_TeaserLink"]);
        foreach (var key in keys) Assert.True(texts.TryGetValue(key, out var text) && text.Length > 0, $"{file}: {key}");
    }
}
