using Jumbo.Api.Auth;
using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Controllers;

// The slots of the books: a slot is a place (book, topic, number 1..15) that every language fills with its own word and picture.
// The Admin looks at the slots of all languages side by side, edits a word in place (its id and the learners' progress stay) and writes
// the translations of a word that has no word with the same picture in the other language.
[ApiController]
[Route("api/admin/slots")]
[RequireRole(UserRole.Admin)]
public class SlotsAdminController(AppDbContext db) : ControllerBase
{
    private const int MaxWord = 100;
    private const int MaxExample = 500;

    [HttpGet("readiness")]
    public async Task<List<PairReadinessDto>> Readiness() => await CourseReadiness.ComputeAsync(db);

    [HttpGet("subjects")]
    public async Task<List<SlotSubjectDto>> Subjects() =>
        await db.Subjects.AsNoTracking().OrderBy(s => s.BookId).ThenBy(s => s.SequenceNumber)
            .Select(s => new SlotSubjectDto { SubjectId = s.SubjectId, Book = s.BookId, Sequence = s.SequenceNumber, Name = s.SubjectName }).ToListAsync();

    [HttpGet("subject/{subjectId:int}")]
    public async Task<ActionResult<SlotTopicDto>> Topic(int subjectId)
    {
        var subject = await db.Subjects.AsNoTracking().SingleOrDefaultAsync(s => s.SubjectId == subjectId);
        if (subject is null) return NotFound();

        var words = await db.Words.AsNoTracking().Where(w => w.SubjectId == subjectId).OrderBy(w => w.WordNumber).ThenBy(w => w.LanguageId).ToListAsync();
        var languages = await db.Languages.AsNoTracking().OrderBy(l => l.LanguageId).ToListAsync();
        var svgIds = words.Select(w => w.SvgImageId).Distinct().ToList();

        // who else knows these pictures: words of other languages (anywhere in the books) and the extra translations
        var sameSvg = (await db.Words.AsNoTracking().Where(w => svgIds.Contains(w.SvgImageId)).Select(w => new { w.SvgImageId, w.LanguageId, w.WordName, w.Example }).ToListAsync())
            .ToLookup(w => w.SvgImageId);
        var extras = (await db.WordTranslations.AsNoTracking().Where(t => svgIds.Contains(t.SvgImageId)).ToListAsync()).ToLookup(t => t.SvgImageId);
        var files = await db.SvgImages.AsNoTracking().Where(s => svgIds.Contains(s.SvgImageId)).Select(s => new { s.SvgImageId, s.ImageFile }).ToDictionaryAsync(s => s.SvgImageId, s => s.ImageFile);

        var present = languages.Where(l => db.Words.Any(w => w.LanguageId == l.LanguageId)).ToList();
        var baseId = languages.FirstOrDefault()?.LanguageId ?? 1;
        var baseSvgBySlot = words.Where(w => w.LanguageId == baseId).GroupBy(w => w.WordNumber).ToDictionary(g => g.Key, g => g.First().SvgImageId);

        var slots = words.GroupBy(w => w.WordNumber).Select(g => new SlotDto
        {
            Number = g.Key,
            Cells = g.Select(w => new SlotCellDto
            {
                LanguageId = w.LanguageId, WordId = w.WordId, Word = w.WordName, Example = w.Example, SvgImageId = w.SvgImageId,
                ImageUrl = PictureFiles.UrlOf(files.GetValueOrDefault(w.SvgImageId)),
                OwnPicture = baseSvgBySlot.TryGetValue(g.Key, out var b) && b != w.SvgImageId,
                Translations = present.Where(l => l.LanguageId != w.LanguageId && Languages.Course(l.LanguageId) != Languages.Course(w.LanguageId)).Select(l =>
                {
                    var word = sameSvg[w.SvgImageId].FirstOrDefault(x => x.LanguageId == l.LanguageId);
                    if (word is not null) return new SlotTranslationDto { LanguageId = l.LanguageId, Kind = "word", Text = word.WordName, Example = word.Example };
                    var extra = extras[w.SvgImageId].FirstOrDefault(x => x.LanguageId == l.LanguageId);
                    return extra is not null
                        ? new SlotTranslationDto { LanguageId = l.LanguageId, Kind = "extra", Text = extra.WordName, Example = extra.Example }
                        : new SlotTranslationDto { LanguageId = l.LanguageId };
                }).ToList()
            }).ToList()
        }).ToList();

        return new SlotTopicDto
        {
            Subject = new SlotSubjectDto { SubjectId = subject.SubjectId, Book = subject.BookId, Sequence = subject.SequenceNumber, Name = subject.SubjectName },
            Languages = present.Select(l => new SlotLanguageDto { LanguageId = l.LanguageId, Name = l.Name, ShortName = l.ShorName }).ToList(),
            Slots = slots
        };
    }

