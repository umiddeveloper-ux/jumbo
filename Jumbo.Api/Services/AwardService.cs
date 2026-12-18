using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

/// <summary>
/// Gives a learner the awards they have earned. The awards are the rows of the seed file in its order (the same in every language,
/// the rows of one award share the picture): 0 = "You started learning" (the star: no longer given or shown, the row stays so the order of the others does not move), 1..14 = "Book N: Completed", 15..19 = the levels A1, A2, B1, B2, C1.
/// An award is stored once per learner, on the English row; the other languages find it by the picture.
/// It is checked whenever the client asks for the new awards, so no game has to know about awards.
/// </summary>
public class AwardService(AppDbContext db)
{
    private const int EnglishLanguageId = 1;
    private const int BookAwards = 14;                     // "Book 1..14: Completed" (the edition has 10 books, the rest come later)

    // The LP an award pays: 0 = "You started learning", 1..14 = a book, 15..19 = a level.
    public static int BonusOf(int index) => index == 0 ? 20 : index <= BookAwards ? 100 : 300;

    /// <summary>The first award of the seed ("You started learning", the star) is withdrawn: nobody gets it and no list shows it. Its row stays in the table because the others are found by their place.</summary>
    public const int WithdrawnIndex = 0;

    private static readonly string[] LevelFiles = ["a1", "a2", "b1", "b2", "c1"];      // the pictures of the levels: /frames/level-a1.svg ... (made by tools/gen-level-badges.mjs; level-c2.svg waits for its award)

    /// <summary>The id of the picture of the withdrawn award: the other languages and the clients find an award by its picture.</summary>
    public async Task<int?> WithdrawnSvgIdAsync()
        => await db.Awards.AsNoTracking().Where(a => a.LanguageId == EnglishLanguageId).OrderBy(a => a.AwardId).Skip(WithdrawnIndex).Select(a => (int?)a.SvgImageId).FirstOrDefaultAsync();

    /// <summary>The picture of an award as a file of the site: "Book N: Completed" (index 1..14) has the frame of its book with the number (/frames/award-NN.svg), a level (15..19) has its badge (/frames/level-a1.svg ...).</summary>
    public static string? ImageUrlOf(int index)
        => index is >= 1 and <= BookAwards ? $"/frames/award-{index:00}.svg"
         : index - BookAwards - 1 is >= 0 and var l && l < LevelFiles.Length ? $"/frames/level-{LevelFiles[l]}.svg" : null;

    /// <summary>The place of each award in the seed order (the same in every language: the rows of one award share the picture), by the id of the picture.</summary>
    public async Task<Dictionary<int, int>> IndexBySvgAsync()
    {
        var order = await db.Awards.AsNoTracking().Where(a => a.LanguageId == EnglishLanguageId).OrderBy(a => a.AwardId).Select(a => a.SvgImageId).ToListAsync();
        var map = new Dictionary<int, int>();
        for (var i = 0; i < order.Count; i++) map.TryAdd(order[i], i);
        return map;
    }

    // A level is mastered when all the books of it are completed (see LanguageLevels).
    private static readonly (int FirstBook, int LastBook)[] LevelBooks = [(1, 3), (4, 6), (7, 10), (11, 14), (15, 15)];

    /// <summary>The frame of the avatar of each learner: the number (1..14) of the last "Book N: Completed" award they have earned; 0 (or missing) = no award yet, no frame.
    /// An award is stored on its English row, so the place of the row in the seed order is the number of the book.</summary>
    public async Task<Dictionary<int, int>> FrameBooksAsync(IReadOnlyCollection<int> userIds)
        => (await BookAwardsAsync(userIds)).ToDictionary(x => x.Key, x => x.Value.Max());

