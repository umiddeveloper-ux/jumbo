using Jumbo.Api.Auth;
using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Controllers;

// The synonyms of the exam with typed answers: for a card ("big") the words that are right too ("large"). The admin keeps the list.
[ApiController]
[Route("api/admin/synonyms")]
[RequireRole(UserRole.Admin)]
public class SynonymsAdminController(AppDbContext db) : ControllerBase
{
    private const int PageSize = 60;
    private const int MaxLength = 100;
    private const int MaxPerWord = 20;

    // Cards of one language (the study language) with their synonyms. q: a part of the word or of its translation; onlyWith: cards that have synonyms.
    [HttpGet]
    public async Task<ActionResult<SynonymListDto>> List([FromQuery] int languageId = 1, [FromQuery] string? q = null, [FromQuery] bool onlyWith = false, [FromQuery] int transLanguageId = 2)
    {
        var text = (q ?? string.Empty).Trim().ToLowerInvariant();
        var words = db.Words.AsNoTracking().Where(w => w.LanguageId == languageId);
        if (text.Length > 0)
            words = words.Where(w => w.WordName.ToLower().Contains(text)
                || db.Words.Any(t => t.LanguageId == transLanguageId && t.SvgImageId == w.SvgImageId && t.WordName.ToLower().Contains(text)));
        if (onlyWith) words = words.Where(w => db.WordSynonyms.Any(s => s.WordId == w.WordId));

        var page = await words.OrderBy(w => w.WordName).ThenBy(w => w.WordId).Take(PageSize + 1)
            .Select(w => new { w.WordId, w.WordName, w.SvgImageId, w.SubjectId }).ToListAsync();
        var hasMore = page.Count > PageSize;
        page = page.Take(PageSize).ToList();

        var ids = page.Select(w => w.WordId).ToList();
        var svgIds = page.Select(w => w.SvgImageId).Distinct().ToList();
        var subjectIds = page.Select(w => w.SubjectId).Distinct().ToList();
        var translations = (await db.Words.AsNoTracking().Where(t => t.LanguageId == transLanguageId && svgIds.Contains(t.SvgImageId))
                .Select(t => new { t.SvgImageId, t.WordName }).ToListAsync())
            .GroupBy(t => t.SvgImageId).ToDictionary(g => g.Key, g => g.First().WordName);
        var books = await db.Subjects.AsNoTracking().Where(s => subjectIds.Contains(s.SubjectId)).ToDictionaryAsync(s => s.SubjectId, s => s.BookId);
        var synonyms = (await db.WordSynonyms.AsNoTracking().Where(s => ids.Contains(s.WordId)).OrderBy(s => s.WordSynonymId).ToListAsync())
            .ToLookup(s => s.WordId);

        var languageWords = db.WordSynonyms.Where(s => db.Words.Any(w => w.WordId == s.WordId && w.LanguageId == languageId));
        return new SynonymListDto
        {
            HasMore = hasMore,
            WordsWithSynonyms = await languageWords.Select(s => s.WordId).Distinct().CountAsync(),
            TotalSynonyms = await languageWords.CountAsync(),
            Words = page.Select(w => new SynonymWordDto
            {
                WordId = w.WordId,
                Word = w.WordName,
                Translation = translations.GetValueOrDefault(w.SvgImageId),
                Book = books.GetValueOrDefault(w.SubjectId),
                Synonyms = synonyms[w.WordId].Select(s => new SynonymItemDto { Id = s.WordSynonymId, Text = s.Text }).ToList()
            }).ToList()
        };
    }