    // Edits a word in place: its id (and so the progress of the learners) stays.
    [HttpPut("word/{wordId:int}")]
    public async Task<IActionResult> EditWord(int wordId, EditSlotWordRequest request)
    {
        var word = await db.Words.SingleOrDefaultAsync(w => w.WordId == wordId);
        if (word is null) return NotFound();

        var name = Clean(request.WordName);
        if (name.Length == 0) return BadRequest(new { error = "EMPTY" });
        if (name.Length > MaxWord) return BadRequest(new { error = "TOO_LONG" });
        var example = Clean(request.Example);
        if (example.Length > MaxExample) return BadRequest(new { error = "TOO_LONG" });

        if (request.SvgImageId is { } svg && svg != word.SvgImageId)
        {
            if (!await db.SvgImages.AnyAsync(s => s.SvgImageId == svg)) return BadRequest(new { error = "NO_PICTURE" });
            // two words of one language with one picture would break the translations (the picture is what links the languages)
            if (await db.Words.AnyAsync(w => w.LanguageId == word.LanguageId && w.SvgImageId == svg && w.WordId != wordId)) return Conflict(new { error = "PICTURE_TAKEN" });
            word.SvgImageId = svg;
        }

        word.WordName = name;
        word.Example = example.Length == 0 ? null : example;
        word.FirstSymbol = WordsController.FirstLetter(name, word.LanguageId);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // The word of a picture in a language that has no word with that picture (the Words table is the place when it has one).
    [HttpPut("translation")]
    public async Task<IActionResult> SetTranslation(SetExtraTranslationRequest request)
    {
        if (!await db.SvgImages.AnyAsync(s => s.SvgImageId == request.SvgImageId)) return BadRequest(new { error = "NO_PICTURE" });
        if (!await db.Languages.AnyAsync(l => l.LanguageId == request.LanguageId)) return BadRequest(new { error = "NO_LANGUAGE" });
        if (await db.Words.AnyAsync(w => w.LanguageId == request.LanguageId && w.SvgImageId == request.SvgImageId)) return Conflict(new { error = "HAS_WORD" });

        var name = Clean(request.WordName);
        var example = Clean(request.Example);
        if (name.Length > MaxWord || example.Length > MaxExample) return BadRequest(new { error = "TOO_LONG" });

        var row = await db.WordTranslations.SingleOrDefaultAsync(t => t.SvgImageId == request.SvgImageId && t.LanguageId == request.LanguageId);
        if (name.Length == 0)
        {
            if (row is not null) db.WordTranslations.Remove(row);
        }
        else if (row is null)
            db.WordTranslations.Add(new WordTranslation { SvgImageId = request.SvgImageId, LanguageId = request.LanguageId, WordName = name, Example = example.Length == 0 ? null : example });
        else
        {
            row.WordName = name;
            row.Example = example.Length == 0 ? null : example;
        }
        await db.SaveChangesAsync();
        return NoContent();
    }

    private static string Clean(string? s) => string.Join(' ', (s ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