    /// <summary>The frame of each learner in the leaderboard of ONE course: the last "Book N: Completed" award they hold whose book is also finished in that course
    /// (the awards are common to all the courses, the books are not: a book finished in English gives no frame in the Russian leaderboard).</summary>
    public async Task<Dictionary<int, int>> FrameBooksAsync(IReadOnlyCollection<int> userIds, int course)
    {
        var result = new Dictionary<int, int>();
        var held = await BookAwardsAsync(userIds);
        if (held.Count == 0) return result;

        var holders = held.Keys.ToList();
        var won = (await db.UserSubjectProgresses.AsNoTracking()
            .Where(p => holders.Contains(p.UserId) && p.StudyLanguageId == course && p.FindMeWon && p.ListenWon && (p.PhraseWon || (p.SequenceWon && p.StepsWon)))
            .Select(p => new { p.UserId, p.SubjectId }).ToListAsync()).ToLookup(p => p.UserId, p => p.SubjectId);
        var topics = (await db.Subjects.AsNoTracking().Select(s => new { s.SubjectId, s.BookId }).ToListAsync())
            .GroupBy(s => s.BookId).ToDictionary(g => g.Key, g => g.Select(s => s.SubjectId).ToList());

        foreach (var (userId, books) in held)
        {
            var done = won[userId].ToHashSet();
            var finished = books.Where(b => topics.TryGetValue(b, out var ids) && ids.All(done.Contains)).ToList();
            if (finished.Count > 0) result[userId] = finished.Max();
        }
        return result;
    }

    /// <summary>The numbers (1..14) of the "Book N: Completed" awards each learner has earned (a learner without any is missing).</summary>
    public async Task<Dictionary<int, List<int>>> BookAwardsAsync(IReadOnlyCollection<int> userIds)
    {
        var result = new Dictionary<int, List<int>>();
        if (userIds.Count == 0) return result;
        var order = await db.Awards.AsNoTracking().Where(a => a.LanguageId == EnglishLanguageId).OrderBy(a => a.AwardId).Select(a => a.AwardId).ToListAsync();
        var bookOf = new Dictionary<int, int>();
        for (var i = 1; i <= BookAwards && i < order.Count; i++) bookOf[order[i]] = i;
        if (bookOf.Count == 0) return result;
        var ids = bookOf.Keys.ToList();
        var rows = await db.UserAwards.AsNoTracking().Where(ua => userIds.Contains(ua.UserId) && ids.Contains(ua.AwardsId)).Select(ua => new { ua.UserId, ua.AwardsId }).ToListAsync();
        foreach (var r in rows)
        {
            if (!result.TryGetValue(r.UserId, out var list)) result[r.UserId] = list = [];
            list.Add(bookOf[r.AwardsId]);
        }
        return result;
    }

