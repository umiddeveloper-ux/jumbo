using Jumbo.Api.Auth;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Controllers;

[ApiController]
[Route("api/words")]
public class WordsController(AppDbContext db, SeedDataService seedDataService, ICurrentUserService currentUser, IConfiguration config) : ControllerBase
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    // The Turkish alphabet (29 letters); its upper case of i / ı is I-with-dot / I, which the invariant culture does not know
    private const string TurkishAlphabet = "ABCÇDEFGĞHIİJKLMNOÖPRSŞTUÜVYZ";
    private const int TurkishLanguageId = 4;
    internal static string FirstLetter(string word, int languageId)
    {
        if (string.IsNullOrEmpty(word)) return string.Empty;
        var c = word[0];
        if (languageId == TurkishLanguageId) return c switch { 'i' => "İ", 'ı' => "I", _ => char.ToUpperInvariant(c).ToString() };
        return c.ToString().ToUpper();
    }

    // The word and the sentence of pictures that have no Words row in that language: the words of the Turkish edition that are not in the English
    // books (see WordTranslation). The answers below use it when the Words table has nothing for a picture.
    private async Task<Dictionary<int, WordTranslation>> ExtraTranslationsAsync(IEnumerable<int> svgIds, int languageId)
    {
        var ids = svgIds.Distinct().ToList();
        if (ids.Count == 0) return [];
        return await db.WordTranslations.AsNoTracking().Where(t => t.LanguageId == languageId && ids.Contains(t.SvgImageId)).ToDictionaryAsync(t => t.SvgImageId);
    }

    [HttpGet]
    public async Task<ActionResult<List<Word>>> GetPaged([FromQuery] string? filterText, [FromQuery] int page, [FromQuery] int pageSize, [FromQuery] int languageId)
    {
        var query = db.Words.AsNoTracking().Where(w => w.LanguageId == languageId);

        // The words are numbered like in the printed books (1..4700, the same number in every language): typing a
        // number ("16", "#16", "№16") finds that word of the book.
        var numberText = filterText?.Trim().TrimStart('#', '№', 'N', 'n', ' ');
        if (!string.IsNullOrEmpty(numberText) && numberText.All(char.IsAsciiDigit) && numberText.Length <= 5)
        {
            var number = int.Parse(numberText);
            return await query.Where(w => w.WordNumber == number).OrderBy(w => w.WordId)
                .Skip(page * pageSize).Take(pageSize).ToListAsync();
        }

        if (!string.IsNullOrWhiteSpace(filterText))
        {
            var filter = filterText.ToLower();
            query = query.Where(w => w.WordName.ToLower().Contains(filter));
        }

        return await query.OrderBy(w => w.WordName).ThenBy(w => w.WordId)
            .Skip(page * pageSize).Take(pageSize).ToListAsync();
    }

    [HttpGet("count")]
    public async Task<ActionResult<int>> GetCount([FromQuery] int languageId) =>
        await db.Words.AsNoTracking().CountAsync(w => w.LanguageId == languageId);

    [HttpGet("by-letter")]
    public async Task<ActionResult<List<Word>>> GetByLetter([FromQuery] string letter, [FromQuery] int languageId, [FromQuery] int count)
    {
        if (languageId == TurkishLanguageId)
        {
            // done here: the database does not know that the upper case of "i" is "İ" in Turkish
            var turkish = await db.Words.AsNoTracking().Where(w => w.LanguageId == languageId).ToListAsync();
            return turkish.Where(w => FirstLetter(w.WordName, languageId) == letter.Trim()).Take(count).ToList();
        }
        var upper = letter.ToUpper();
        return await db.Words.AsNoTracking()
            .Where(w => w.LanguageId == languageId && w.WordName.ToUpper().StartsWith(upper))
            .Take(count)
            .ToListAsync();
    }

    [HttpGet("by-subject")]
    public async Task<ActionResult<List<Word>>> GetBySubject([FromQuery] int subjectId, [FromQuery] int languageId, [FromQuery] int count = 12)
    {
        return await db.Words.AsNoTracking()
            .Where(w => w.SubjectId == subjectId && w.LanguageId == languageId)
            .Take(count)
            .ToListAsync();
    }

    // A random sample from every topic of a book (the check that opens the next book).
    [HttpGet("by-book")]
    public async Task<ActionResult<List<Word>>> GetByBook([FromQuery] int bookNumber, [FromQuery] int languageId, [FromQuery] int count = 12, [FromQuery] bool withExample = false)
    {
        count = Math.Clamp(count, 1, 60);
        var subjectIds = db.Subjects.AsNoTracking().Where(s => s.BookId == bookNumber).Select(s => s.SubjectId);
        // withExample: only words that have an example sentence of two words or more (the game "Build the phrase")
        return await db.Words.AsNoTracking()
            .Where(w => subjectIds.Contains(w.SubjectId) && w.LanguageId == languageId && (!withExample || (w.Example != null && w.Example.Contains(" "))))
            .OrderBy(_ => EF.Functions.Random())
            .Take(count)
            .ToListAsync();
    }

    // The words of a topic with their translation and picture in one answer: a game used to ask for them one by one (about 30 requests).
    [HttpGet("by-subject/cards")]
    public async Task<ActionResult<List<WordCardDto>>> GetCardsBySubject([FromQuery] int subjectId, [FromQuery] int languageId, [FromQuery] int translationLanguageId,
        [FromQuery] bool withSvg = true)
    {
        // withSvg=false (the apps that show the picture files, app build 43+): the text of a picture that has a file is not sent; the old apps do not ask and get it as before
        var omitSvg = !withSvg || config.GetValue<bool>("Pictures:OmitSvg");
        var cards = await (
            from w in db.Words.AsNoTracking().Where(w => w.SubjectId == subjectId && w.LanguageId == languageId)
            join t in db.Words.AsNoTracking().Where(x => x.LanguageId == translationLanguageId) on w.SvgImageId equals t.SvgImageId into translations
            from t in translations.DefaultIfEmpty()
            join s in db.SvgImages.AsNoTracking() on w.SvgImageId equals s.SvgImageId into pictures
            from s in pictures.DefaultIfEmpty()
            orderby w.WordNumber, w.WordId
            select new WordCardDto
            {
                WordId = w.WordId,
                SubjectId = w.SubjectId,
                SvgImageId = w.SvgImageId,
                WordName = w.WordName,
                Example = w.Example,
                TranslationWordId = t == null ? 0 : t.WordId,
                TranslationWord = t == null ? null : t.WordName,
                TranslationExample = t == null ? null : t.Example,
                // Pictures:OmitSvg: a picture that has a file is not sent as text (for clients that use ImageUrl; the old apps need the text)
                Svg = s == null ? string.Empty : (omitSvg && s.ImageFile != null ? string.Empty : s.SVG),
                ImageUrl = s == null || s.ImageFile == null ? null : Jumbo.Shared.PictureFiles.UrlPrefix + s.ImageFile
            }).ToListAsync();

        var missing = cards.Where(c => c.TranslationWord is null).Select(c => c.SvgImageId).ToList();
        if (missing.Count > 0)
        {
            var extra = await ExtraTranslationsAsync(missing, translationLanguageId);
            foreach (var c in cards.Where(c => c.TranslationWord is null && extra.ContainsKey(c.SvgImageId)))
            {
                c.TranslationWord = extra[c.SvgImageId].WordName;
                c.TranslationExample = extra[c.SvgImageId].Example;
            }
        }
        return cards;
    }

    [HttpGet("by-subject/all")]
    public async Task<ActionResult<List<Word>>> GetAllBySubject([FromQuery] int subjectId, [FromQuery] int languageId)
    {
        var words = await db.Words.AsNoTracking()
            .Where(w => w.SubjectId == subjectId && w.LanguageId == languageId)
            .ToListAsync();

        if (words.Count == 0)
        {
            await seedDataService.FixSubjectWordsAsync(subjectId);
            words = await db.Words.AsNoTracking()
                .Where(w => w.SubjectId == subjectId && w.LanguageId == languageId)
                .ToListAsync();
        }

        return words;
    }

    [HttpGet("by-svg")]
    public async Task<ActionResult<Word>> GetBySvg([FromQuery] int svgImageId, [FromQuery] int languageId)
    {
        var word = await db.Words.AsNoTracking().SingleOrDefaultAsync(w => w.SvgImageId == svgImageId && w.LanguageId == languageId);
        if (word is not null) return word;
        var extra = await db.WordTranslations.AsNoTracking().SingleOrDefaultAsync(t => t.SvgImageId == svgImageId && t.LanguageId == languageId);
        return extra is null ? NotFound() : new Word
        {
            SvgImageId = svgImageId, LanguageId = languageId, WordName = extra.WordName, Example = extra.Example,
            FirstSymbol = extra.WordName.Length > 0 ? extra.WordName[..1].ToUpperInvariant() : string.Empty
        };
    }

    // The words of an exam. The free exam needs no team; an exam by a teacher's code asks for the team on the exam page
    // (its result is what feeds the team's report).
    [HttpGet("exam")]
    [RequireAccessToken]
    public async Task<ActionResult<List<ExamWordItem>>> GetExamWords(
        [FromQuery] int bookNumber, [FromQuery] int studyLanguageId,
        [FromQuery] int transLanguageId, [FromQuery] int count)
    {
        var subjectIds = await db.Subjects.AsNoTracking()
            .Where(s => s.BookId == bookNumber)
            .Select(s => s.SubjectId)
            .ToListAsync();

        var studyWords = await db.Words.AsNoTracking()
            .Where(w => subjectIds.Contains(w.SubjectId) && w.LanguageId == studyLanguageId)
            .ToListAsync();

        if (studyWords.Count == 0)
            return new List<ExamWordItem>();

        var svgIds = studyWords.Select(w => w.SvgImageId).ToList();
        var translations = await db.Words.AsNoTracking()
            .Where(w => svgIds.Contains(w.SvgImageId) && w.LanguageId == transLanguageId)
            .ToDictionaryAsync(w => w.SvgImageId, w => w.WordName);
        foreach (var (svg, extra) in await ExtraTranslationsAsync(svgIds.Where(i => !translations.ContainsKey(i)), transLanguageId))
            translations[svg] = extra.WordName;

        var picked = studyWords
            .Where(w => translations.ContainsKey(w.SvgImageId))
            .OrderBy(_ => Random.Shared.Next())
            .Take(count)
            .ToList();

        // Words that mean the same ("bye" / "goodbye" -> "до свидания") are right answers for each other.
        var pickedMeanings = picked.Select(w => Jumbo.Shared.WordMatch.Normalize(translations[w.SvgImageId])).Distinct().ToList();
        var sameMeaning = (await db.Words.AsNoTracking()
            .Where(w => w.LanguageId == transLanguageId && pickedMeanings.Contains(w.WordName.ToLower()))
            .Select(w => new { w.SvgImageId, w.WordName })
            .ToListAsync())
            .GroupBy(x => Jumbo.Shared.WordMatch.Normalize(x.WordName))
            .ToDictionary(g => g.Key, g => g.Select(x => x.SvgImageId).Distinct().ToList());
        var meaningSvgIds = sameMeaning.Values.SelectMany(x => x).Distinct().ToList();
        var namesBySvg = (await db.Words.AsNoTracking()
            .Where(w => w.LanguageId == studyLanguageId && meaningSvgIds.Contains(w.SvgImageId))
            .Select(w => new { w.SvgImageId, w.WordName })
            .ToListAsync())
            .GroupBy(x => x.SvgImageId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.WordName).ToList());

        // the synonyms the admin entered for these cards
        var pickedIds = picked.Select(w => w.WordId).ToList();
        var entered = (await db.WordSynonyms.AsNoTracking().Where(s => pickedIds.Contains(s.WordId)).Select(s => new { s.WordId, s.Text }).ToListAsync())
            .ToLookup(s => s.WordId, s => s.Text);

        return picked
            .Select(w => new ExamWordItem
            {
                WordId = w.WordId,
                SvgImageId = w.SvgImageId,
                StudyWord = w.WordName,
                TranslationWord = translations[w.SvgImageId],
                AlternativeWords = sameMeaning.TryGetValue(Jumbo.Shared.WordMatch.Normalize(translations[w.SvgImageId]), out var svgs)
                    ? svgs.SelectMany(id => namesBySvg.GetValueOrDefault(id) ?? [])
                        .Where(n => !string.Equals(n, w.WordName, StringComparison.OrdinalIgnoreCase)).Distinct().ToList()
                    : new List<string>()
            })
            .Select(item =>
            {
                foreach (var text in entered[item.WordId])
                    if (!item.AlternativeWords.Any(a => string.Equals(a, text, StringComparison.OrdinalIgnoreCase)) && !string.Equals(text, item.StudyWord, StringComparison.OrdinalIgnoreCase))
                        item.AlternativeWords.Add(text);
                return item;
            })
            .ToList();
    }

    [HttpGet("test-level")]
    public async Task<ActionResult<List<ExamWordItem>>> GetTestLevelWords(
        [FromQuery] int studyLanguageId, [FromQuery] int transLanguageId, [FromQuery] int count)
    {
        var studyWords = await db.Words.AsNoTracking()
            .Where(w => w.LanguageId == studyLanguageId)
            .ToListAsync();

        if (studyWords.Count == 0)
            return new List<ExamWordItem>();

        var svgIds = studyWords.Select(w => w.SvgImageId).ToList();
        var translations = await db.Words.AsNoTracking()
            .Where(w => svgIds.Contains(w.SvgImageId) && w.LanguageId == transLanguageId)
            .ToDictionaryAsync(w => w.SvgImageId, w => w.WordName);
        foreach (var (svg, extra) in await ExtraTranslationsAsync(svgIds.Where(i => !translations.ContainsKey(i)), transLanguageId))
            translations[svg] = extra.WordName;

        var items = studyWords
            .Where(w => translations.ContainsKey(w.SvgImageId))
            .Select(w => new ExamWordItem
            {
                WordId = w.WordId,
                SvgImageId = w.SvgImageId,
                StudyWord = w.WordName,
                TranslationWord = translations[w.SvgImageId]
            })
            .OrderBy(_ => Random.Shared.Next())
            .Take(count)
            .ToList();

        // the synonyms the admin entered for these cards
        var itemIds = items.Select(w => w.WordId).ToList();
        var entered = (await db.WordSynonyms.AsNoTracking().Where(sy => itemIds.Contains(sy.WordId)).Select(sy => new { sy.WordId, sy.Text }).ToListAsync())
            .ToLookup(sy => sy.WordId, sy => sy.Text);
        foreach (var item in items) item.AlternativeWords.AddRange(entered[item.WordId]);
        return items;
    }

    [HttpGet("alphabet-progress")]
    [RequireAccessToken]
    public async Task<ActionResult<List<LetterItem>>> GetAlphabetProgress([FromQuery] int studyLanguageId)
    {
        var userId = (await currentUser.GetUserIdAsync())!.Value;

        var allWords = await db.Words.AsNoTracking()
            .Where(w => w.LanguageId == studyLanguageId)
            .ToListAsync();

        var repLookup = await db.UsersWords.AsNoTracking()
            .Where(uw => uw.UserId == userId)
            .ToDictionaryAsync(uw => uw.WordId, uw => uw.RepeatingCount);

        var list = new List<LetterItem>();
        foreach (var ch in studyLanguageId == TurkishLanguageId ? TurkishAlphabet : Alphabet)
        {
            var letter = ch.ToString();
            var letterWords = allWords.Where(w => !string.IsNullOrEmpty(w.WordName) && FirstLetter(w.WordName, studyLanguageId) == letter).ToList();
            var total = letterWords.Count;

            int level;
            if (total == 0 || !letterWords.Any(w => repLookup.ContainsKey(w.WordId)))
            {
                level = -1;
            }
            else
            {
                var minRepeat = letterWords.Min(w => repLookup.TryGetValue(w.WordId, out var cnt) ? cnt : 0);
                level = minRepeat >= 3 ? 3 : minRepeat >= 2 ? 2 : minRepeat >= 1 ? 1 : 0;
            }

            var encounteredCount = total == 0 ? 0 : letterWords.Count(w => repLookup.ContainsKey(w.WordId));

            list.Add(new LetterItem
            {
                Letter = letter,
                TotalCount = total,
                LearnedCount = encounteredCount,
                RepetitionLevel = level
            });
        }

        return list;
    }
}
