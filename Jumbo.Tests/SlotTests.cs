using System.Net;
using System.Net.Http.Json;
using Jumbo.Api.Data;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Jumbo.Tests;

// The slots of the books: a language may put its own word and picture into a slot; the Admin sees it, edits a word in place and writes the translations.
[Collection("subjects")]
public class SlotTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private sealed record ErrorBody(string? Error);

    private sealed record Made(int SubjectId, int EnPic, int RuPic, int EnWord, int RuWord, int ExtraPic, int RuTwoWord);

    // One topic with slot 1: English "she" / Russian "она" with a shared picture; slot 2: English word with its own picture that Russian does not have;
    // the Russian word of slot 2 has another picture.
    private async Task<Made> MakeAsync()
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        SvgImage Pic() => new() { SVG = "<svg viewBox='0 0 1 1' xmlns='http://www.w3.org/2000/svg'/>" };
        var shared = Pic(); var enOwn = Pic(); var ruOwn = Pic();
        db.SvgImages.AddRange(shared, enOwn, ruOwn);
        await db.SaveChangesAsync();
        var subject = new Subject { BookId = Random.Shared.Next(30000, 900000), SubjectName = $"slot-{Guid.NewGuid():N}"[..20], SvgImageId = shared.SvgImageId, SequenceNumber = 1 };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        Word W(int lang, int svg, string name, int n) => new() { SubjectId = subject.SubjectId, LanguageId = lang, SvgImageId = svg, WordName = name, FirstSymbol = name[..1].ToUpper(), WordNumber = n };
        var enShe = W(1, shared.SvgImageId, "she", 1);
        var ruShe = W(2, shared.SvgImageId, "она", 1);
        var enTwo = W(1, enOwn.SvgImageId, "slotword" + Guid.NewGuid().ToString("N")[..6], 2);
        var ruTwo = W(2, ruOwn.SvgImageId, "своёслово" + Guid.NewGuid().ToString("N")[..6], 2);
        db.Words.AddRange(enShe, ruShe, enTwo, ruTwo);
        await db.SaveChangesAsync();
        return new Made(subject.SubjectId, shared.SvgImageId, ruOwn.SvgImageId, enShe.WordId, ruShe.WordId, enOwn.SvgImageId, ruTwo.WordId);
    }

    private static SlotCellDto Cell(SlotTopicDto t, int number, int language) => t.Slots.Single(s => s.Number == number).Cells.Single(c => c.LanguageId == language);

    [Fact]
    public async Task A_topic_shows_every_language_of_a_slot_and_marks_what_is_missing()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();
        var topic = (await admin.GetFromJsonAsync<SlotTopicDto>($"/api/admin/slots/subject/{m.SubjectId}"))!;

        Assert.Equal([1, 2], topic.Slots.Select(s => s.Number));
        // slot 1: the same picture in both languages - each one is the translation of the other, nothing is missing
        var she = Cell(topic, 1, 1);
        Assert.False(she.OwnPicture);
        Assert.Equal("word", she.Translations.Single(t => t.LanguageId == 2).Kind);
        Assert.Equal("она", she.Translations.Single(t => t.LanguageId == 2).Text);
        // slot 2: Russian has its own picture - it is marked, and English has no Russian translation of its picture
        Assert.True(Cell(topic, 2, 2).OwnPicture);
        Assert.False(Cell(topic, 2, 1).OwnPicture);
        Assert.Equal("missing", Cell(topic, 2, 1).Translations.Single(t => t.LanguageId == 2).Kind);
        Assert.True(Cell(topic, 2, 1).HasMissing);
    }

    [Fact]
    public async Task A_translation_of_an_own_picture_is_kept_changed_and_removed()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();

        (await admin.PutAsJsonAsync("/api/admin/slots/translation", new SetExtraTranslationRequest { SvgImageId = m.ExtraPic, LanguageId = 2, WordName = "  своя  вещь ", Example = "Это моя вещь." })).EnsureSuccessStatusCode();
        var topic = (await admin.GetFromJsonAsync<SlotTopicDto>($"/api/admin/slots/subject/{m.SubjectId}"))!;
        var tr = Cell(topic, 2, 1).Translations.Single(t => t.LanguageId == 2);
        Assert.Equal(("extra", "своя вещь", "Это моя вещь."), (tr.Kind, tr.Text, tr.Example));

        (await admin.PutAsJsonAsync("/api/admin/slots/translation", new SetExtraTranslationRequest { SvgImageId = m.ExtraPic, LanguageId = 2, WordName = "другое" })).EnsureSuccessStatusCode();
        topic = (await admin.GetFromJsonAsync<SlotTopicDto>($"/api/admin/slots/subject/{m.SubjectId}"))!;
        Assert.Equal("другое", Cell(topic, 2, 1).Translations.Single(t => t.LanguageId == 2).Text);

        (await admin.PutAsJsonAsync("/api/admin/slots/translation", new SetExtraTranslationRequest { SvgImageId = m.ExtraPic, LanguageId = 2, WordName = "" })).EnsureSuccessStatusCode();
        topic = (await admin.GetFromJsonAsync<SlotTopicDto>($"/api/admin/slots/subject/{m.SubjectId}"))!;
        Assert.Equal("missing", Cell(topic, 2, 1).Translations.Single(t => t.LanguageId == 2).Kind);
    }

    [Fact]
    public async Task A_translation_cannot_be_written_where_the_language_has_a_word_with_that_picture()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();
        var response = await admin.PutAsJsonAsync("/api/admin/slots/translation", new SetExtraTranslationRequest { SvgImageId = m.EnPic, LanguageId = 2, WordName = "x" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("HAS_WORD", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/slots/translation", new SetExtraTranslationRequest { SvgImageId = int.MaxValue, LanguageId = 2, WordName = "x" })).StatusCode);
    }

    [Fact]
    public async Task A_word_is_edited_in_place_and_keeps_its_id()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();

        (await admin.PutAsJsonAsync($"/api/admin/slots/word/{m.RuWord}", new EditSlotWordRequest { WordName = "  ёлка  ", Example = " У нас   ёлка. " })).EnsureSuccessStatusCode();
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var word = await db.Words.AsNoTracking().SingleAsync(w => w.WordId == m.RuWord);
        Assert.Equal(("ёлка", "У нас ёлка.", "Ё", m.EnPic), (word.WordName, word.Example, word.FirstSymbol, word.SvgImageId));
    }

    [Fact]
    public async Task A_word_can_take_a_free_picture_but_not_one_that_another_word_of_the_language_has()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();

        // the second Russian word takes the picture that English has in slot 2 (no Russian word has it): now they are translations of each other
        (await admin.PutAsJsonAsync($"/api/admin/slots/word/{m.RuTwoWord}", new EditSlotWordRequest { WordName = "тест", SvgImageId = m.ExtraPic })).EnsureSuccessStatusCode();
        using (var scope = api.Services.CreateScope())
            Assert.Equal(m.ExtraPic, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Words.Where(w => w.WordId == m.RuTwoWord).Select(w => w.SvgImageId).SingleAsync());

        // Russian "она" has the picture of slot 1: the second Russian word cannot take it too
        var taken = await admin.PutAsJsonAsync($"/api/admin/slots/word/{m.RuTwoWord}", new EditSlotWordRequest { WordName = "тест", SvgImageId = m.EnPic });
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("PICTURE_TAKEN", (await taken.Content.ReadFromJsonAsync<ErrorBody>())!.Error);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/slots/word/{m.RuTwoWord}", new EditSlotWordRequest { WordName = "тест", SvgImageId = int.MaxValue })).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_word_cannot_be_emptied(string name)
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();
        var response = await admin.PutAsJsonAsync($"/api/admin/slots/word/{m.EnWord}", new EditSlotWordRequest { WordName = name });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync("/api/admin/slots/word/2147483647", new EditSlotWordRequest { WordName = "x" })).StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_sees_and_edits_the_slots()
    {
        var (pupil, _, _, _) = await api.NewUserAsync();
        var m = await MakeAsync();
        Assert.True((await pupil.GetAsync("/api/admin/slots/readiness")).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
        Assert.True((await pupil.GetAsync($"/api/admin/slots/subject/{m.SubjectId}")).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
        Assert.True((await pupil.PutAsJsonAsync($"/api/admin/slots/word/{m.EnWord}", new EditSlotWordRequest { WordName = "x" })).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Readiness_names_a_word_without_a_translation_and_a_topic_that_is_not_15_words()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var m = await MakeAsync();
        var pairs = (await admin.GetFromJsonAsync<List<PairReadinessDto>>("/api/admin/slots/readiness"))!;

        var enRu = pairs.Single(p => p.StudyLanguageId == 1 && p.TranslationLanguageId == 2);
        Assert.False(enRu.Ready);
        Assert.True(enRu.MissingTranslations >= 1);                                     // the English word of slot 2 has no Russian translation
        Assert.Contains(enRu.WrongTopics, t => t.EndsWith(": 2"));                      // our topic has 2 English words, not 15
        Assert.True(enRu.OwnPictures >= 0);
        // the same-course pair (the two Uzbek alphabets) is not a pair
        Assert.DoesNotContain(pairs, p => p.StudyLanguageId == 3 && p.TranslationLanguageId == 5);
        Assert.DoesNotContain(pairs, p => p.StudyLanguageId == p.TranslationLanguageId);
        _ = m;
    }
}
