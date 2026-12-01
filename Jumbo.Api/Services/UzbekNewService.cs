using System.Text.Json;
using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;

namespace Jumbo.Api.Services;

// The Uzbek language in the new alphabet (o‘ → ö, g‘ → ğ, sh → ş, ch → ç; see Jumbo.Shared.UzbekAlphabet), added NEXT to the old Uzbek until the old one is
// removed. Nothing is typed twice: every row of the old Uzbek (the words and their examples, the awards, the market, the word translations) gets a twin row in
// the new language with the text converted by the table; a hand-made fix of a word goes into SeedData/Books/uzbek-new-fixes.json (by the number of the word)
// and wins over the conversion. It never touches the old Uzbek or the other languages, and it only adds what is missing, so it is safe to run on every start.
public class UzbekNewService(AppDbContext db, IHostEnvironment env, ILogger<UzbekNewService> logger)
{
    public const string FixesFile = "uzbek-new-fixes.json";

    private record Fix(int id, string? uz, string? example_uz);

    private string FixesPath => Path.Combine(env.ContentRootPath, "SeedData", "Books", FixesFile);

    /// <summary>The name of the language in the language lists (the Uzbek name of Uzbek in the new alphabet, and what it is).</summary>
    public static string LanguageName => UzbekAlphabet.ToNew("O‘zbekcha") + " (yangi alifbo)";

    private async Task<int> UzbekNewIdAsync() =>
        await db.Languages.Where(l => l.ShorName == Languages.UzbekNewShortName).Select(l => l.LanguageId).SingleOrDefaultAsync();

    private async Task<int> OldUzbekIdAsync() =>
        await db.Languages.Where(l => l.ShorName == "uz").Select(l => l.LanguageId).SingleOrDefaultAsync();

