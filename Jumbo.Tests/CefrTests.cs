using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Jumbo.Shared;
using Jumbo.Shared.Dtos;
using Jumbo.Shared.Entities;

namespace Jumbo.Tests;

// The level test (CEFR): the structure, the first test of the API, the marking and the way a score becomes a stage.
public class CefrTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static CefrTestDto FirstTest()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Jumbo.Api", "Data", "CefrTests.json");
        return JsonSerializer.Deserialize<List<CefrTestDto>>(File.ReadAllText(path), Json)![0];
    }

    [Fact]
    public void The_first_test_has_the_structure_of_the_exam()
    {
        var t = FirstTest();
        Assert.Empty(Cefr.Validate(t));
        Assert.Equal(35, t.Parts.Sum(p => p.Questions.Count()));
        Assert.Equal(Cefr.PartSizes, t.Parts.Select(p => p.Questions.Count()).ToArray());
    }

    [Fact]
    public void Every_gap_of_part_1_can_be_filled_with_a_word_of_the_text()
    {
        // "You must use a word which is somewhere in the rest of the text": the first right word of each gap is in the text outside the gaps
        var part = FirstTest().Parts[0];
        var text = System.Text.RegularExpressions.Regex.Replace(string.Join(" ", part.Paragraphs), @"\{\d+\}", " ").ToLowerInvariant();
        foreach (var q in part.Questions)
            Assert.Contains(q.Accepted, w => System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{System.Text.RegularExpressions.Regex.Escape(w.ToLowerInvariant())}\b"));
    }

    [Fact]
    public void The_right_answers_of_the_first_test_score_everything_and_nothing_scores_nothing()
    {
        var t = FirstTest();
        var all = t.Parts.SelectMany(p => p.Questions).ToDictionary(q => q.Number, q => q.Type == CefrType.Gap ? new CefrAnswer { Text = q.Accepted[0] } : new CefrAnswer { Choice = q.Answer });
        Assert.All(t.Parts.SelectMany(p => p.Questions), q => Assert.True(Cefr.IsRight(q, all[q.Number])));
        Assert.All(t.Parts.SelectMany(p => p.Questions), q => Assert.False(Cefr.IsRight(q, null)));
        Assert.All(t.Parts.SelectMany(p => p.Questions), q => Assert.False(Cefr.IsRight(q, new CefrAnswer())));
    }

    [Theory]
    [InlineData("village", true)]
    [InlineData("  Village ", true)]
    [InlineData("VILLAGE", true)]
    [InlineData("town", false)]
    [InlineData("", false)]
    public void A_typed_word_is_marked_without_case_and_spaces(string typed, bool right)
    {
        var q = FirstTest().Parts[0].Questions.First();
        Assert.Equal(right, Cefr.IsRight(q, new CefrAnswer { Text = typed }));
    }

    [Theory]
    [InlineData("12", true)]
    [InlineData("twelve", true)]
    [InlineData("13", false)]
    public void A_number_answer_takes_the_figure_and_the_word(string typed, bool right)
    {
        var q = FirstTest().Parts[4].Questions.Single(x => x.Number == 31);
        Assert.Equal(right, Cefr.IsRight(q, new CefrAnswer { Text = typed }));
    }

    [Fact]
    public void A_test_that_breaks_the_structure_is_refused()
    {
        var t = FirstTest();
        t.Parts[1].Questions.First().Answer = t.Parts[1].Questions.Last().Answer;            // one statement is the answer twice
        Assert.NotEmpty(Cefr.Validate(t));

        t = FirstTest();
        t.Parts.RemoveAt(4);
        Assert.NotEmpty(Cefr.Validate(t));

        t = FirstTest();
        t.Parts[3].Groups[0].Questions[0].Options.RemoveAt(0);                               // three options instead of four
        Assert.NotEmpty(Cefr.Validate(t));

        t = FirstTest();
        t.Parts[0].Questions.First().Accepted.Clear();
        Assert.NotEmpty(Cefr.Validate(t));
    }

    [Theory]
    [InlineData(0, "starter")]
    [InlineData(6, "starter")]
    [InlineData(7, "a1")]
    [InlineData(11, "a1plus")]
    [InlineData(15, "a2")]
    [InlineData(19, "a2plus")]
    [InlineData(23, "b1")]
    [InlineData(27, "b1plus")]
    [InlineData(30, "b2")]
    [InlineData(33, "b2plus")]
    [InlineData(35, "b2plus")]
    public void A_score_is_a_stage(int score, string stage) => Assert.Equal(stage, Cefr.Evaluate(score).Stage);

    [Fact]
    public void The_book_to_start_with_never_goes_down_when_the_score_goes_up()
    {
        var last = 0;
        for (var score = 0; score <= Cefr.MaxScore; score++)
        {
            var book = Cefr.Evaluate(score).RecommendedBook;
            Assert.True(book >= last);
            last = book;
        }
    }

    // ── the API ──
    [Fact]
    public async Task A_visitor_gets_a_test_and_it_passes_the_check()
    {
        var t = await api.CreateClient().GetFromJsonAsync<CefrTestDto>("/api/placement/test");
        Assert.NotNull(t);
        Assert.Empty(Cefr.Validate(t));
    }

    [Fact]
    public async Task An_unknown_test_code_is_404()
        => Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync("/api/placement/test?code=nope")).StatusCode);

    [Fact]
    public async Task The_admin_can_copy_switch_off_and_delete_a_test_and_a_broken_one_is_refused()
    {
        var (admin, _, _, _) = await api.NewUserAsync(UserRole.Admin);
        var code = "t-" + Guid.NewGuid().ToString("N")[..8];

        var list = (await admin.GetFromJsonAsync<List<CefrTestAdminDto>>("/api/admin/cefr"))!;
        var original = list.First(x => x.IsActive).Code;
        var text = (await admin.GetFromJsonAsync<CefrTestJsonDto>($"/api/admin/cefr/{original}"))!.Json;

        // a copy under a new code is saved and served
        var copy = JsonSerializer.Deserialize<CefrTestDto>(text, Json)!;
        copy.Code = code;
        copy.Title = "Copy";
        var saved = await admin.PutAsJsonAsync($"/api/admin/cefr/{code}", new SaveCefrTestRequest { Json = JsonSerializer.Serialize(copy) });
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal("Copy", (await api.CreateClient().GetFromJsonAsync<CefrTestDto>($"/api/placement/test?code={code}"))!.Title);

        // the code inside must be the code of the route; a broken test says what is wrong
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/cefr/{code}x", new SaveCefrTestRequest { Json = JsonSerializer.Serialize(copy) })).StatusCode);
        copy.Parts[0].Questions.First().Accepted.Clear();
        var bad = await admin.PutAsJsonAsync($"/api/admin/cefr/{code}", new SaveCefrTestRequest { Json = JsonSerializer.Serialize(copy) });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.NotEmpty((await bad.Content.ReadFromJsonAsync<CefrProblemsDto>())!.Problems);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/cefr/{code}", new SaveCefrTestRequest { Json = "{ not json" })).StatusCode);

        // switched off: not served any more
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/admin/cefr/{code}/active?value=false", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync($"/api/placement/test?code={code}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/cefr/{code}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/cefr/{code}")).StatusCode);
    }
}
