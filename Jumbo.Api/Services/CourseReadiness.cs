using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

/// <summary>
/// Is a pair "study language + translation language" complete? The structure of a book never changes (10 books of 20 topics of 15 words, numbered
/// 1..3000 in every language); a language may put its own word with its own picture into a slot, and then it needs translations of that word.
/// A word without a translation silently drops out of the exams and games, so the pair is only ready when nothing is missing.
/// </summary>
public static class CourseReadiness
{
    public const int WordsPerTopic = 15;
    private const int Samples = 25;

    private sealed record Row(int WordId, int LanguageId, int SvgImageId, int SubjectId, int Number, string Name);

    public static async Task<List<PairReadinessDto>> ComputeAsync(AppDbContext db)
    {
        var words = await db.Words.AsNoTracking()
            .Select(w => new Row(w.WordId, w.LanguageId, w.SvgImageId, w.SubjectId, w.WordNumber, w.WordName)).ToListAsync();
        var languages = await db.Languages.AsNoTracking().OrderBy(l => l.LanguageId).ToListAsync();
        var subjects = await db.Subjects.AsNoTracking().ToDictionaryAsync(s => s.SubjectId, s => (s.BookId, s.SequenceNumber));
        var extras = (await db.WordTranslations.AsNoTracking().Select(t => new { t.LanguageId, t.SvgImageId }).ToListAsync())
            .Select(t => (t.LanguageId, t.SvgImageId)).ToHashSet();

        var byLanguage = words.GroupBy(w => w.LanguageId).ToDictionary(g => g.Key, g => g.ToList());
        var picturesOf = byLanguage.ToDictionary(kv => kv.Key, kv => kv.Value.Select(w => w.SvgImageId).ToHashSet());
        var baseId = languages.FirstOrDefault()?.LanguageId ?? 1;
        var baseBySlot = byLanguage.GetValueOrDefault(baseId)?.GroupBy(w => w.Number).ToDictionary(g => g.Key, g => g.First().SvgImageId) ?? [];

        var result = new List<PairReadinessDto>();
        foreach (var study in languages.Where(l => byLanguage.ContainsKey(l.LanguageId)))
        {
            var own = byLanguage[study.LanguageId];
            var wrong = subjects.OrderBy(s => s.Value.BookId).ThenBy(s => s.Value.SequenceNumber)
                .Select(s => (Subject: s, Count: own.Count(w => w.SubjectId == s.Key)))
                .Where(x => x.Count != WordsPerTopic)
                .Select(x => $"{x.Subject.Value.BookId}.{x.Subject.Value.SequenceNumber}: {x.Count}").ToList();
            var duplicates = own.GroupBy(w => w.Number).Count(g => g.Count() > 1);
            var ownPictures = own.Count(w => baseBySlot.TryGetValue(w.Number, out var svg) && svg != w.SvgImageId);

            foreach (var other in languages.Where(l => l.LanguageId != study.LanguageId && Languages.Course(l.LanguageId) != Languages.Course(study.LanguageId)))
            {
                var has = picturesOf.GetValueOrDefault(other.LanguageId) ?? [];
                var missing = own.Where(w => !has.Contains(w.SvgImageId) && !extras.Contains((other.LanguageId, w.SvgImageId))).OrderBy(w => w.Number).ToList();
                result.Add(new PairReadinessDto
                {
                    StudyLanguageId = study.LanguageId, StudyName = study.Name,
                    TranslationLanguageId = other.LanguageId, TranslationName = other.Name,
                    Words = own.Count, Topics = subjects.Count,
                    WrongTopics = wrong, DuplicateNumbers = duplicates, OwnPictures = ownPictures,
                    MissingTranslations = missing.Count,
                    MissingSamples = missing.Take(Samples).Select(w => new SlotRefDto
                    {
                        WordId = w.WordId, Number = w.Number, Word = w.Name,
                        Book = subjects.GetValueOrDefault(w.SubjectId).BookId, Topic = subjects.GetValueOrDefault(w.SubjectId).SequenceNumber
                    }).ToList()
                });
            }
        }
        return result;
    }
}