    // Hand-made fixes: word number -> (word, example). A missing file or a broken one means no fixes (the conversion alone).
    private Dictionary<int, Fix> LoadFixes()
    {
        try
        {
            if (!File.Exists(FixesPath)) return [];
            var list = JsonSerializer.Deserialize<List<Fix>>(File.ReadAllText(FixesPath)) ?? [];
            return list.GroupBy(f => f.id).ToDictionary(g => g.Key, g => g.Last());
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "{File} could not be read: only the conversion is used", FixesFile);
            return [];
        }
    }

    private static string? Convert(string? text) => string.IsNullOrWhiteSpace(text) ? text : UzbekAlphabet.ToNew(text);

    private static string FirstSymbol(string word) => string.IsNullOrEmpty(word) ? string.Empty : word[0].ToString().ToUpperInvariant();

    /// <summary>Adds the language and the new-alphabet twins of everything that is in the old Uzbek and not yet in the new one. Returns how many rows were added.</summary>
    public async Task<int> EnsureAsync()
    {
        var oldId = await OldUzbekIdAsync();
        if (oldId == 0) return 0;                                   // no old Uzbek (a database that is still empty)

        // One run at a time: several instances of the API (or the many test hosts) may start together, and the language and its rows must be made once.
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(7770005)");

        var newId = await UzbekNewIdAsync();
        if (newId == 0)
        {
            // the number of the language is known to the clients (Jumbo.Shared.Languages.UzbekNew): it is given explicitly, and the counter follows
            var number = await db.Languages.AnyAsync(l => l.LanguageId == Languages.UzbekNew) ? 0 : Languages.UzbekNew;
            db.Languages.Add(new Language { LanguageId = number, Name = LanguageName, ShorName = Languages.UzbekNewShortName });
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync("SELECT setval(pg_get_serial_sequence('languages', 'language_id'), (SELECT MAX(language_id) FROM languages))");
            newId = await UzbekNewIdAsync();
            if (newId != Languages.UzbekNew) logger.LogError("The new-alphabet Uzbek got language number {Id}, the clients expect {Expected}", newId, Languages.UzbekNew);
        }

        var added = 0;
        added += await AddWordsAsync(oldId, newId);
        added += await AddAwardsAsync(oldId, newId);
        added += await AddMarketAsync(oldId, newId);
        added += await AddTranslationsAsync(oldId, newId);
        await tx.CommitAsync();
        if (added > 0) logger.LogInformation("Uzbek in the new alphabet: {Added} rows added", added);
        return added;
    }

    private async Task<int> AddWordsAsync(int oldId, int newId)
    {
        var fixes = LoadFixes();
        // what the new language already has: one key per word (the topic, the picture, the number)
        var have = (await db.Words.AsNoTracking().Where(w => w.LanguageId == newId).Select(w => new { w.SubjectId, w.SvgImageId, w.WordNumber }).ToListAsync())
            .Select(w => (w.SubjectId, w.SvgImageId, w.WordNumber)).ToHashSet();

        var old = await db.Words.AsNoTracking().Where(w => w.LanguageId == oldId).ToListAsync();
        var rows = new List<Word>();
        foreach (var w in old)
        {
            if (have.Contains((w.SubjectId, w.SvgImageId, w.WordNumber))) continue;
            fixes.TryGetValue(w.WordNumber, out var fix);
            var name = !string.IsNullOrWhiteSpace(fix?.uz) ? fix!.uz! : Convert(w.WordName)!;
            var example = !string.IsNullOrWhiteSpace(fix?.example_uz) ? fix!.example_uz : Convert(w.Example);
            rows.Add(new Word
            {
                LanguageId = newId, SubjectId = w.SubjectId, SvgImageId = w.SvgImageId, WordName = name, FirstSymbol = FirstSymbol(name),
                WordNumber = w.WordNumber, Level = w.Level, Example = example,
            });
        }
        foreach (var chunk in rows.Chunk(1000))
        {
            db.Words.AddRange(chunk);
            await db.SaveChangesAsync();
        }
        db.ChangeTracker.Clear();
        return rows.Count;
    }

    private async Task<int> AddAwardsAsync(int oldId, int newId)
    {
        var have = (await db.Awards.AsNoTracking().Where(a => a.LanguageId == newId).Select(a => a.SvgImageId).ToListAsync()).ToHashSet();
        var rows = (await db.Awards.AsNoTracking().Where(a => a.LanguageId == oldId).ToListAsync())
            .Where(a => !have.Contains(a.SvgImageId))
            .Select(a => new Award { LanguageId = newId, SvgImageId = a.SvgImageId, AwardName = Convert(a.AwardName)! }).ToList();
        db.Awards.AddRange(rows);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return rows.Count;
    }

    private async Task<int> AddMarketAsync(int oldId, int newId)
    {
        var have = (await db.Markets.AsNoTracking().Where(m => m.LanguageId == newId).Select(m => m.Key).ToListAsync()).ToHashSet();
        var rows = (await db.Markets.AsNoTracking().Where(m => m.LanguageId == oldId).ToListAsync())
            .Where(m => !have.Contains(m.Key))
            .Select(m => new Market { LanguageId = newId, SvgImageId = m.SvgImageId, Name = Convert(m.Name)!, Price = m.Price, Kind = m.Kind, Key = m.Key }).ToList();
        db.Markets.AddRange(rows);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return rows.Count;
    }

    private async Task<int> AddTranslationsAsync(int oldId, int newId)
    {
        var have = (await db.WordTranslations.AsNoTracking().Where(t => t.LanguageId == newId).Select(t => t.SvgImageId).ToListAsync()).ToHashSet();
        var rows = (await db.WordTranslations.AsNoTracking().Where(t => t.LanguageId == oldId).ToListAsync())
            .Where(t => !have.Contains(t.SvgImageId))
            .Select(t => new WordTranslation { SvgImageId = t.SvgImageId, LanguageId = newId, WordName = Convert(t.WordName)!, Example = Convert(t.Example) }).ToList();
        db.WordTranslations.AddRange(rows);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return rows.Count;
    }

    /// <summary>
    /// Makes the text of the rows that already exist in the new language follow the old Uzbek and the fixes again (after the table, a fix file or a
    /// word of the old Uzbek changed). Only the text is rewritten (the ids stay, so nobody's progress is touched). Returns how many rows changed.
    /// </summary>
    public async Task<int> ResyncAsync()
    {
        var oldId = await OldUzbekIdAsync();
        var newId = await UzbekNewIdAsync();
        if (oldId == 0 || newId == 0) return 0;

        var fixes = LoadFixes();
        var old = await db.Words.AsNoTracking().Where(w => w.LanguageId == oldId).ToListAsync();
        var oldBy = old.GroupBy(w => (w.SubjectId, w.SvgImageId, w.WordNumber)).ToDictionary(g => g.Key, g => g.First());

        var changed = 0;
        var current = await db.Words.Where(w => w.LanguageId == newId).ToListAsync();
        foreach (var w in current)
        {
            if (!oldBy.TryGetValue((w.SubjectId, w.SvgImageId, w.WordNumber), out var source)) continue;
            fixes.TryGetValue(w.WordNumber, out var fix);
            var name = !string.IsNullOrWhiteSpace(fix?.uz) ? fix!.uz! : Convert(source.WordName)!;
            var example = !string.IsNullOrWhiteSpace(fix?.example_uz) ? fix!.example_uz : Convert(source.Example);
            if (w.WordName == name && w.Example == example) continue;
            w.WordName = name;
            w.FirstSymbol = FirstSymbol(name);
            w.Example = example;
            changed++;
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        logger.LogInformation("Uzbek in the new alphabet: {Changed} words rewritten", changed);
        return changed;
    }
}
