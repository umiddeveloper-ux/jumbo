using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

// The answer log: what the games report (word, game, right or wrong). The server decides the time, drops what makes no sense (an unknown game,
// a word that does not exist), caps a flood (AttemptRules.MaxPerDay in 24 hours) and forgets old rows (AttemptRules.KeepDays). A failure here
// must never reach the learner: the controller answers 204 whatever happened to the log.
public class WordAttemptService(AppDbContext db, TimeProvider clock)
{
    public async Task<int> RecordAsync(int userId, IEnumerable<AttemptItem> items)
    {
        var batch = items.Where(i => i is not null && i.WordId > 0 && AttemptRules.IsGame(i.Game)).Take(AttemptRules.MaxPerRequest).ToList();
        if (batch.Count == 0) return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        var last24h = await db.WordAttempts.CountAsync(a => a.UserId == userId && a.At >= now.AddHours(-24));
        var room = AttemptRules.MaxPerDay - last24h;
        if (room <= 0) return 0;
        batch = batch.Take(room).ToList();

        var ids = batch.Select(i => i.WordId).Distinct().ToList();
        var known = (await db.Words.AsNoTracking().Where(w => ids.Contains(w.WordId)).Select(w => w.WordId).ToListAsync()).ToHashSet();
        var rows = batch.Where(i => known.Contains(i.WordId))
            .Select(i => new WordAttempt { UserId = userId, WordId = i.WordId, Game = i.Game, Correct = i.Correct, At = now }).ToList();
        if (rows.Count == 0) return 0;

        db.WordAttempts.AddRange(rows);
        await db.SaveChangesAsync();

        // the old rows of this learner go (the index is on user and time)
        await db.WordAttempts.Where(a => a.UserId == userId && a.At < now.AddDays(-AttemptRules.KeepDays)).ExecuteDeleteAsync();
        return rows.Count;
    }
}
