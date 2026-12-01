using Jumbo.Api.Data;
using Jumbo.Api.Services;
using Jumbo.Shared;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Jumbo.Tests;

// Uzbek in the new alphabet: a language next to the old Uzbek, whose rows are twins of the old ones (converted by the table), never touching the old ones.
[Collection("subjects")]
public class UzbekNewTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private record Made(int SubjectId, int SvgImageId, int OldUzbekWordId, int WordNumber);

    private async Task<Made> MakeOldUzbekWordAsync(string word, string? example)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var uz = await db.Languages.Where(l => l.ShorName == "uz").Select(l => l.LanguageId).SingleAsync();
        var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
        db.SvgImages.Add(picture);
        await db.SaveChangesAsync();
        var subject = new Subject { BookId = 1, SubjectName = $"uzn-{Guid.NewGuid():N}"[..20], SvgImageId = picture.SvgImageId, SequenceNumber = 1 };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        var number = Random.Shared.Next(500_000, 900_000);
        var w = new Word { LanguageId = uz, SubjectId = subject.SubjectId, SvgImageId = picture.SvgImageId, WordName = word, FirstSymbol = word[..1].ToUpperInvariant(), WordNumber = number, Level = "A1", Example = example };
        db.Words.Add(w);
        await db.SaveChangesAsync();
        return new Made(subject.SubjectId, picture.SvgImageId, w.WordId, number);
    }

    private async Task<Word?> TwinAsync(Made m)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var uzn = await db.Languages.Where(l => l.ShorName == Languages.UzbekNewShortName).Select(l => l.LanguageId).SingleAsync();
        return await db.Words.AsNoTracking().SingleOrDefaultAsync(w => w.LanguageId == uzn && w.SubjectId == m.SubjectId && w.SvgImageId == m.SvgImageId && w.WordNumber == m.WordNumber);
    }

    private async Task<int> EnsureAsync()
    {
        using var scope = api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UzbekNewService>().EnsureAsync();
    }

    private string FixesPath()
    {
        using var scope = api.Services.CreateScope();
        var root = scope.ServiceProvider.GetRequiredService<IHostEnvironment>().ContentRootPath;
        return Path.Combine(root, "SeedData", "Books", UzbekNewService.FixesFile);
    }

    [Fact]
    public async Task The_language_is_added_once_with_its_name()
    {
        await EnsureAsync();
        await EnsureAsync();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var languages = await db.Languages.AsNoTracking().Where(l => l.ShorName == Languages.UzbekNewShortName).ToListAsync();
        var language = Assert.Single(languages);
        Assert.Equal(Languages.UzbekNew, language.LanguageId);       // 1 en, 2 ru, 3 uz, 4 tr, 5 the new alphabet
        Assert.Equal("Özbekça (yangi alifbo)", language.Name);
    }

    [Fact]
    public async Task A_word_and_its_example_get_a_twin_in_the_new_alphabet_and_the_old_one_stays()
    {
        var made = await MakeOldUzbekWordAsync("o‘rdak", "Ko‘lda o‘rdak suzmoqda, shirin chiroyli.");
        await EnsureAsync();

        var twin = await TwinAsync(made);
        Assert.NotNull(twin);
        Assert.Equal("ördak", twin!.WordName);
        Assert.Equal("Ö", twin.FirstSymbol);
        Assert.Equal("Kölda ördak suzmoqda, şirin çiroyli.", twin.Example);
        Assert.Equal("A1", twin.Level);

        using var scope = api.Services.CreateScope();
        var old = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Words.AsNoTracking().SingleAsync(w => w.WordId == made.OldUzbekWordId);
        Assert.Equal("o‘rdak", old.WordName);                       // the old Uzbek is not touched
        Assert.Contains("shirin", old.Example);
    }

    [Fact]
    public async Task Running_again_adds_nothing_and_a_new_old_word_gets_its_twin_later()
    {
        var first = await MakeOldUzbekWordAsync("shahar", null);
        await EnsureAsync();
        await EnsureAsync();                                         // a second run makes no second twin (the count is of this word: other tests add rows too)
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var uzn = await db.Languages.Where(l => l.ShorName == Languages.UzbekNewShortName).Select(l => l.LanguageId).SingleAsync();
            Assert.Equal(1, await db.Words.CountAsync(w => w.LanguageId == uzn && w.SubjectId == first.SubjectId && w.SvgImageId == first.SvgImageId));
        }

        var second = await MakeOldUzbekWordAsync("choy", "Men choy ichaman.");
        Assert.True(await EnsureAsync() >= 1);
        Assert.Equal("şahar", (await TwinAsync(first))!.WordName);
        Assert.Equal("çoy", (await TwinAsync(second))!.WordName);
    }

    [Fact]
    public async Task A_hand_made_fix_wins_over_the_conversion_and_a_resync_applies_it()
    {
        var made = await MakeOldUzbekWordAsync("kechki ovqat", "Kechki ovqat tayyor.");
        await EnsureAsync();
        Assert.Equal("keçki ovqat", (await TwinAsync(made))!.WordName);

        var path = FixesPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            File.WriteAllText(path, $"[{{\"id\": {made.WordNumber}, \"uz\": \"keçki taom\", \"example_uz\": \"Keçki taom tayyor.\"}}]");
            using (var scope = api.Services.CreateScope())
            {
                var changed = await scope.ServiceProvider.GetRequiredService<UzbekNewService>().ResyncAsync();
                Assert.True(changed >= 1);
            }
            var twin = (await TwinAsync(made))!;
            Assert.Equal("keçki taom", twin.WordName);
            Assert.Equal("Keçki taom tayyor.", twin.Example);
        }
        finally { File.Delete(path); }

        using var again = api.Services.CreateScope();
        await again.ServiceProvider.GetRequiredService<UzbekNewService>().ResyncAsync();      // the fix is gone: back to the conversion
        Assert.Equal("keçki ovqat", (await TwinAsync(made))!.WordName);
    }

    [Fact]
    public async Task A_broken_fix_file_means_no_fixes_not_a_failure()
    {
        var made = await MakeOldUzbekWordAsync("shirin", null);
        var path = FixesPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            File.WriteAllText(path, "{ this is not json");
            await EnsureAsync();
            Assert.Equal("şirin", (await TwinAsync(made))!.WordName);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Awards_the_market_and_translations_are_twinned_too()
    {
        int svgId;
        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var uz = await db.Languages.Where(l => l.ShorName == "uz").Select(l => l.LanguageId).SingleAsync();
            var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
            db.SvgImages.Add(picture);
            await db.SaveChangesAsync();
            svgId = picture.SvgImageId;
            db.Awards.Add(new Award { LanguageId = uz, SvgImageId = svgId, AwardName = "Shirin g‘alaba" });
            db.Markets.Add(new Market { LanguageId = uz, SvgImageId = svgId, Name = "Chiroyli ramka", Price = 10, Kind = "frame", Key = $"frame_test_{Guid.NewGuid():N}"[..20] });
            db.WordTranslations.Add(new WordTranslation { SvgImageId = svgId, LanguageId = uz, WordName = "choynak", Example = "Choynak qaynadi." });
            await db.SaveChangesAsync();
        }
        await EnsureAsync();

        using var check = api.Services.CreateScope();
        var db2 = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var uzn = await db2.Languages.Where(l => l.ShorName == Languages.UzbekNewShortName).Select(l => l.LanguageId).SingleAsync();
        Assert.Equal("Şirin ğalaba", (await db2.Awards.SingleAsync(a => a.LanguageId == uzn && a.SvgImageId == svgId)).AwardName);
        var market = await db2.Markets.SingleAsync(m => m.LanguageId == uzn && m.SvgImageId == svgId);
        Assert.Equal("Çiroyli ramka", market.Name);
        Assert.Equal(10, market.Price);
        Assert.Equal("frame", market.Kind);
        var translation = await db2.WordTranslations.SingleAsync(t => t.LanguageId == uzn && t.SvgImageId == svgId);
        Assert.Equal("çoynak", translation.WordName);
        Assert.Equal("Çoynak qaynadi.", translation.Example);
    }
}
