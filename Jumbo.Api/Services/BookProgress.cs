using Jumbo.Api.Data;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

// Which books a learner may open and which one they are in (shared by api/progress/books/unlocked, current-book and the welcome summary).
public static class BookProgress
{
    // The books the learner may open: book 1 and every book opened by passing the 3-step check over the previous one (a row in user_book_unlocks;
    // the migration StrictBookUnlocks wrote those rows for everybody who had already played in the farther books before the check existed).
    public static async Task<List<int>> UnlockedAsync(AppDbContext db, int userId)
    {
        // every study language is a course of its own: the books opened in English stay closed in Russian
        var course = await CourseLanguage.OfAsync(db, userId);
        var open = (await db.UserBookUnlocks.AsNoTracking().Where(u => u.UserId == userId && u.StudyLanguageId == course).Select(u => u.BookNumber).ToListAsync()).ToHashSet();
        open.Add(1);
        return open.OrderBy(b => b).ToList();
    }

    // The book the learner is in: the first open book that still has a topic with a game not won (the last open one when all are won).
    public static async Task<int> CurrentBookAsync(AppDbContext db, int userId) => (await CurrentBooksAsync(db, [userId]))[userId];

    // The same for many learners at once (the leaderboard): a fixed number of queries, whatever the number of learners. One rule for both.
    public static async Task<Dictionary<int, int>> CurrentBooksAsync(AppDbContext db, IReadOnlyCollection<int> userIds)
    {
        var result = new Dictionary<int, int>();
        if (userIds.Count == 0) return result;

        var unlocks = (await db.UserBookUnlocks.AsNoTracking().Where(u => userIds.Contains(u.UserId)).InStudiedCourse(db)
            .Select(u => new { u.UserId, u.BookNumber }).ToListAsync()).ToLookup(u => u.UserId, u => u.BookNumber);
        var topics = await db.Subjects.AsNoTracking().OrderBy(s => s.BookId).ThenBy(s => s.SequenceNumber)
            .Select(s => new { s.SubjectId, s.BookId }).ToListAsync();
        var wonRows = (await db.UserSubjectProgresses.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId) && p.FindMeWon && p.ListenWon && (p.PhraseWon || (p.SequenceWon && p.StepsWon)))
            .InStudiedCourse(db)
            .Select(p => new { p.UserId, p.SubjectId }).ToListAsync()).ToLookup(p => p.UserId, p => p.SubjectId);

        foreach (var userId in userIds.Distinct())
        {
            var open = unlocks[userId].ToHashSet();
            open.Add(1);

            var won = wonRows[userId].ToHashSet();
            var next = topics.FirstOrDefault(t => open.Contains(t.BookId) && !won.Contains(t.SubjectId));
            result[userId] = next?.BookId ?? open.Max();
        }
        return result;
    }
}