    /// <summary>Awards the learner has earned and does not have yet are written down.</summary>
    public async Task EvaluateAsync(int userId)
    {
        // the awards in the order of the seed file
        var awards = await db.Awards.AsNoTracking().Where(a => a.LanguageId == EnglishLanguageId).OrderBy(a => a.AwardId).ToListAsync();
        if (awards.Count == 0) return;

        var has = (await db.UserAwards.AsNoTracking().Where(ua => ua.UserId == userId).Select(ua => ua.AwardsId).ToListAsync()).ToHashSet();
        if (awards.Count > WithdrawnIndex) has.Add(awards[WithdrawnIndex].AwardId);        // the withdrawn one is never missing
        if (has.Count >= awards.Count) return;

        // the books finished in the course the learner studies now (an award, once earned, stays whatever language they study next)
        var course = await CourseLanguage.OfAsync(db, userId);
        var progress = await db.UserSubjectProgresses.AsNoTracking().Where(p => p.UserId == userId && p.StudyLanguageId == course).ToListAsync();
        var done = progress.Where(p => p.PartsDone >= UserSubjectProgress.Parts).Select(p => p.SubjectId).ToHashSet();

        var subjects = await db.Subjects.AsNoTracking().Select(s => new { s.SubjectId, s.BookId }).ToListAsync();
        var bookDone = new HashSet<int>();
        foreach (var g in subjects.GroupBy(s => s.BookId))
            if (g.Any() && g.All(s => done.Contains(s.SubjectId))) bookDone.Add(g.Key);

        var earned = new List<int>();
        for (int b = 1; b <= BookAwards; b++)
            if (bookDone.Contains(b)) earned.Add(b);
        for (int l = 0; l < LevelBooks.Length; l++)
        {
            var (first, last) = LevelBooks[l];
            if (Enumerable.Range(first, last - first + 1).All(bookDone.Contains)) earned.Add(1 + BookAwards + l);
        }

        var now = DateTime.UtcNow;
        int bonus = 0;
        foreach (var index in earned.Distinct())
        {
            if (index >= awards.Count || has.Contains(awards[index].AwardId)) continue;
            db.UserAwards.Add(new UserAwards { UserId = userId, AwardsId = awards[index].AwardId, AwardedAt = now });
            bonus += BonusOf(index);
        }
        if (bonus > 0)
        {
            // an award pays LP (the clients read them again when they show the pop-up)
            var user = await db.Users.SingleAsync(u => u.UserId == userId);
            user.LpPoints += bonus;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>The awards the learner has earned and has not been told about yet (each is returned once), in the language asked for.</summary>
    public async Task<List<AwardItem>> TakeNewAsync(int userId, int languageId)
    {
        await EvaluateAsync(userId);
        var awards = await db.Awards.AsNoTracking().Where(a => a.LanguageId == EnglishLanguageId).OrderBy(a => a.AwardId).ToListAsync();

        var fresh = await db.UserAwards.Where(ua => ua.UserId == userId && ua.NotifiedAt == null).ToListAsync();
        if (fresh.Count == 0) return [];

        // the withdrawn award (the star) is never told about: it is marked as told and left out
        var withdrawn = awards.Count > WithdrawnIndex ? awards[WithdrawnIndex].AwardId : -1;
        var hidden = fresh.Where(ua => ua.AwardsId == withdrawn).ToList();
        if (hidden.Count > 0)
        {
            var seen = DateTime.UtcNow;
            foreach (var ua in hidden) ua.NotifiedAt = seen;
            fresh = fresh.Except(hidden).ToList();
            await db.SaveChangesAsync();
            if (fresh.Count == 0) return [];
        }

        var bySvg = await (from ua in db.UserAwards.AsNoTracking()
                           where ua.UserId == userId && ua.NotifiedAt == null && ua.AwardsId != withdrawn
                           join a in db.Awards.AsNoTracking() on ua.AwardsId equals a.AwardId
                           select a.SvgImageId).ToListAsync();
        var shown = await db.Awards.AsNoTracking().Where(a => a.LanguageId == languageId && bySvg.Contains(a.SvgImageId)).OrderBy(a => a.AwardId).ToListAsync();
        var svgLookup = await db.SvgImages.AsNoTracking().Where(s => bySvg.Contains(s.SvgImageId)).ToDictionaryAsync(s => s.SvgImageId, s => s.SVG);

        // what each of them paid
        var order = awards.Select((a, i) => (a.AwardId, a.SvgImageId, Index: i)).ToList();
        var bonusBySvg = new Dictionary<int, int>();
        foreach (var ua in fresh)
            if (order.FirstOrDefault(o => o.AwardId == ua.AwardsId) is { } o && o.AwardId != 0) bonusBySvg[o.SvgImageId] = BonusOf(o.Index);

        var now = DateTime.UtcNow;
        foreach (var ua in fresh) ua.NotifiedAt = now;
        await db.SaveChangesAsync();

        return shown.Select(a => new AwardItem
        {
            Title = a.AwardName,
            SvgImage = svgLookup.GetValueOrDefault(a.SvgImageId, string.Empty),
            IsAchieved = true,
            LpBonus = bonusBySvg.GetValueOrDefault(a.SvgImageId),
            ImageUrl = ImageUrlOf(order.FirstOrDefault(o => o.SvgImageId == a.SvgImageId) is { } oi ? oi.Index : -1)
        }).ToList();
    }
}
