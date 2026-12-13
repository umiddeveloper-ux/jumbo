using System.Net;
using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The synonyms of the exam with typed answers: the admin keeps them, the exam accepts them.
[Collection("subjects")]
public class SynonymTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private sealed record ErrorBody(string? Error);

    // a book of its own with one card: English word + its Russian translation (the same picture)
    private async Task<(int bookId, int wordId)> MakeCardAsync(string english, string russian)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var picture = new SvgImage { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
        db.SvgImages.Add(picture);
        await db.SaveChangesAsync();
        var bookId = Random.Shared.Next(20000, 900000);
        var subject = new Subject { BookId = bookId, SubjectName = $"syn-{Guid.NewGuid():N}"[..20], SvgImageId = picture.SvgImageId, SequenceNumber = 1 };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        var en = new Word { SubjectId = subject.SubjectId, LanguageId = 1, SvgImageId = picture.SvgImageId, WordName = english, FirstSymbol = "X", WordNumber = 1 };
        db.Words.AddRange(en, new Word { SubjectId = subject.SubjectId, LanguageId = 2, SvgImageId = picture.SvgImageId, WordName = russian, FirstSymbol = "X", WordNumber = 1 });
        await db.SaveChangesAsync();
        return (bookId, en.WordId);
    }

    private async Task<List<ExamWordItem>> ExamAsync(HttpClient client, int bookId) =>
        (await client.GetFromJsonAsync<List<ExamWordItem>>($"/api/words/exam?bookNumber={bookId}&studyLanguageId=1&transLanguageId=2&count=10"))!;

    [Fact]
    public async Task A_synonym_the_admin_entered_is_a_right_answer_in_the_exam()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var (pupil, _, _, _) = await api.NewUserAsync();
        var (book, wordId) = await MakeCardAsync("synbig" + Guid.NewGuid().ToString("N")[..6], "синбольшой" + Guid.NewGuid().ToString("N")[..8]);

        Assert.Empty((await ExamAsync(pupil, book)).Single().AlternativeWords);

        var added = await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = "  synlarge  " });
        added.EnsureSuccessStatusCode();
        var item = (await added.Content.ReadFromJsonAsync<SynonymItemDto>())!;
        Assert.Equal("synlarge", item.Text);

        Assert.Equal(["synlarge"], (await ExamAsync(pupil, book)).Single().AlternativeWords);

        (await admin.DeleteAsync($"/api/admin/synonyms/{item.Id}")).EnsureSuccessStatusCode();
        Assert.Empty((await ExamAsync(pupil, book)).Single().AlternativeWords);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/admin/synonyms/{item.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest, "EMPTY")]
    [InlineData("   ", HttpStatusCode.BadRequest, "EMPTY")]
    [InlineData("SYNWORD", HttpStatusCode.BadRequest, "SAME_AS_WORD")]
    public async Task A_bad_synonym_is_refused(string text, HttpStatusCode status, string code)
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var (_, wordId) = await MakeCardAsync("synword", "синслово");
        var response = await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = text });
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task The_same_synonym_twice_and_a_too_long_one_are_refused_and_an_unknown_card_is_not_found()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var (_, wordId) = await MakeCardAsync("syndup" + Guid.NewGuid().ToString("N")[..6], "синдубль");
        (await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = "Copy" })).EnsureSuccessStatusCode();

        var twice = await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = "copy" });
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("EXISTS", (await twice.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        var tooLong = await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = new string('a', 101) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = int.MaxValue, Text = "x" })).StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_keeps_the_synonyms()
    {
        var (pupil, _, _, _) = await api.NewUserAsync();
        var (_, wordId) = await MakeCardAsync("synguard" + Guid.NewGuid().ToString("N")[..6], "синохрана");
        Assert.True((await pupil.GetAsync("/api/admin/synonyms")).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
        Assert.True((await pupil.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = "x" })).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_list_finds_a_card_by_its_word_or_translation_and_counts_the_synonyms()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var tag = Guid.NewGuid().ToString("N")[..8];
        var (_, wordId) = await MakeCardAsync("synfind" + tag, "синпоиск" + tag);
        (await admin.PostAsJsonAsync("/api/admin/synonyms", new AddSynonymRequest { WordId = wordId, Text = "synfound" })).EnsureSuccessStatusCode();

        var byWord = (await admin.GetFromJsonAsync<SynonymListDto>($"/api/admin/synonyms?languageId=1&q=synfind{tag}"))!;
        var card = Assert.Single(byWord.Words);
        Assert.Equal("синпоиск" + tag, card.Translation);
        Assert.Equal(["synfound"], card.Synonyms.Select(s => s.Text));
        Assert.True(byWord.TotalSynonyms >= 1 && byWord.WordsWithSynonyms >= 1);

        var byTranslation = (await admin.GetFromJsonAsync<SynonymListDto>($"/api/admin/synonyms?languageId=1&q=синпоиск{tag}"))!;
        Assert.Equal(card.WordId, Assert.Single(byTranslation.Words).WordId);

        var withOnly = (await admin.GetFromJsonAsync<SynonymListDto>($"/api/admin/synonyms?languageId=1&q=synfind{tag}&onlyWith=true"))!;
        Assert.Single(withOnly.Words);
    }

    [Fact]
    public async Task The_prepared_list_adds_synonyms_once_and_keeps_to_the_card_of_the_translation()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var (_, mum) = await MakeCardAsync("mum", "мама");
        var (_, other) = await MakeCardAsync("mum", "что-то-другое");

        var first = await admin.PostAsync("/api/admin/synonyms/import-draft", null);
        first.EnsureSuccessStatusCode();
        var result = (await first.Content.ReadFromJsonAsync<SynonymImportResultDto>())!;
        Assert.True(result.Added > 0);

        using (var scope = api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var texts = await db.WordSynonyms.Where(s => s.WordId == mum).Select(s => s.Text).ToListAsync();
            Assert.Contains("mom", texts);
            Assert.Contains("mother", texts);
        }

        // the second time nothing is added
        var second = (await (await admin.PostAsync("/api/admin/synonyms/import-draft", null)).Content.ReadFromJsonAsync<SynonymImportResultDto>())!;
        Assert.Equal(0, second.Added);
        Assert.True(second.AlreadyThere >= result.Added);
        _ = other;
    }

    [Fact]
    public async Task The_translation_key_of_a_line_picks_one_of_two_cards_with_the_same_word()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (_, a) = await MakeCardAsync("synpair", "первый-смысл");
        var (_, b) = await MakeCardAsync("synpair", "второй-смысл");

        var result = await Jumbo.Api.Controllers.SynonymDraft.ImportAsync(db, "synpair|Второй-Смысл: twin, synpair\n# comment\nbroken line", 1, 2);
        Assert.Equal(1, result.Added);                       // "synpair" itself is not a synonym of the card
        Assert.Empty(await db.WordSynonyms.Where(s => s.WordId == a).ToListAsync());
        Assert.Equal(["twin"], await db.WordSynonyms.Where(s => s.WordId == b).Select(s => s.Text).ToListAsync());
    }
}
