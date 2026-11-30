using Jumbo.Shared.Dtos;

namespace Jumbo.Shared;

/// <summary>What the adviser knows about one learner, taken from the database by the server. Plain numbers, so the rules below need no database.</summary>
public class AdvisorFacts
{
    public int LearnedWords { get; init; }
    public int TotalWords { get; init; }
    public int CoursePercent { get; init; }

    public int GoalWords { get; init; } = 10;
    public int TodayWords { get; init; }
    public bool GoalMetToday { get; init; }
    public int Streak { get; init; }
    public bool StreakAtRisk { get; init; }
    public int FreezeCount { get; init; }

    /// <summary>Days since the last day with a learned word (0 = today); null = never.</summary>
    public int? DaysAway { get; init; }
    public int WeekWords { get; init; }              // the last 7 days including today
    public int PrevWeekWords { get; init; }          // the 7 days before them
    public int GoalDaysOfWeek { get; init; }         // days of the last 7 on which the goal was met

    public int CurrentBook { get; init; } = 1;
    public int BookPercent { get; init; }
    public int NextSubjectNumber { get; init; }      // the first topic of the book not finished (0 = none)
    public int NextSubjectId { get; init; }

    /// <summary>The learned words that were practised least, the weakest first (study language).</summary>
    public IReadOnlyList<string> WeakWords { get; init; } = [];

    /// <summary>The words answered wrong most often in the last 30 days (from the answer log), the worst first; empty when the log has nothing yet.</summary>
    public IReadOnlyList<string> MistakeWords { get; init; } = [];

    /// <summary>The book the level test recommends; null = the test was never taken.</summary>
    public int? PlacementBook { get; init; }
}

/// <summary>
/// The rules of the adviser: from the facts about a learner to a short list of advice, the most useful first. Written as rules on purpose
/// (readable, testable, and the learner's data never leaves our server); the understanding of what the learner typed is the job of the
/// intent model (Jumbo.Api AdvisorIntentModel).
/// </summary>
public static class AdvisorRules
{
    public const int MaxItems = 3;
    public const int WeakWordsToShow = 5;
    public const int TipCount = 4;

    // A learner counts as "away" after this many days without a word.
    private const int AwayDays = 3;

    private static readonly int[] Goals = [5, 10, 20];

    private record Ranked(int Priority, AdviceDto Advice);

    private static AdviceDto A(string code, int n = 0, int n2 = 0) => new() { Code = code, N = n, N2 = n2 };

    /// <summary>The advice for the home page: at most <see cref="MaxItems"/>, the most useful first; never empty.</summary>
    public static List<AdviceDto> Advise(AdvisorFacts f)
    {
        var all = new List<Ranked>();

        if (f.LearnedWords == 0)
        {
            all.Add(new(1, NextTopicOrWelcome(f)));
            if (f.PlacementBook is null) all.Add(new(2, A(AdvisorCodes.LevelTest)));
            return Take(all);
        }

        var today = TodayItem(f);
        if (today is not null) all.Add(new(today.Value.Priority, today.Value.Advice));

        if (f.BookPercent is >= 80 and < 100) all.Add(new(5, A(AdvisorCodes.BookAlmost, f.BookPercent, f.CurrentBook)));
        if (Repeat(f) is { } repeat) all.Add(new(repeat.Code == AdvisorCodes.MistakeWords ? 5 : 6, repeat));
        if (f.PlacementBook is { } pb && pb > f.CurrentBook) all.Add(new(6, A(AdvisorCodes.PlacementBook, pb, f.CurrentBook)));
        if (NextTopic(f) is { } next) all.Add(new(7, next));
        if (Week(f) is { } week) all.Add(new(8, week));
        if (f.GoalDaysOfWeek >= 6 && NextGoal(f.GoalWords) is { } bigger) all.Add(new(9, A(AdvisorCodes.RaiseGoal, f.GoalDaysOfWeek, bigger)));
        if (f.PlacementBook is null && f.LearnedWords >= 30) all.Add(new(10, A(AdvisorCodes.LevelTest)));

        return all.Count == 0 ? [A(AdvisorCodes.Praise, f.LearnedWords)] : Take(all);
    }

    /// <summary>The answer to a question the learner asked (an intent of <see cref="AdvisorIntents"/>). <paramref name="dayOfYear"/> picks the tip.</summary>
    public static AdvisorAnswerDto Answer(string intent, AdvisorFacts f, int dayOfYear)
    {
        var answer = new AdvisorAnswerDto { Intent = intent, Suggestions = [.. AdvisorIntents.Buttons] };
        switch (intent)
        {
            case AdvisorIntents.Greeting:
                answer.Items = Advise(f).Take(2).ToList();
                break;
            case AdvisorIntents.Thanks:
                break;
            case AdvisorIntents.Plan:
                answer.Items = Plan(f);
                break;
            case AdvisorIntents.Repeat:
                answer.Items = [Repeat(f) ?? A(f.LearnedWords == 0 ? AdvisorCodes.Welcome : AdvisorCodes.Praise, f.LearnedWords)];
                break;
            case AdvisorIntents.Progress:
                answer.Items = Progress(f);
                break;
            case AdvisorIntents.Streak:
                answer.Items = [f.Streak > 0 ? A(AdvisorCodes.Streak, f.Streak, f.FreezeCount) : TodayItem(f)?.Advice ?? NextTopicOrWelcome(f)];
                if (f.StreakAtRisk) answer.Items.Add(A(AdvisorCodes.StreakRisk, f.Streak));
                break;
            case AdvisorIntents.Next:
                answer.Items = [NextTopic(f) ?? (f.LearnedWords == 0 ? NextTopicOrWelcome(f) : A(AdvisorCodes.Praise, f.LearnedWords))];
                break;
            case AdvisorIntents.Tips:
                answer.Items = [A(AdvisorCodes.Tip, Math.Abs(dayOfYear) % TipCount + 1)];
                break;
            default:
                answer.Intent = AdvisorIntents.Unknown;
                break;
        }
        return answer;
    }

