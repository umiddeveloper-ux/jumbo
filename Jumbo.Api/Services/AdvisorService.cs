using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

// The adviser of the Gold version: takes what the server already knows about a learner (the numbers of the home page, the days of the last two
// weeks, the words practised least, the level test) and hands them to the rules (Jumbo.Shared.AdvisorRules). Nothing leaves the server. Only reads.
public class AdvisorService(AppDbContext db, LearningSummaryService summary, DailyProgressService daily)
{
    /// <summary>The learned words with this many practices or fewer are candidates for "repeat".</summary>
    public const int WeakUpToRepeats = 2;

    /// <summary>The mistakes of this many last days count for the advice.</summary>
    public const int MistakeDays = 30;

    // null for anybody but a learner (teachers, directors and the admin have no course of their own)
    public async Task<AdvisorFacts?> BuildFactsAsync(int userId)
    {
        var course = await summary.BuildAsync(userId);
        if (course is null) return null;

        var dayProgress = await daily.GetAsync(userId);
        var today = DailyProgressService.Today;
        var from = today.AddDays(-13);
        var days = await db.UserDailyProgresses.AsNoTracking()
            .Where(p => p.UserId == userId && p.Date >= from && p.Date <= today)
            .Select(p => new { p.Date, p.WordsCount, p.GoalMet }).ToListAsync();

        var week = days.Where(d => d.Date > today.AddDays(-7)).ToList();
        var before = days.Where(d => d.Date <= today.AddDays(-7)).ToList();

        // the last day with a learned word, also older than two weeks
        var lastActive = await db.UserDailyProgresses.AsNoTracking()
            .Where(p => p.UserId == userId && p.WordsCount > 0).MaxAsync(p => (DateOnly?)p.Date);

        var book = await BookProgress.CurrentBookAsync(db, userId);
        var (nextNumber, nextId) = await NextTopicAsync(userId, book);

        var placement = await db.PlacementAttempts.AsNoTracking()
            .Where(a => a.UserId == userId).OrderByDescending(a => a.TakenAt).Select(a => (int?)a.RecommendedBook).FirstOrDefaultAsync();

        return new AdvisorFacts
        {
            LearnedWords = course.LearnedWords,
            TotalWords = course.TotalWords,
            CoursePercent = course.CoursePercent,
            GoalWords = dayProgress.GoalWords,
            TodayWords = dayProgress.TodayWords,
            GoalMetToday = dayProgress.GoalMetToday,
            Streak = dayProgress.Streak,
            StreakAtRisk = dayProgress.StreakAtRisk,
            FreezeCount = dayProgress.FreezeCount,
            DaysAway = lastActive is { } last ? Math.Max(today.DayNumber - last.DayNumber, 0) : null,
            WeekWords = week.Sum(d => d.WordsCount),
            PrevWeekWords = before.Sum(d => d.WordsCount),
            GoalDaysOfWeek = week.Count(d => d.GoalMet),
            CurrentBook = book,
            BookPercent = course.BookPercent,
            NextSubjectNumber = nextNumber,
            NextSubjectId = nextId,
            WeakWords = await WeakWordsAsync(userId, course.StudyLanguageId),
            MistakeWords = await MistakeWordsAsync(userId, course.StudyLanguageId),
            PlacementBook = placement,
        };
    }

    // The first topic of the book (by its number) that is not finished; (0, 0) when the whole book is done or has no topics.
    private async Task<(int Number, int Id)> NextTopicAsync(int userId, int book)
    {
        var topics = await db.Subjects.AsNoTracking().Where(s => s.BookId == book)
            .OrderBy(s => s.SequenceNumber).Select(s => new { s.SubjectId, s.SequenceNumber }).ToListAsync();
        if (topics.Count == 0) return (0, 0);

        var ids = topics.Select(t => t.SubjectId).ToList();
        var course = await CourseLanguage.OfAsync(db, userId);
        var won = (await db.UserSubjectProgresses.AsNoTracking().Where(p => p.UserId == userId && p.StudyLanguageId == course && ids.Contains(p.SubjectId)).ToListAsync())
            .Where(p => p.AllWon).Select(p => p.SubjectId).ToHashSet();
        var next = topics.FirstOrDefault(t => !won.Contains(t.SubjectId));
        return next is null ? (0, 0) : (next.SequenceNumber, next.SubjectId);
    }

    // The words the learner answered wrong most often in the last 30 days (the answer log), the worst first.
    private async Task<List<string>> MistakeWordsAsync(int userId, int languageId)
    {
        var since = DateTime.UtcNow.AddDays(-MistakeDays);
        return await (from a in db.WordAttempts.AsNoTracking()
                      join w in db.Words.AsNoTracking() on a.WordId equals w.WordId
                      where a.UserId == userId && !a.Correct && a.At >= since && w.LanguageId == languageId
                      group w by new { w.WordId, w.WordName } into g
                      orderby g.Count() descending, g.Key.WordId
                      select g.Key.WordName).Take(AdvisorRules.WeakWordsToShow).ToListAsync();
    }

    // The words of the study language the learner has practised least: they fade first.
    private async Task<List<string>> WeakWordsAsync(int userId, int languageId) =>
        await (from uw in db.UsersWords.AsNoTracking()
               join w in db.Words.AsNoTracking() on uw.WordId equals w.WordId
               where uw.UserId == userId && w.LanguageId == languageId && uw.RepeatingCount <= WeakUpToRepeats
               orderby uw.RepeatingCount, uw.UsersWordId
               select w.WordName).Take(AdvisorRules.WeakWordsToShow).ToListAsync();
}