    [HttpPost]
    public async Task<ActionResult<SynonymItemDto>> Add(AddSynonymRequest request)
    {
        var text = Clean(request.Text);
        if (text.Length == 0) return BadRequest(new { error = "EMPTY" });
        if (text.Length > MaxLength) return BadRequest(new { error = "TOO_LONG" });

        var word = await db.Words.AsNoTracking().Where(w => w.WordId == request.WordId).Select(w => new { w.WordName }).SingleOrDefaultAsync();
        if (word is null) return NotFound();
        if (string.Equals(Clean(word.WordName), text, StringComparison.OrdinalIgnoreCase)) return BadRequest(new { error = "SAME_AS_WORD" });

        var existing = await db.WordSynonyms.AsNoTracking().Where(s => s.WordId == request.WordId).Select(s => s.Text).ToListAsync();
        if (existing.Any(e => string.Equals(e, text, StringComparison.OrdinalIgnoreCase))) return Conflict(new { error = "EXISTS" });
        if (existing.Count >= MaxPerWord) return Conflict(new { error = "TOO_MANY" });

        var row = new WordSynonym { WordId = request.WordId, Text = text };
        db.WordSynonyms.Add(row);
        await db.SaveChangesAsync();
        return new SynonymItemDto { Id = row.WordSynonymId, Text = row.Text };
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var n = await db.WordSynonyms.Where(s => s.WordSynonymId == id).ExecuteDeleteAsync();
        return n == 0 ? NotFound() : NoContent();
    }

    // Loads the prepared list of the English cards (Data/WordSynonymsEnglish.txt). It only adds: what the admin has entered or removed stays as it is
    // (a synonym removed by hand comes back if the list is loaded again, so load it once).
    [HttpPost("import-draft")]
    public async Task<ActionResult<SynonymImportResultDto>> ImportDraft()
    {
        using var stream = typeof(SynonymsAdminController).Assembly.GetManifestResourceStream("word-synonyms-en.txt");
        if (stream is null) return NotFound();
        using var reader = new StreamReader(stream);
        return await SynonymDraft.ImportAsync(db, await reader.ReadToEndAsync(), languageId: 1, translationLanguageId: 2);
    }

    internal static string Clean(string? s) => string.Join(' ', (s ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}

/// <summary>
/// The prepared list: one line per word, "word: synonym, synonym". When the same word is on several cards with different meanings
/// ("light" = "свет" / "лёгкий") the line says which card: "light|свет: lamp" (the translation of the card). A line starting with # is a comment.
/// </summary>
public static class SynonymDraft
{
    public static async Task<SynonymImportResultDto> ImportAsync(AppDbContext db, string draft, int languageId, int translationLanguageId)
    {
        var result = new SynonymImportResultDto();
        var cards = await db.Words.AsNoTracking().Where(w => w.LanguageId == languageId).Select(w => new { w.WordId, w.WordName, w.SvgImageId }).ToListAsync();
        var byName = cards.ToLookup(c => c.WordName.Trim().ToLowerInvariant());
        var translations = (await db.Words.AsNoTracking().Where(w => w.LanguageId == translationLanguageId).Select(w => new { w.SvgImageId, w.WordName }).ToListAsync())
            .GroupBy(w => w.SvgImageId).ToDictionary(g => g.Key, g => WordMatch.Normalize(g.First().WordName));
        var have = (await db.WordSynonyms.AsNoTracking().Select(s => new { s.WordId, s.Text }).ToListAsync())
            .Select(s => (s.WordId, s.Text.ToLowerInvariant())).ToHashSet();

        foreach (var raw in draft.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;

            var head = line[..colon].Split('|', 2);
            var word = SynonymsAdminController.Clean(head[0]).ToLowerInvariant();
            var only = head.Length > 1 ? WordMatch.Normalize(head[1]) : null;
            var texts = line[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(SynonymsAdminController.Clean).Where(t => t.Length is > 0 and <= 100).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var matches = byName[word].Where(c => only is null || (translations.TryGetValue(c.SvgImageId, out var t) && t == only)).ToList();
            if (matches.Count == 0) { result.WordsNotFound++; continue; }

            foreach (var card in matches)
                foreach (var text in texts)
                {
                    if (string.Equals(text, card.WordName.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    if (!have.Add((card.WordId, text.ToLowerInvariant()))) { result.AlreadyThere++; continue; }
                    db.WordSynonyms.Add(new WordSynonym { WordId = card.WordId, Text = text });
                    result.Added++;
                }
        }
        await db.SaveChangesAsync();
        return result;
    }
}