    // What to do today: the state of the goal, then the next topic and the words to repeat.
    private static List<AdviceDto> Plan(AdvisorFacts f)
    {
        if (f.LearnedWords == 0) return [NextTopicOrWelcome(f)];
        var items = new List<AdviceDto>();
        if (TodayItem(f) is { } t) items.Add(t.Advice);
        if (Repeat(f) is { } r) items.Add(r);
        if (NextTopic(f) is { } n) items.Add(n);
        return items.Count == 0 ? [A(AdvisorCodes.Praise, f.LearnedWords)] : items.Take(MaxItems).ToList();
    }

    private static List<AdviceDto> Progress(AdvisorFacts f)
    {
        if (f.LearnedWords == 0) return [NextTopicOrWelcome(f)];
        var items = new List<AdviceDto> { A(AdvisorCodes.Progress, f.LearnedWords, f.CoursePercent) };
        if (Week(f) is { } w) items.Add(w);
        if (f.BookPercent is >= 80 and < 100) items.Add(A(AdvisorCodes.BookAlmost, f.BookPercent, f.CurrentBook));
        return items;
    }

    // The state of today's goal. Away for days and a streak at risk speak first, then the goal.
    private static (int Priority, AdviceDto Advice)? TodayItem(AdvisorFacts f)
    {
        if (f.DaysAway is { } away && away >= AwayDays) return (1, A(AdvisorCodes.Comeback, away));
        if (f.GoalMetToday) return (5, A(AdvisorCodes.GoalDone, f.Streak));
        if (f.StreakAtRisk) return (2, A(AdvisorCodes.StreakRisk, f.Streak));
        if (f.TodayWords > 0) return (3, A(AdvisorCodes.GoalClose, Math.Max(f.GoalWords - f.TodayWords, 1)));
        return (4, A(AdvisorCodes.GoalStart, f.GoalWords));
    }

    // The words to go back to: the ones the learner got wrong (the answer log) come first, then the ones practised least.
    private static AdviceDto? Repeat(AdvisorFacts f)
    {
        if (f.LearnedWords > 0 && f.MistakeWords.Count >= 2)
        {
            var wrong = f.MistakeWords.Take(WeakWordsToShow).ToList();
            return new AdviceDto { Code = AdvisorCodes.MistakeWords, N = wrong.Count, Words = wrong };
        }
        if (f.LearnedWords < 10 || f.WeakWords.Count < 3) return null;
        var words = f.WeakWords.Take(WeakWordsToShow).ToList();
        return new AdviceDto { Code = AdvisorCodes.RepeatWords, N = words.Count, Words = words };
    }

    private static AdviceDto? NextTopic(AdvisorFacts f) => f.NextSubjectNumber <= 0 ? null
        : new AdviceDto { Code = AdvisorCodes.NextTopic, N = f.CurrentBook, SubjectNumber = f.NextSubjectNumber, SubjectId = f.NextSubjectId };

    private static AdviceDto NextTopicOrWelcome(AdvisorFacts f) => f.NextSubjectNumber <= 0 ? A(AdvisorCodes.Welcome)
        : new AdviceDto { Code = AdvisorCodes.Welcome, N = f.CurrentBook, SubjectNumber = f.NextSubjectNumber, SubjectId = f.NextSubjectId };

    // More than a fifth up (or at least two fifths down, from a week that had something) is worth a word; small changes are not.
    private static AdviceDto? Week(AdvisorFacts f)
    {
        if (f.PrevWeekWords <= 0) return null;
        if (f.WeekWords * 5 >= f.PrevWeekWords * 6) return A(AdvisorCodes.WeekUp, f.WeekWords, f.PrevWeekWords);
        if (f.PrevWeekWords >= 10 && f.WeekWords * 5 <= f.PrevWeekWords * 3) return A(AdvisorCodes.WeekDown, f.WeekWords, f.PrevWeekWords);
        return null;
    }

    private static int? NextGoal(int goal)
    {
        var i = Array.IndexOf(Goals, goal);
        return i >= 0 && i < Goals.Length - 1 ? Goals[i + 1] : null;
    }

    private static List<AdviceDto> Take(List<Ranked> all) => all.OrderBy(r => r.Priority).Take(MaxItems).Select(r => r.Advice).ToList();
}
